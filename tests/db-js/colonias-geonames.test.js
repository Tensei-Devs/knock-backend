// Pruebas de db/relleno/colonias-geonames.js (spec 023, enmienda de cobertura nacional) sin MongoDB ni red.
// Uso: node --test tests/db-js/*.test.js
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const vm = require('node:vm');
const zlib = require('node:zlib');

const ROOT = path.resolve(__dirname, '..', '..');
const SCRIPT = 'db/relleno/colonias-geonames.js';

class FinDelScript extends Error {}

class Colonias {
  constructor(docs = []) {
    this.docs = docs;
    this.writes = 0;
    this.batches = [];
  }
  find() {
    const found = [...this.docs];
    return { hasNext: () => found.length > 0, next: () => found.shift() };
  }
  insertMany(batch) {
    this.writes += 1;
    this.batches.push(batch.length);
    this.docs.push(...batch);
    return { insertedIds: Object.fromEntries(batch.map((d, i) => [i, d._id])) };
  }
  countDocuments() { return this.docs.length; }
}

function ejecutar(env, colonias = new Colonias()) {
  const salida = [];
  let codigo = null;
  const context = vm.createContext({
    process: { env },
    require,
    print: (text) => salida.push(String(text)),
    quit: (code) => {
      codigo ??= code;
      throw new FinDelScript();
    },
    Mongo: class { getDB() { return { colonias }; } },
    ObjectId: (hex) => ({ hex, toString: () => hex }),
    Int32: Number,
  });
  try {
    vm.runInContext(fs.readFileSync(path.join(ROOT, SCRIPT), 'utf8'), context, { filename: SCRIPT });
  } catch (error) {
    if (!(error instanceof FinDelScript)) throw error;
  }
  return { salida, codigo, colonias, context };
}

function archivo(filas, comprimido = false) {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'knock-colonias-'));
  const ruta = path.join(dir, comprimido ? 'colonias.tsv.gz' : 'colonias.tsv');
  const texto = ['# encabezado', ...filas.map((f) => f.join('\t'))].join('\n') + '\n';
  fs.writeFileSync(ruta, comprimido ? zlib.gzipSync(texto) : texto);
  return ruta;
}

const FILAS = [
  ['42800', 'Centro', 'Tula de Allende', '20.0642', '-99.3766'],
  ['42800', 'Las Palmas', 'Tula de Allende', '20.0642', '-99.3766'],
  ['06700', 'Roma Norte', 'Cuauhtémoc', '19.4167', '-99.1667'],
];

const existente = () => ({ _id: 'fijo-1', nombre: 'CENTRO ', cp: '42800', municipio: 'Tula  de Allende', version: 7, geom: { type: 'MultiPolygon' } });

const env = (ruta, extra = {}) => ({ KNOCK_DB_URI: 'mongodb://falso', KNOCK_GEONAMES_ARCHIVO: ruta, ...extra });

const texto = (resultado) => resultado.salida.join('\n');

test('CA-E03: nombreBusqueda se calcula igual que SearchNameNormalizer (mismos casos que la prueba de C#)', () => {
  const { context } = ejecutar(env(archivo(FILAS)));
  const casos = JSON.parse(fs.readFileSync(path.join(__dirname, 'nombres-busqueda.json'), 'utf8'));
  for (const [entrada, esperado] of casos) assert.equal(context.geoNormalize(entrada), esperado, JSON.stringify(entrada));
});

test('CA-E02: por omisión simula: imprime conteos y no escribe', () => {
  const resultado = ejecutar(env(archivo(FILAS)), new Colonias([existente()]));
  assert.equal(resultado.codigo, null);
  assert.equal(resultado.colonias.writes, 0);
  assert.match(texto(resultado), /SIMULACIÓN/);
  assert.match(texto(resultado), /Filas en el archivo: 3/);
  assert.match(texto(resultado), /Ya estaban en la base: 1/);
  assert.match(texto(resultado), /Por insertar: 2/);
  assert.ok(!texto(resultado).includes('mongodb://falso'), 'la URI no se imprime');
});

test('solo el valor exacto «si» escribe', () => {
  for (const valor of ['SI', 'sí', 'true', '1', '']) {
    const { colonias } = ejecutar(env(archivo(FILAS), { KNOCK_APLICAR: valor }));
    assert.equal(colonias.writes, 0, valor);
  }
});

