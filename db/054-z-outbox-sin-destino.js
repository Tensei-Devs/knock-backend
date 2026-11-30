// Spec 054, enmienda 2026-11-29 (T-13, CA-31): limpieza única de los eventos de `outbox` sin destino que se acumularon antes de que el código los
// escribiera ya en `sin_destino`. Se aplica después de 054-outbox-y-tareas-programadas.js por orden lexicográfico en entrega.js.
// Uso (igual que 054-outbox-y-tareas-programadas.js):
//   KNOCK_DB_URI=... mongosh --nodb --quiet --file db/054-z-outbox-sin-destino.js                    (ensayo: solo cuenta)
//   KNOCK_DB_URI=... KNOCK_CONFIRMAR=si mongosh --nodb --quiet --file db/054-z-outbox-sin-destino.js (escribe)
// Con `mongosh "<cadena>" --file …` (sin KNOCK_DB_URI) usa la conexión abierta.
// Las bases se toman de KNOCK_DB_MARKET y KNOCK_DB_IDENTITY (por omisión «market» e «identity»).
// Sin KNOCK_CONFIRMAR=si es un ensayo: cuenta y muestra cuántos documentos movería por servicio y por tipo, y no escribe nada.
// Ejecutarlo con la confirmación contra la base real requiere la confirmación expresa del responsable del proyecto.
// Qué mueve a `sin_destino` (con `estadoAnterior`, `limpiarEn` = ahora + 14 días y `actualizadoEn`; quita `reservadaHasta` y `reservaId`; no toca `intentos` ni `datos`):
//   - Mercado: los tipos de su lista en `pendiente` o `en_proceso`, y `CotizacionEnviada` antiguos (`_id` ObjectId, que la reserva no toma) en esos estados.
//   - Identidad: sus dos tipos en `pendiente`, `en_proceso` o `fallido`.
// Es idempotente: el filtro exige los estados de origen, así que una segunda corrida no encuentra nada. No toca `entregado`, `fallido` de otros tipos ni los tipos con entrega.
// El índice TTL `limpiarEn_1` (expireAfterSeconds 0) de 054-outbox-y-tareas-programadas.js los borra a los 14 días.
// Reversa (mientras no pasen los 14 días): poner `estadoAnterior` de vuelta en `estado` y quitar `limpiarEn` y `estadoAnterior`.
const sinDestinoMarket = process.env.KNOCK_DB_MARKET || "market";
const sinDestinoIdentity = process.env.KNOCK_DB_IDENTITY || "identity";
for (const name of [sinDestinoMarket, sinDestinoIdentity]) {
  if (!/^[A-Za-z0-9_-]{1,63}$/.test(name)) {
    print("Nombre de base no válido (letras, dígitos, '_' o '-').");
    quit(2);
  }
}

const sinDestinoConfirmado = process.env.KNOCK_CONFIRMAR === "si";
const sinDestinoClient = process.env.KNOCK_DB_URI ? new Mongo(process.env.KNOCK_DB_URI) : null;
const sinDestinoAhora = new Date();
const sinDestinoLimpiarEn = new Date(sinDestinoAhora.getTime() + 14 * 24 * 60 * 60 * 1000);

// Listas cerradas de la enmienda 2026-11-29 (TiposSinDestino de cada servicio). `extra` restringe el filtro (CotizacionEnviada: solo `_id` ObjectId).
const sinDestinoGrupos = [
  {
    servicio: "market",
    base: sinDestinoMarket,
    tipos: [
      "SolicitudCreada", "CotizacionRechazada", "CotizacionRetirada", "VisitaConfirmada", "VisitaEnCurso", "VisitaBloqueada", "VisitaCerrada",
      "AvisoConfianzaPreparado", "PermisoFotosCambiado", "OpinionCreada", "OpinionRespondida", "PeriodoDeOpinionCerrado",
    ],
    estados: ["pendiente", "en_proceso"],
    extra: {},
  },
  { servicio: "market", base: sinDestinoMarket, tipos: ["CotizacionEnviada"], estados: ["pendiente", "en_proceso"], extra: { _id: { $type: "objectId" } } },
  {
    servicio: "identity",
    base: sinDestinoIdentity,
    tipos: ["VerificacionSinRevisarAlertada", "FotosDeVerificacionBorradas"],
    estados: ["pendiente", "en_proceso", "fallido"],
    extra: {},
  },
];

print(sinDestinoConfirmado ? "Limpieza de outbox sin destino (con KNOCK_CONFIRMAR=si: escribe)" : "Ensayo de outbox sin destino (sin KNOCK_CONFIRMAR=si: no escribe)");
let sinDestinoTotal = 0;
for (const grupo of sinDestinoGrupos) {
  const outbox = (sinDestinoClient ? sinDestinoClient.getDB(grupo.base) : db.getSiblingDB(grupo.base)).getCollection("outbox");
  for (const tipo of grupo.tipos) {
    let cuenta = 0;
    for (const estado of grupo.estados) {
      const filtro = Object.assign({ tipo: tipo, estado: estado }, grupo.extra);
      if (sinDestinoConfirmado) {
        // modifiedCount puede llegar como Long del shell: Number() evita que `+=` concatene texto.
        cuenta += Number(outbox.updateMany(filtro, {
          $set: { estado: "sin_destino", estadoAnterior: estado, limpiarEn: sinDestinoLimpiarEn, actualizadoEn: sinDestinoAhora },
          $unset: { reservadaHasta: "", reservaId: "" },
        }).modifiedCount);
      } else {
        cuenta += Number(outbox.countDocuments(filtro));
      }
    }

    sinDestinoTotal += cuenta;
    if (cuenta > 0) {
      print(`${sinDestinoConfirmado ? "Movidos" : "Movería"}: ${grupo.servicio} ${tipo} ${cuenta}`);
    }
  }
}

print(`${sinDestinoConfirmado ? "Total movido" : "Total que movería"}: ${sinDestinoTotal}`);
