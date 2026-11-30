// Carga de una sola vez de las colonias de todo México (spec 023, enmienda de cobertura nacional) desde el volcado de códigos postales de
// GeoNames (https://www.geonames.org), licencia CC BY 4.0: la atribución es obligatoria.
//
// NO es un script numerado a propósito: ni db/entrega.js ni el bucle de despliegue lo ejecutan. Es una carga de datos y la corre una persona.
// SOLO INSERTA las colonias que faltan, comparando (código postal, nombre y municipio normalizados): nunca actualiza ni borra, porque los
// `_id` de las colonias existentes ya están referenciados en perfiles, técnicos y solicitudes.
//
//   Simulación (por omisión, no escribe nada), desde la raíz del repositorio:
//     KNOCK_DB_URI=... mongosh --nodb --quiet --file db/relleno/colonias-geonames.js
//   Aplicar, solo después de leer la simulación:
//     KNOCK_DB_URI=... KNOCK_APLICAR=si mongosh --nodb --quiet --file db/relleno/colonias-geonames.js
//
//   KNOCK_DB_URI            cadena de conexión; en Azure, desde Key Vault. Obligatoria. Nunca se imprime.
//   KNOCK_DB_MARKET         base de Mercado; por omisión «market».
//   KNOCK_APLICAR           solo el valor exacto «si» escribe.
//   KNOCK_DB_DIR            carpeta db/ si no se corre desde la raíz del repositorio (por omisión «db»).
//   KNOCK_GEONAMES_ARCHIVO  otro archivo de datos (.tsv o .tsv.gz) con el formato de db/scripts/convert_geonames_mx.py.
//
// Antes de aplicar en una base nueva, corre db/entrega.js (crea los índices, incluido el único de colonias, y carga las semillas).
// La caché de `zonas/cp` de un código que ya tenía colonias dura 24 horas.
// El archivo es un dato externo: se valida completo antes de escribir y una sola fila no válida detiene la carga.
const geoEnv = process.env;
if (!geoEnv.KNOCK_DB_URI) {
  print('Define KNOCK_DB_URI; la URI no se acepta como argumento.');
  quit(2);
}
const geoDbName = geoEnv.KNOCK_DB_MARKET || 'market';
if (!/^[A-Za-z0-9_-]{1,63}$/.test(geoDbName)) {
  print('Nombre de base no válido.');
  quit(2);
}
const geoApply = geoEnv.KNOCK_APLICAR === 'si';
const geoFile = geoEnv.KNOCK_GEONAMES_ARCHIVO || `${geoEnv.KNOCK_DB_DIR || 'db'}/relleno/datos/colonias-mx-geonames.tsv.gz`;
const GEO_BATCH = 1000;
// Espacios según `char.IsWhiteSpace` de .NET (a diferencia de `\s`, incluye U+0085 y no U+FEFF).
const GEO_SPACES = /[\t\n\v\f\r \u0085\u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000]+/;

// Igual que SearchNameNormalizer.Normalize del servicio: sin marcas diacríticas, espacios recortados y colapsados y mayúsculas invariantes
// carácter por carácter (las que en JavaScript cambian de longitud, como «ß», .NET las deja igual).
function geoNormalize(text) {
  const plain = text.normalize('NFD').replace(/\p{Mn}/gu, '').split(GEO_SPACES).filter((word) => word.length > 0).join(' ').normalize('NFC');
  let result = '';
  for (const character of plain) {
    const upper = character.toUpperCase();
    result += upper.length === character.length ? upper : character;
  }
  return result;
}

function geoValidName(text, limit) {
  return typeof text === 'string' && text.trim().length > 0 && text.length <= limit && !/[<>{}$\\\p{C}]/u.test(text);
}

function geoNumber(text, min, max) {
  if (!/^-?[0-9]{1,3}(\.[0-9]{1,8})?$/.test(text)) return null;
  const value = Number(text);
  return value >= min && value <= max ? value : null;
}

// Una fila del archivo, o `null` si no cumple el formato.
function geoRow(line) {
  const fields = line.split('\t');
  if (fields.length !== 5) return null;
  const [cp, nombre, municipio] = fields;
  const latitude = geoNumber(fields[3], 14, 33.5);
  const longitude = geoNumber(fields[4], -119, -86);
  if (latitude === null || longitude === null || !/^[0-9]{5}$/.test(cp) || !geoValidName(nombre, 150) || !geoValidName(municipio, 100)) {
    return null;
  }
  return { cp, nombre: nombre.trim(), municipio: municipio.trim(), latitude, longitude };
}