test('CA-E02: al aplicar inserta solo las que faltan, con la forma del catálogo, y no toca las existentes', () => {
  const base = new Colonias([existente()]);
  const ruta = archivo(FILAS);
  const resultado = ejecutar(env(ruta, { KNOCK_APLICAR: 'si' }), base);
  assert.match(texto(resultado), /Insertadas: 2/);
  assert.equal(base.docs.length, 3);
  assert.deepEqual(base.docs[0], existente(), 'la existente queda igual');
  const roma = base.docs.find((d) => d.nombre === 'Roma Norte');
  const { _id, ...contenido } = JSON.parse(JSON.stringify(roma));
  assert.deepEqual(contenido, {
    nombre: 'Roma Norte', nombreBusqueda: 'ROMA NORTE', cp: '06700', municipio: 'Cuauhtémoc', piloto: false, aproximado: true,
    centro: { type: 'Point', coordinates: [-99.1667, 19.4167] }, fuente: 'geonames', version: 1,
  });
  assert.match(_id.hex, /^[0-9a-f]{24}$/);

  const otra = ejecutar(env(ruta, { KNOCK_APLICAR: 'si' }), base);
  assert.match(texto(otra), /Por insertar: 0/);
  assert.equal(base.docs.length, 3, 'repetirlo no cambia nada');
});

test('los _id son los mismos en cada corrida (iguales en todos los entornos)', () => {
  const ids = () => ejecutar(env(archivo(FILAS), { KNOCK_APLICAR: 'si' })).colonias.docs.map((d) => d._id.hex);
  assert.deepEqual(ids(), ids());
  assert.equal(new Set(ids()).size, 3);
});

test('inserta por lotes de 1000 y lee el archivo comprimido', () => {
  const filas = Array.from({ length: 2500 }, (_, i) => ['06700', `Colonia ${i}`, 'Cuauhtémoc', '19.4', '-99.1']);
  const resultado = ejecutar(env(archivo(filas, true), { KNOCK_APLICAR: 'si' }));
  assert.deepEqual([...resultado.colonias.batches], [1000, 1000, 500]);
  assert.match(texto(resultado), /Códigos postales con más de 50 colonias después: 1/);
});

test('dos filas que se normalizan igual se insertan una sola vez', () => {
  const filas = [FILAS[2], ['06700', 'ROMA  NORTE', 'Cuauhtemoc', '19.5', '-99.2']];
  const resultado = ejecutar(env(archivo(filas), { KNOCK_APLICAR: 'si' }));
  assert.equal(resultado.colonias.docs.length, 1);
  assert.match(texto(resultado), /Repetidas en el archivo: 1/);
});

for (const [motivo, fila] of [
  ['código postal corto', ['6700', 'A', 'B', '19', '-99']],
  ['nombre vacío', ['06700', '  ', 'B', '19', '-99']],
  ['nombre con marcado', ['06700', '<script>', 'B', '19', '-99']],
  ['nombre con operador', ['06700', '$where', 'B', '19', '-99']],
  ['municipio largo', ['06700', 'A', 'b'.repeat(101), '19', '-99']],
  ['latitud fuera de México', ['06700', 'A', 'B', '48.8', '-99']],
  ['longitud que no es número', ['06700', 'A', 'B', '19', 'x']],
  ['columnas de más', ['06700', 'A', 'B', '19', '-99', 'z']],
]) {
  test(`CA-E04: una fila no válida (${motivo}) detiene la carga antes de escribir y no se imprime`, () => {
    const resultado = ejecutar(env(archivo([...FILAS, fila]), { KNOCK_APLICAR: 'si' }));
    assert.equal(resultado.codigo, 2);
    assert.equal(resultado.colonias.writes, 0);
    assert.match(texto(resultado), /línea 5/);
    assert.ok(!texto(resultado).includes('<script>'));
  });
}

test('sin KNOCK_DB_URI o con un nombre de base no válido termina con código 2', () => {
  assert.equal(ejecutar({}).codigo, 2);
  assert.equal(ejecutar(env(archivo(FILAS), { KNOCK_DB_MARKET: 'a/b' })).codigo, 2);
});

test('el archivo versionado es válido, lleva la atribución y no está entre los scripts que se aplican solos', () => {
  const datos = path.join(ROOT, 'db', 'relleno', 'datos', 'colonias-mx-geonames.tsv.gz');
  assert.match(zlib.gunzipSync(fs.readFileSync(datos)).toString('utf8'), /GeoNames \(https:\/\/www\.geonames\.org\), licencia CC BY 4\.0/);
  const resultado = ejecutar({ KNOCK_DB_URI: 'mongodb://falso', KNOCK_DB_DIR: path.join(ROOT, 'db') });
  assert.equal(resultado.codigo, null);
  assert.equal(resultado.colonias.writes, 0);
  assert.match(texto(resultado), /Filas en el archivo: 144655/);
  assert.ok(!fs.readdirSync(path.join(ROOT, 'db')).some((n) => /^\d{3}[_-].*geonames/.test(n)));
});
