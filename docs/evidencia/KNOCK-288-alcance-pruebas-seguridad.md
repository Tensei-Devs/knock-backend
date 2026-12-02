# Alcance real de las pruebas de seguridad (KNOCK-288)

Este documento dice **qué se verifica hoy y qué no**, para no presentar escaneos automáticos como una prueba de penetración. Nada de lo que sigue es una prueba de penetración independiente.

## Qué hay (con su evidencia)

| Capa | Qué hace | Dónde corre | Límite |
|---|---|---|---|
| SAST | Semgrep con reglas propias (`.semgrep/`) | `ci-pr` | Solo código propio; no ejecuta la aplicación |
| Dependencias | OSV, auditoría de paquetes, Dependabot | `ci-pr` y GitHub | Solo vulnerabilidades conocidas |
| Secretos | Gitleaks, secret scanning y push protection | `ci-pr` y GitHub | Solo patrones conocidos |
| Contenedores e infraestructura | Trivy, Dockle y Checkov | `ci-pr` y `ci-deploy` | Las imágenes se escanean antes de publicar; no están firmadas (ver `propuesta_firma_imagenes.md`) |
| DAST | ZAP baseline **pasivo**, dos corridas: sin sesión y con rutas y sesión ficticia (`tests/smoke/zap_rutas.py`), con reglas en `security/zap-rules.tsv` | `ci-pr`, trabajo `dast`, contra la pila local de CI | **No es escaneo activo** (no ataca, no fuzzea); no corre contra el entorno desplegado; las excepciones IGNORE están en `security/exceptions.yaml` con vencimiento |
| Autorización | Matriz por ruta con prueba de «sin sesión», «persona ajena» y «rol incorrecto» | `tests/SecurityTest` y de integración | Prueba lo que la matriz lista; una ruta nueva sin fila no se detecta sola |
| Validación de entradas | Filtro común (`AddKnockInputGuard`), topes de cuerpo, 400/422 con pruebas negativas | `tests/SecurityTest` | Pruebas escritas por el equipo, no fuzzing |
| Límites de abuso | Límites por IP y por persona (`docs/rate-limit-matrix.md`) | Aplicación y gateway | Contadores en Redis; un atacante distribuido no queda cubierto |
| Cabeceras | HSTS, CSP restrictiva de API, `nosniff`, `X-Frame-Options`, `Referrer-Policy`, `no-store` (`SecurityHeadersMiddleware`) | Todos los servicios | Comprobadas en vivo para el gateway el 2-dic |

## Sobre el cortafuegos de aplicaciones web (WAF)

- Un WAF gestionado (Front Door con WAF o Application Gateway) **tiene costo** y fue descartado por ADR-006 y ADR-007; la enmienda del 23-nov permite Front Door Standard **sin** WAF. No se crea ni se propone crear ese recurso aquí.
- Sin costo, lo que hay son controles de **aplicación** que cumplen parte de lo que haría un WAF: filtro de entradas, topes de tamaño, límites de peticiones, ruteo del gateway que solo expone rutas declaradas y cabeceras de seguridad. No detectan firmas de ataque (por ejemplo, cargas de inyección en cuerpos válidos), no tienen reglas administradas ni se actualizan solos.
- Por eso el control 25 de la matriz **no se declara cumplido**. Si el profesor acepta «controles de aplicación» como equivalente, es una decisión suya y se documenta como tal, no como un WAF.

## Autoevaluación interna contra OWASP ASVS (nivel 1, por capítulo)

No es una verificación del estándar. Es un mapa de dónde está la evidencia o la brecha, para que una persona del equipo revise a mano lo que no tiene prueba.

| Capítulo ASVS | Evidencia existente | Pendiente de revisión manual |
|---|---|---|
| V2 Autenticación | Firebase, TOTP del panel, specs 015 y 016 | Revisar recuperación de acceso y mensajes de error uniformes |
| V3 Sesión | Token corto con rotación y reuso detectado; revocación por dispositivo | Revisar expiración absoluta de la sesión del panel |
| V4 Control de acceso | Matriz de autorización (143 operaciones) | Rutas nuevas de #513 a #516 sin fila en la matriz |
| V5 Validación y codificación | Filtro común, 422/400, pruebas negativas | Salida a la IA y a plantillas de avisos |
| V7 Registro | Redacción de datos personales | Revisar que ningún registro nuevo incluya cuerpos de petición |
| V8 Protección de datos | Cifrado de CURP y dispositivos (llave de CURP sin encender) | Retención de `uso_ia` |
| V9 Comunicación | HTTPS, HSTS | Redis sin TLS interno (control 22) |
| V12 Archivos | Cuarentena, Content Safety y tipos permitidos | Prueba en vivo con una foto indebida |
| V13 API | Contrato en CI (oasdiff), límites | Alcance de los endpoints internos |
| V14 Configuración | Imágenes escaneadas, Dockle, Checkov | Dev corre en `Development` (control 26) |

Una prueba de penetración independiente (control 42) sigue **sin hacerse**: requiere a una persona ajena al equipo y no está en el alcance sin costo.
