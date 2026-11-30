// Spec 025, enmienda del 2026-11-29 (KNOCK-104): `verificaciones` y `consentimientos` de una cuenta eliminada llevan `conservarHasta` (365 días) y un TTL los borra, con la huella de la CURP.
// Uso: KNOCK_DB_URI=... mongosh --nodb --quiet --file db/025-z-verificaciones-retencion.js   (o con `mongosh "<cadena>" --file …`). Idempotente.
const verRetDbName = process.env.KNOCK_DB_IDENTITY || "identity";
if (!/^[A-Za-z0-9_-]{1,63}$/.test(verRetDbName)) {
  print("Nombre de base no válido (letras, dígitos, '_' o '-').");
  quit(2);
}

const verRetIdentity = process.env.KNOCK_DB_URI ? new Mongo(process.env.KNOCK_DB_URI).getDB(verRetDbName) : db.getSiblingDB(verRetDbName);
for (const verRetCollection of ["verificaciones", "consentimientos"]) {
  if (!verRetIdentity.getCollectionNames().includes(verRetCollection)) {
    verRetIdentity.createCollection(verRetCollection);
  }
  verRetIdentity.getCollection(verRetCollection).createIndex({ conservarHasta: 1 }, { name: "conservarHasta_1_ttl", expireAfterSeconds: 0 });
}

print(`Retención de verificaciones lista en «${verRetDbName}»`);
