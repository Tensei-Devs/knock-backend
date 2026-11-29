# Workflows con versiones fijas y guarda contra forks (KNOCK-297)

## Qué cambió
`ci-pr.yml`: `semgrep==1.187.0` y `checkov==3.4.11` con `--only-binary :all:`; la descarga de Gitleaks fuerza `--proto '=https' --tlsv1.2`. `_governance.yml`: `jscpd@4.3.0` con `--ignore-scripts`; `actionlint-py` (solo existe como código fuente, no admite `--only-binary`) se sustituye por la CLI oficial `actionlint` 1.7.12 fijada por versión y suma SHA-256, como ya se hace con Gitleaks. `ci-deploy.yml`: el job `detect` exige además `workflow_run.event == 'push'` y que el repositorio de origen sea este. `sonarcloud.yml`: misma comprobación de repositorio y comentario que documenta por qué S7631 es un falso positivo.

## Por qué
SonarCloud (28-nov) marcó `githubactions:S8541`, `S8544`, `S6505`, `S6506` y tres `S7631`. En `ci-deploy.yml` la guarda era incompleta de verdad: `head_branch == 'main'` también lo cumple una PR de un fork con una rama llamada `main`, y `publish` tiene `id-token: write` y se autentica en Azure. En `sonarcloud.yml` la guarda `event == 'push'` ya existía en el `if` del job; Sonar no la ve.

## A evitar
No quitar `workflow_run.event == 'push'` de los jobs que hacen checkout del SHA de una corrida con secretos u OIDC. Al subir de versión semgrep, checkov, jscpd o actionlint, cambiar la versión y (para actionlint) la suma SHA-256 juntas. No volver a `pip install` sin versión ni `npx` sin `--ignore-scripts`.
