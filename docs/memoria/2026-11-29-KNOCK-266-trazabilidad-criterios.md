# Trazabilidad de criterios de seguridad con la traza estricta (KNOCK-266)

## Qué cambió
Pruebas que ya verificaban un criterio reciben también su identificador (001 CA-02 y CA-03; 002 CA-05, CA-06 y CA-08; 013 CA-02 y CA-06; 028 CA-21 y CA-22; 053 CA-E01). Pruebas nuevas: 001 CA-04, 023 CA-E01, 039 CA-E01, 044 CA-E01 y 057 TC-HU-068-12. SecurityTest enlaza `InternalServiceTokens.cs`.

## Por qué
La traza estricta de `sdd_lint.py` dejó criterios sin prueba que los nombre.

## A evitar
No agregar un identificador a una prueba que no verifica el criterio. En 002 los criterios son transversales y se citan en pruebas representativas, no en cada ruta. 001 CA-04 es lectura estática de `deploy/`: no prueba la red desplegada. 013 CA-02 comprueba el vencimiento firmado en el enlace, no el rechazo del almacenamiento real.
