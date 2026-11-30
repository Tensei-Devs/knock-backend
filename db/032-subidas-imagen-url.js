// Spec 032, enmienda del 2026-11-29 (KNOCK-104): índice por `url` de `subidas_imagen`; al eliminar una cuenta se pregunta si otra publicó la misma imagen.
// Uso: KNOCK_DB_URI=... mongosh --nodb --quiet --file db/032-subidas-imagen-url.js   (o con `mongosh "<cadena>" --file …`). Idempotente.
const urlDbName = process.env.KNOCK_DB_MARKET || "market";
if (!/^[A-Za-z0-9_-]{1,63}$/.test(urlDbName)) {
  print("Nombre de base no válido (letras, dígitos, '_' o '-').");
  quit(2);
}

const urlMarket = process.env.KNOCK_DB_URI ? new Mongo(process.env.KNOCK_DB_URI).getDB(urlDbName) : db.getSiblingDB(urlDbName);
if (!urlMarket.getCollectionNames().includes("subidas_imagen")) {
  urlMarket.createCollection("subidas_imagen");
}

urlMarket.subidas_imagen.createIndex({ url: 1 }, { name: "url_1" });

print(`Índice de imágenes publicadas listo en «${urlDbName}»`);
