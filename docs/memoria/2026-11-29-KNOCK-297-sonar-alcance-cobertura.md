# Alcance de cobertura en SonarCloud (KNOCK-297)

## Qué cambió
`.github/workflows/sonarcloud.yml`: `sonar.coverage.exclusions` pasa de `tests/**` a `scripts/**,db/**,deploy/**,tests/**,**/Migrations/**`. Los seeders de demo (`*Seeder.cs`) siguen dentro del cálculo: se cubrirán con una prueba de humo, no se excluyen.

## Por qué
El análisis de SonarCloud del 28-nov mostró cobertura de 75,6 % porque el tooling de CI (`scripts/`, 3 358 líneas) y los scripts de base de datos (`db/`, 978 líneas) contaban como producto con 0 %. Sin tocar `sonar.exclusions`, esos archivos se siguen analizando en busca de issues; solo se quitan del cálculo de cobertura.

## A evitar
No usar `sonar.exclusions` para `scripts/` ni `.github/`: ocultaría las alertas de seguridad en vez de arreglarlas. No excluir los seeders de demo para subir el número.
