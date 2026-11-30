// Relleno de una sola vez (spec 020, enmienda del 2026-11-29): anota en Mercado las cuentas que Identidad ya tenía eliminadas antes de desplegar el barrido, para que
// `BarrerCuentasEliminadas` borre sus archivos pendientes y disocie su historial cuando venza el plazo.
//
// NO es un script numerado a propósito: ni db/entrega.js ni el bucle de despliegue lo ejecutan. Es una migración de datos y la corre una persona, después de desplegar Mercado.
//
//   Simulación (por omisión, no escribe nada):
//     KNOCK_DB_URI=... mongosh --nodb --quiet --file db/relleno/cuentas-eliminadas-mercado.js
//   Aplicar, solo después de leer la simulación y de tener un respaldo:
//     KNOCK_DB_URI=... KNOCK_APLICAR=si mongosh --nodb --quiet --file db/relleno/cuentas-eliminadas-mercado.js
//
//   KNOCK_DB_URI       cadena de conexión; en Azure, desde Key Vault. Obligatoria. Nunca se imprime.
//   KNOCK_DB_IDENTITY  base de Identidad; por omisión «identity».
//   KNOCK_DB_MARKET    base de Mercado; por omisión «market».
//   KNOCK_APLICAR      solo el valor exacto «si» escribe.
//
// La salida solo lleva conteos. Es idempotente: no cambia las cuentas ya anotadas.
const pastEnv = process.env;
if (!pastEnv.KNOCK_DB_URI) {
  print('Define KNOCK_DB_URI; la URI no se acepta como argumento.');
  quit(2);
}
const pastIdentityName = pastEnv.KNOCK_DB_IDENTITY || 'identity';
const pastMarketName = pastEnv.KNOCK_DB_MARKET || 'market';
for (const pastName of [pastIdentityName, pastMarketName]) {
  if (!/^[A-Za-z0-9_-]{1,63}$/.test(pastName)) {
    print('Nombre de base no válido.');
    quit(2);
  }
}
const pastApply = pastEnv.KNOCK_APLICAR === 'si';
const pastClient = new Mongo(pastEnv.KNOCK_DB_URI);
const pastMarket = pastClient.getDB(pastMarketName);

let pastFound = 0;
let pastAdded = 0;
pastClient.getDB(pastIdentityName).usuarios.find({ estado: 'eliminada' }, { sub: 1, actualizadoEn: 1 }).forEach((account) => {
  if (typeof account.sub !== 'string' || !(account.actualizadoEn instanceof Date)) {
    return;
  }
  pastFound += 1;
  if (pastMarket.cuentas_eliminadas.countDocuments({ _id: account.sub }) > 0) {
    return;
  }
  pastAdded += 1;
  if (pastApply) {
    pastMarket.cuentas_eliminadas.updateOne(
      { _id: account.sub },
      { $setOnInsert: { eliminadaEn: account.actualizadoEn, borradaEn: null, intentadaEn: account.actualizadoEn } },
      { upsert: true });
  }
});

print(`Cuentas eliminadas encontradas: ${pastFound}. ${pastApply ? 'Anotadas' : 'Por anotar (simulación)'}: ${pastAdded}.`);
