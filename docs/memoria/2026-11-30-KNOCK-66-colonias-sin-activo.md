# KNOCK-66: la búsqueda rechazaba todas las colonias

## Qué cambió

`BusquedaSource` acepta la colonia que existe y no tiene `activo: false`. Antes exigía `activo: true`. Se agregan una prueba unitaria del filtro y un caso de integración con la colonia sin el campo y con la colonia en falso.

## Por qué

El recorrido real del 30 de noviembre contra dev recibió 422 en `GET /api/v1/busqueda` con un texto válido. Ni `db/seeds/catalog/colonias.json` ni `CatalogSeeder` escriben `activo` en las colonias, así que toda búsqueda con una colonia real respondía `colonia_not_found`. El plan de la spec 020 ya establece que el catálogo de colonias no tiene indicador de «activa».

## A evitar

- Las pruebas de la búsqueda insertaban la colonia a mano con `activo: true`, un campo que la siembra no produce: los datos de prueba deben tener la forma de los sembrados.
- No arreglar esto escribiendo el campo en la base: la siguiente siembra reemplaza el documento y lo borra.