function geoRead(file) {
  let content = require('fs').readFileSync(file);
  if (file.endsWith('.gz')) content = require('zlib').gunzipSync(content, { maxOutputLength: 64 * 1024 * 1024 });
  const rows = [];
  const lines = content.toString('utf8').split('\n');
  for (let index = 0; index < lines.length; index += 1) {
    if (lines[index] === '' || lines[index].startsWith('#')) continue;
    const row = geoRow(lines[index]);
    if (row === null) {
      // Se dice dónde, nunca qué: el contenido no es de fiar.
      print(`Fila no válida en la línea ${index + 1}; no se escribió nada.`);
      quit(2);
    }
    rows.push(row);
  }
  return rows;
}

const geoKey = (colonia) => `${colonia.cp}|${geoNormalize(String(colonia.nombre))}|${geoNormalize(String(colonia.municipio))}`;

// `_id` determinista (4 bytes de fecha fija y 8 de SHA-256 de la clave): la misma colonia tiene el mismo `_id` en todos los entornos.
const geoId = (key) => `6b0c1c80${require('crypto').createHash('sha256').update(`colonia:geonames:${key}`).digest('hex').slice(0, 16)}`;

print(`Carga de colonias de GeoNames (CC BY 4.0) en «${geoDbName}»: ${geoApply ? 'APLICAR' : 'SIMULACIÓN (no escribe nada)'}`);
const geoRows = geoRead(geoFile);
const geoColonias = new Mongo(geoEnv.KNOCK_DB_URI).getDB(geoDbName).colonias;

const geoExisting = new Set();
// Cuántas colonias tendrá cada código postal.
const geoPerCode = new Map();
// Con un bucle (y no «forEach»): mongosh no espera las llamadas a la base hechas dentro de una función pasada a un método del cursor.
const geoCursor = geoColonias.find({}, { cp: 1, nombre: 1, municipio: 1 });
while (geoCursor.hasNext()) {
  const colonia = geoCursor.next();
  geoExisting.add(geoKey(colonia));
  geoPerCode.set(colonia.cp, (geoPerCode.get(colonia.cp) || 0) + 1);
}
const geoCodesBefore = new Set(geoPerCode.keys());
const geoStored = geoColonias.countDocuments({});

const geoSeen = new Set();
const geoPending = [];
const geoCodes = new Set();
let geoRepeated = 0;
let geoPresent = 0;
for (const row of geoRows) {
  const key = geoKey(row);
  if (geoSeen.has(key)) {
    geoRepeated += 1;
    continue;
  }
  geoSeen.add(key);
  if (geoExisting.has(key)) {
    geoPresent += 1;
    continue;
  }
  geoCodes.add(row.cp);
  geoPerCode.set(row.cp, (geoPerCode.get(row.cp) || 0) + 1);
  geoPending.push({ key, row });
}

print(`Filas en el archivo: ${geoRows.length}`);
print(`Repetidas en el archivo: ${geoRepeated}`);
print(`Colonias en la base antes: ${geoStored}`);
print(`Ya estaban en la base: ${geoPresent}`);
print(`Por insertar: ${geoPending.length}`);
print(`Códigos postales con colonias nuevas: ${geoCodes.size} (de ellos, ya tenían alguna: ${[...geoCodes].filter((cp) => geoCodesBefore.has(cp)).length})`);
print(`Códigos postales con más de 50 colonias después: ${[...geoPerCode.values()].filter((total) => total > 50).length}`);

if (geoApply) {
  let geoInserted = 0;
  for (let start = 0; start < geoPending.length; start += GEO_BATCH) {
    const batch = geoPending.slice(start, start + GEO_BATCH).map(({ key, row }) => ({
      _id: ObjectId(geoId(key)),
      nombre: row.nombre,
      nombreBusqueda: geoNormalize(row.nombre),
      cp: row.cp,
      municipio: row.municipio,
      // Sin polígono: solo el centro aproximado que publica GeoNames.
      piloto: false,
      aproximado: true,
      centro: { type: 'Point', coordinates: [row.longitude, row.latitude] },
      fuente: 'geonames',
      version: new Int32(1),
    }));
    const result = geoColonias.insertMany(batch, { ordered: false });
    geoInserted += Object.keys(result.insertedIds).length;
  }
  print(`Insertadas: ${geoInserted}`);
  print(`Colonias en la base después: ${geoColonias.countDocuments({})}`);
  print('Atribución obligatoria: datos de GeoNames (https://www.geonames.org), CC BY 4.0.');
} else {
  print('Simulación terminada: no se escribió nada. Para aplicar, repite con KNOCK_APLICAR=si.');
}
