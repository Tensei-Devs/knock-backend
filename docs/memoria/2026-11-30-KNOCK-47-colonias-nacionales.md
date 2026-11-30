# KNOCK-47 · Colonias de todo México (GeoNames)

## Qué cambió

- `db/relleno/colonias-geonames.js` inserta las colonias que faltan desde `db/relleno/datos/colonias-mx-geonames.tsv.gz` (GeoNames, CC BY 4.0); simula por omisión.
- Enmienda 2026-11-30 de la spec 023, sin firma.

## Por qué

- El catálogo solo tenía las colonias sembradas de Tula de Allende y se decidió cubrir todo el país.

## Decidido

- Solo se inserta: los `_id` existentes están referenciados. El radio de `en-punto` sigue en 2 000 m.

## A evitar

- Meter la carga en `db/entrega.js` o hacerla actualizar documentos existentes.
- Quitar la atribución a GeoNames: la licencia la exige.
- Cargar sin leer antes la simulación.
