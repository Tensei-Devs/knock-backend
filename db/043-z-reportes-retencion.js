// Spec 043, enmienda del 2026-11-29 (KNOCK-104): un reporte decidido se borra solo a los 730 días de la decisión (índice TTL parcial); abiertos y en apelación no vencen.
// Uso: KNOCK_DB_URI=... mongosh --nodb --quiet --file db/043-z-reportes-retencion.js   (o con `mongosh "<cadena>" --file …`). Idempotente.
// Al crear el índice, la base borra por sí sola los reportes decididos hace más de 730 días. Debe coincidir con ReportesStore.EnsureIndexesAsync.
const retentionDbName = process.env.KNOCK_DB_IDENTITY || "identity";
if (!/^[A-Za-z0-9_-]{1,63}$/.test(retentionDbName)) {
  print("Nombre de base no válido (letras, dígitos, '_' o '-').");
  quit(2);
}

const retentionIdentity = process.env.KNOCK_DB_URI ? new Mongo(process.env.KNOCK_DB_URI).getDB(retentionDbName) : db.getSiblingDB(retentionDbName);
if (!retentionIdentity.getCollectionNames().includes("reportes")) {
  retentionIdentity.createCollection("reportes");
}

retentionIdentity.reportes.createIndex(
  { "decision.decididoEn": 1 },
  { name: "decision_decididoEn_1_ttl", expireAfterSeconds: 63072000, partialFilterExpression: { estado: "decidido" } });

print(`Retención de reportes lista en «${retentionDbName}»`);
