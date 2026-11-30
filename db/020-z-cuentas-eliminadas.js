// Spec 020, enmienda del 2026-11-29 (KNOCK-104): colección `cuentas_eliminadas` de Mercado, sus índices y la tarea recurrente `BarrerCuentasEliminadas` si no hay una pendiente.
// Uso: KNOCK_DB_URI=... mongosh --nodb --quiet --file db/020-z-cuentas-eliminadas.js   (o con `mongosh "<cadena>" --file …`).
// Idempotente: no borra ni cambia documentos existentes; reaplicarlo no duplica la tarea.
const deletedDbName = process.env.KNOCK_DB_MARKET || "market";
if (!/^[A-Za-z0-9_-]{1,63}$/.test(deletedDbName)) {
  print("Nombre de base no válido (letras, dígitos, '_' o '-').");
  quit(2);
}

const deletedMarket = process.env.KNOCK_DB_URI ? new Mongo(process.env.KNOCK_DB_URI).getDB(deletedDbName) : db.getSiblingDB(deletedDbName);
for (const deletedCollection of ["cuentas_eliminadas", "tareas_programadas"]) {
  if (!deletedMarket.getCollectionNames().includes(deletedCollection)) {
    deletedMarket.createCollection(deletedCollection);
  }
}

// El barrido busca las pendientes por { borradaEn } ordenadas por el último intento, y las vencidas por { eliminadaEn }.
deletedMarket.cuentas_eliminadas.createIndex({ borradaEn: 1, intentadaEn: 1 }, { name: "borradaEn_1_intentadaEn_1" });
deletedMarket.cuentas_eliminadas.createIndex({ eliminadaEn: 1 }, { name: "eliminadaEn_1" });
deletedMarket.tareas_programadas.createIndex({ tipo: 1, claveNegocio: 1 }, { unique: true, name: "tipo_1_claveNegocio_1" });

const deletedNow = new Date();
const deletedPending = deletedMarket.tareas_programadas.countDocuments({ tipo: "BarrerCuentasEliminadas", estado: { $in: ["pendiente", "en_proceso"] } });
if (deletedPending === 0) {
  // La clave lleva el instante: si la cadena se cortó, la tarea anterior ya terminada no impide programar otra.
  deletedMarket.tareas_programadas.updateOne(
    { tipo: "BarrerCuentasEliminadas", claveNegocio: `recurrente:script:${deletedNow.getTime()}` },
    { $setOnInsert: { programadaPara: deletedNow, estado: "pendiente", intentos: 0, creadoEn: deletedNow, actualizadoEn: deletedNow } },
    { upsert: true });
}

print(`Cuentas eliminadas listas en «${deletedDbName}»`);
