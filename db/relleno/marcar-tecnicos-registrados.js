// Relleno de una sola vez (spec 046, enmienda propuesta del 2026-11-30): pone `usuarios.esTecnico = true` en Identidad a las cuentas que ya tenían perfil en `tecnicos` de Mercado antes de
// que el alta avisara a Identidad (evento `TecnicoRegistrado`). Sin esto, `GET /api/v1/me` sigue diciendo `esTecnico: false` para ellas y la suspensión preventiva (spec 059) no las ve como técnicas.
//
// NO es un script numerado a propósito: ni db/entrega.js ni el bucle de despliegue lo ejecutan. Es una migración de datos y la corre una persona, después de desplegar Mercado e Identidad.
//
//   Simulación (por omisión, no escribe nada):
//     KNOCK_DB_URI=... mongosh --nodb --quiet --file db/relleno/marcar-tecnicos-registrados.js
//   Aplicar, solo después de leer la simulación y de tener un respaldo:
//     KNOCK_DB_URI=... KNOCK_APLICAR=si mongosh --nodb --quiet --file db/relleno/marcar-tecnicos-registrados.js
//
//   KNOCK_DB_URI       cadena de conexión; en Azure, desde Key Vault. Obligatoria. Nunca se imprime.
//   KNOCK_DB_IDENTITY  base de Identidad; por omisión «identity».
//   KNOCK_DB_MARKET    base de Mercado; por omisión «market».
//   KNOCK_APLICAR      solo el valor exacto «si» escribe.
//
// Solo cambia cuentas que existen y no están marcadas (sube `version` y fija `actualizadoEn`, igual que el consumidor). No toca cuentas eliminadas ni quita la marca a nadie. La salida solo lleva
// conteos. Es idempotente: una segunda corrida no encuentra nada por marcar. Los perfiles que Identidad guarda en caché caducan solos (60 s).
const markEnv = process.env;
if (!markEnv.KNOCK_DB_URI) {
  print('Define KNOCK_DB_URI; la URI no se acepta como argumento.');
  quit(2);
}
const markIdentityName = markEnv.KNOCK_DB_IDENTITY || 'identity';
const markMarketName = markEnv.KNOCK_DB_MARKET || 'market';
for (const markName of [markIdentityName, markMarketName]) {
  if (!/^[A-Za-z0-9_-]{1,63}$/.test(markName)) {
    print('Nombre de base no válido.');
    quit(2);
  }
}
const markApply = markEnv.KNOCK_APLICAR === 'si';
const markClient = new Mongo(markEnv.KNOCK_DB_URI);
const markUsers = markClient.getDB(markIdentityName).usuarios;

let markProfiles = 0;
let markNoAccount = 0;
let markAlready = 0;
let markPending = 0;
markClient.getDB(markMarketName).tecnicos.find({}, { usuarioId: 1 }).forEach((technician) => {
  if (typeof technician.usuarioId !== 'string') {
    return;
  }
  markProfiles += 1;
  const account = markUsers.findOne({ sub: technician.usuarioId }, { esTecnico: 1, estado: 1 });
  if (!account || account.estado === 'eliminada') {
    markNoAccount += 1;
    return;
  }
  if (account.esTecnico === true) {
    markAlready += 1;
    return;
  }
  markPending += 1;
  if (markApply) {
    markUsers.updateOne(
      { sub: technician.usuarioId, esTecnico: { $ne: true } },
      { $set: { esTecnico: true, actualizadoEn: new Date() }, $inc: { version: 1 } });
  }
});

print(`Perfiles de técnico: ${markProfiles}. Sin cuenta o eliminada: ${markNoAccount}. Ya marcadas: ${markAlready}. ${markApply ? 'Marcadas' : 'Por marcar (simulación)'}: ${markPending}.`);
