# La cobertura incluye las pruebas de base de datos (KNOCK-297)

## Qué cambió
`ci-pr.yml`: el job de base de datos recoge cobertura (`--collect:"XPlat Code Coverage"`) y el job de cobertura combinada lo espera y suma su informe, que es el que lee el análisis de SonarCloud.

## Por qué
Los cinco seeders de demo y varios almacenes (`BusquedaStore`, `CatalogCache`, `SubidasImagenStore`) aparecían con cobertura baja o 0 % en SonarCloud aunque tienen pruebas en `tests/DatabaseTest`: ese informe nunca se generaba.

## A evitar
Al agregar un proyecto de pruebas, comprobar que su job recoge cobertura y que el job combinado descarga su artefacto, antes de escribir pruebas nuevas para «código sin cubrir».
