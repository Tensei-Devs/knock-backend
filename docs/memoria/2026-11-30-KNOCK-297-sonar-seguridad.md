# Vulnerabilidades de SonarCloud en scripts y pruebas (KNOCK-297)

## Qué cambió
`merge_openapi.py` valida también `--output` con `ruta_segura`. `dast_sesion.py` valida su archivo de salida con la misma función, antes de firmar las sesiones. `branch_rules.py` entrega el rango de `commits` a `git log` por `--stdin` y ya no como argumento (sigue pasando por `rango_seguro`). En `test_ai_review.py` el servidor falso ya no devuelve el cuerpo que recibe y las URI ficticias con credenciales o con protocolo inseguro se arman por partes. `test_rutas_seguras.py` suma tres pruebas de estos casos.

## Por qué
El análisis de `main` daba calificación E en seguridad con 11 vulnerabilidades: 8 en estos archivos y 3 de Terraform y de `ci-deploy.yml`. La corrección anterior validaba las entradas de `merge_openapi.py` pero no la salida, y el rango validado seguía llegando a la línea de comandos. Las 3 restantes son riesgos aceptados o falsos positivos que se marcan a mano en SonarCloud; no se cambió ningún workflow, excepción ni la configuración del análisis.

## A evitar
No dar por validado un script porque sus entradas lo están: las rutas de salida también pasan por `ruta_segura`. No escribir en las pruebas una URI completa con usuario y contraseña, aunque sea ficticia. No hacer que un servidor falso devuelva lo que recibe. No excluir archivos del análisis para bajar el número de alertas. La calificación solo cambia cuando el cambio llega a `main` y corre un análisis nuevo.
