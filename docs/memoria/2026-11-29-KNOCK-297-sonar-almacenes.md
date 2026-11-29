# Pruebas de `AccountStore` y de los almacenes de moderación (KNOCK-297)

## Qué cambió
`tests/DatabaseTest`: pruebas de consultas, programación y anulación del borrado y exportación en `AccountStore`; registro de uso en la base y caché y alerta en Redis para la moderación.

## Por qué
SonarCloud marcaba `AccountStore` (61 %) y `ModerationStores` (23 %) como los huecos de la capa de datos. `BusquedaStore`, `CatalogCache`, `SubidasImagenStore` y los seeders ya tenían pruebas que no se contaban.

## A evitar
Estas pruebas necesitan Docker (solo CI): no darlas por pasadas sin ver la corrida.
