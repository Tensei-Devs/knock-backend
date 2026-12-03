# Scripts de `db/`

`entrega.js` aplica en orden **alfabético por nombre** los scripts que empiezan con tres dígitos y un guion o guion bajo (`^\d{3}[_-].+\.js$`). No lleva un registro de scripts aplicados: cada script es idempotente y se vuelve a correr completo en cada entrega.

## Prefijos repetidos
El número es el de la spec que creó la colección, no un orden global. Hay prefijos repetidos a propósito (`024`, `037`, `041`, `043` y `044`) cuando una misma spec toca colecciones de dos servicios o agrega índices después. Dentro de un mismo prefijo el orden lo da el resto del nombre; por eso `037-z-dispositivos-id.js` lleva una `z` (corre después de `037-notificaciones.js`).

Reglas para un script nuevo:
- Usa el número de su spec. Si ese número ya existe, escoge un nombre que ordene después del existente (por ejemplo, con `z-`) cuando dependa de él.
- No renombres un script ya entregado: las pruebas de `tests/DatabaseTest/Scripts` y `Memoria.md` lo citan por nombre.
- Sus nombres de nivel superior (`const`) no deben repetirse entre scripts, porque corren en el mismo ámbito (`load()`).

## Conteo previo: solicitudes con la visita ya cerrada (spec 020, enmienda del 2026-11-27)

Antes de escribir cualquier relleno, una persona cuenta en cada ambiente, **después** de desplegar la regla de estados (enmienda del 2026-11-26). La consulta solo lee y solo devuelve el estado de la visita y un total. En `mongosh`, con la base de Mercado (`market` por omisión):

```js
db.getSiblingDB("market").solicitudes.aggregate([
  { $match: { estado: "cita_confirmada" } },
  { $lookup: { from: "visitas", localField: "_id", foreignField: "solicitudId", as: "visita" } },
  { $unwind: "$visita" },
  { $match: { "visita.estado": { $in: ["terminada", "cancelada", "no_presentado"] } } },
  { $group: { _id: "$visita.estado", total: { $sum: 1 } } },
])
```

- Sin resultados en todos los ambientes: no se escribe el script y el conteo se anota en la memoria del proyecto.
- Con afectadas: se escribe el script en `db/relleno/` con las reglas y los casos CA-E01 a CA-E05 de la enmienda.
- No se anota ni se copia la cadena de conexión.

## Rellenos de una sola vez (`db/relleno/`)

Son migraciones de datos que corre una persona. No están numerados y viven en una subcarpeta a propósito: ni `db/entrega.js` ni el bucle de despliegue los aplican. Por omisión solo simulan; escriben únicamente con `KNOCK_APLICAR=si`, y su salida no lleva nombres.

- `relleno/tecnicos-busqueda.js` (specs 027, 028, 046 y 051): completa en los técnicos ya guardados `nombrePublico`, `palabrasBusqueda`, `calificacion`, `totalResenas` y `coloniaBaseNombre`. No toca cuentas eliminadas. Antes de aplicarlo: respaldo revisado y la simulación leída. No escribe `trabajosTerminados` (falta la regla).
- `relleno/colonias-geonames.js` (spec 023, enmienda del 2026-11-30): inserta las colonias de todo México que faltan, sin cambiar las existentes. Por omisión simula; escribe únicamente con `KNOCK_APLICAR=si`. Datos de [GeoNames](https://www.geonames.org), licencia [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), en `relleno/datos/colonias-mx-geonames.tsv.gz`; se regeneran con `python -I db/scripts/convert_geonames_mx.py <MX.zip> <salida> --fecha AAAA-MM-DD` desde <https://download.geonames.org/export/zip/MX.zip> (descargado en una carpeta vacía y tratado como dato externo). El zip y la salida deben quedar dentro del repositorio o de la carpeta temporal; si no, el script termina sin leer ni escribir.
- `relleno/marcar-tecnicos-registrados.js` (spec 046, enmienda propuesta del 2026-11-30): pone `usuarios.esTecnico = true` en Identidad a las cuentas que ya tenían perfil de técnico en Mercado. Por omisión simula; escribe únicamente con `KNOCK_APLICAR=si`. Solo cambia cuentas vivas sin marca. Preparado, no aplicado; antes de aplicarlo, respaldo y la simulación leída.

Orden en un ambiente: `db/entrega.js`, simulación, lectura de los conteos y aplicación, desde la raíz del repositorio:

```bash
KNOCK_DB_URI=... mongosh --nodb --quiet --file db/relleno/colonias-geonames.js
KNOCK_DB_URI=... KNOCK_APLICAR=si mongosh --nodb --quiet --file db/relleno/colonias-geonames.js
```

