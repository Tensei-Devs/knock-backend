// Spec 024, enmienda del 2026-11-29 (KNOCK-104): los registros de `uso_ia` se borran solos a los 180 días (índice TTL).
// Uso: KNOCK_DB_URI=... mongosh --nodb --quiet --file db/024-z-uso-ia-retencion.js   (o con `mongosh "<cadena>" --file …`).
// Idempotente. Al crear el índice, la base borra por sí sola los registros que ya tengan más de 180 días.
const usageDbName = process.env.KNOCK_DB_MARKET || "market";
if (!/^[A-Za-z0-9_-]{1,63}$/.test(usageDbName)) {
  print("Nombre de base no válido (letras, dígitos, '_' o '-').");
  quit(2);
}

const usageMarket = process.env.KNOCK_DB_URI ? new Mongo(process.env.KNOCK_DB_URI).getDB(usageDbName) : db.getSiblingDB(usageDbName);
if (!usageMarket.getCollectionNames().includes("uso_ia")) {
  usageMarket.createCollection("uso_ia");
}

// 180 días = 15 552 000 segundos. Es un índice aparte de `creadoEn_-1`, que sigue sirviendo las consultas.
usageMarket.uso_ia.createIndex({ creadoEn: 1 }, { name: "creadoEn_1_ttl", expireAfterSeconds: 15552000 });

print(`Retención de uso de IA lista en «${usageDbName}»`);
