# KNOCK-269 — latencias secuenciales del catálogo

Medición del 14 de noviembre de 2026, `GET /api/v1/oficios` directo a Market local:

| Modo | Caché | p50 (ms) | p95 (ms) | p99 (ms) | n | Estados |
|---|---|---:|---:|---:|---:|---|
| 200 | fría | 10.303 | 22.976 | 37.115 | 100 | 200: 100 |
| 200 | caliente | 3.522 | 6.589 | 11.785 | 100 | 200: 100 |
| 304 | fría | 9.884 | 16.938 | 71.035 | 100 | 304: 100 |
| 304 | caliente | 3.915 | 8.011 | 16.633 | 100 | 304: 100 |

## Entorno y comandos

- Mac Intel Core i5-8257U a 1.40 GHz, 8 GiB, macOS 15.8.2; Docker 29.5.3.
- `deploy/docker-compose.local.yml`, proyecto aislado `knock269`: DocumentDB local y Redis, catálogo de ejemplo de 3 oficios; Market Release en el host, `Development`, directo en `127.0.0.1:5234`. Sin otro cliente durante la medición.
- Redis con TTL normal de catálogo de 86400 segundos; límite de peticiones de Market aumentado solo en local a 1000000. La conexión local a DocumentDB usó TLS con `tlsInsecure=true`, exclusivamente para su certificado autofirmado de prueba; no se usó un proxy ni se cambió código de producción.
- Preparación: `docker compose --env-file <archivo-local> -p knock269 -f deploy/docker-compose.local.yml up -d documentdb redis`, siembra con `mongosh --nodb --quiet --file db/entrega.js` y arranque de Market con `dotnet run --project src/Knock.Market.Api -c Release --no-build --no-restore --urls http://127.0.0.1:5234`; configuración y credenciales sintéticas solo en variables locales.
- Medición: `COMPOSE_PROJECT_NAME=knock269 COMPOSE_ENV_FILES=<archivo-local> KNOCK_BASE_URL=http://127.0.0.1:5234 tests/perf/cache-oficios-p95.sh`.

## Método y límites

Un único cliente secuencial hace 100 peticiones por combinación. Antes de cada fría borra únicamente `catalog:oficios` y comprueba su ausencia; tras cada petición comprueba que la misma clave volvió a existir en el Redis del compose. En `CatalogStore.FindActiveOficiosAsync`, una ausencia lleva a consultar MongoDB antes de repoblar la clave; esta es una verificación indirecta basada en esa ruta de código, no un perfilador de MongoDB. La generación `catalog:gen:oficios` no se borra: es un contador persistente para impedir resurrección de datos antiguos. El entorno aislado y un solo cliente evitan carreras de repoblación.

La pasada caliente empieza con una petición de calentamiento y comprueba que la clave siga presente. La 200 no envía `If-None-Match`; la 304 usa la ETag vigente obtenida antes de la pasada. Se valida el estado y la ETag de cada respuesta. Solo se cronometra `curl -w '%{time_total}'`; los comandos de Redis y la preparación quedan fuera. Los percentiles usan interpolación lineal entre posiciones `(n-1) × p`.

La primera ejecución completa se interrumpió por el límite de tiempo externo durante la cuarta pasada; la tabla procede de una segunda ejecución completa. Son mediciones locales con una muestra pequeña, no capacidad ni latencia de producción. El k6 existente de 5 usuarios virtuales queda como referencia de estabilidad bajo carga, no como comparación de caché fría contra caliente.


## Repetición del 30 de noviembre de 2026

Se ejecutó el mismo script, contra Market Release en `127.0.0.1:5234` con el proyecto Docker aislado `knock30catalog` y tres oficios de ejemplo. La corrida verificó los estados y las ETag, además de la presencia de la clave en Redis tras cada petición.

| Modo | Caché | p50 (ms) | p95 (ms) | p99 (ms) | n | Estados |
|---|---|---:|---:|---:|---:|---|
| 200 | fría | 11.771 | 18.601 | 26.653 | 100 | 200: 100 |
| 200 | caliente | 4.707 | 8.093 | 12.501 | 100 | 200: 100 |
| 304 | fría | 13.073 | 26.768 | 65.659 | 100 | 304: 100 |
| 304 | caliente | 4.700 | 7.695 | 10.236 | 100 | 304: 100 |

El p95 con caché caliente fue de 8.093 ms para HTTP 200 y de 7.695 ms para HTTP 304. En la misma corrida, la caché fría dio 18.601 ms y 26.768 ms respectivamente. Estos tiempos corresponden a la prueba local secuencial.

![Captura del informe renderizado con la salida de la medición local](catalogo-2026-11-30.png)

## Conclusión (2026-11-30)

La repetición con el mismo script confirmó el comportamiento esperado: las cuatro combinaciones devolvieron solo su estado (200 o 304) y la ETag vigente, y la clave `catalog:oficios` volvió a existir en Redis tras cada petición. Con caché caliente el p95 quedó en 8.093 ms (200) y 7.695 ms (304); con caché fría subió a 18.601 ms y 26.768 ms, el mismo orden que la medición del 14 de noviembre y consistente con el costo de repoblar la clave.

Son mediciones locales y secuenciales de 100 peticiones por combinación, con tres oficios de ejemplo y una sola instancia de Market. Sirven para comparar caché fría contra caliente y para detectar regresiones del script, no como capacidad ni latencia de producción. No se cambió código de producción, configuración del entorno ni el script de medición.
