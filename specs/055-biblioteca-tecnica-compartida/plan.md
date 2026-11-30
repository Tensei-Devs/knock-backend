# Plan 055 — Biblioteca técnica compartida (`Knock.Hosting`) (KNOCK-251, KNOCK-280, KNOCK-281)

> Parte de `spec.md` (estado Aprobada, con sus enmiendas del 2026-11-24 y 2026-11-25). Redactado el 2026-11-29 a partir de la spec y de lo que ya hace el código de `sprint-05`; no agrega requisitos.

## Enfoque
Mover sin cambiar comportamiento (spec §13): cada pieza del catálogo cerrado de §3.2 pasa completa a una biblioteca técnica, se borran todas sus copias y sus marcadores `jscpd:ignore` en el mismo PR (R-08), y las pruebas que recorrían las copias apuntan a la implementación compartida sin perder ningún caso (R-12). Se hace por etapas, con el mismo molde:
1. **Etapa 1 (KNOCK-251).** Enmienda 1.2.0 de la constitución, proyecto `src/Knock.Hosting` (`net11.0`, `FrameworkReference` a ASP.NET Core, sin referencias a servicios ni a `Knock.Contracts`), encabezados reenviados del gateway y de los tres servicios, el redactor de registros y sus procesadores. Cambios de compilación y CI que necesita un proyecto compartido (Dockerfile, `SHARED`, `CODEOWNERS`, Stryker). Retira EXC-020 y acota EXC-007.
2. **Etapa 2 (KNOCK-280).** Límite de peticiones (`SharedRateLimiter`, `RedisRequestCounter`, `RateLimitingExtensions`) con los valores de las specs 006 y 009 sin cambios. Retira EXC-025.
3. **Etapa 3 (KNOCK-281).** El resto del catálogo: registro y observabilidad, Redis y salud, MongoDB en `src/Knock.Hosting.Data` (R-07a, para que el gateway no cargue `MongoDB.Driver`), encabezados de seguridad, HSTS, CORS, límite de cuerpo, `ProblemResponses`, JWT, compresión y validación de opciones de caché. Retira las excepciones restantes.
4. **Enmiendas posteriores del catálogo (§14 punto 5 y notas del 2026-11-24 y 2026-11-25).** `Knock.Hosting.Security` con la credencial de servicio de la spec 056 y `Knock.Hosting.Mvc` (versionado de la API y `PrivateNoStoreAttribute`) como biblioteca aparte para que el gateway no cargue `Asp.Versioning.Mvc`.
5. **Fronteras por pruebas de arquitectura.** Una clase con reglas positivas, una regla que puede fallar (caso negativo) y la lista de piezas prohibidas en los servicios por etapa, para que la biblioteca no se vuelva un cajón de sastre (R-03, R-04).

Lo que no se mueve y por qué: `ValidationExtensions`, `OpenApiExtensions`, `DomainExceptionHandler`, `ModulesExtensions`, `AuthenticationExtensions` y `DomainException` usan tipos de dominio o de módulos propios de cada servicio (R-03); el método `Matches` de ETag (EXC-018) no está en el catálogo y moverlo pide enmendar R-04.

## Archivos que se crean o cambian
- `src/Knock.Hosting/` (`ForwardedHeaders/`, `Logging/`, `Observability/`, `RateLimiting/`, `Redis/`, `Health/`, `Security/`, `Http/`, `Lifecycle/`, `Procesos/`, `OpenApi/`, `Concurrency/`) y su `packages.lock.json`.
- `src/Knock.Hosting.Data/` (`MongoExtensions`, `ConsultaDeAlertasMongo`) y `src/Knock.Hosting.Mvc/` (`ApiVersioningExtensions`, `PrivateNoStoreAttribute`).
- `Hosting/` y `Common/` del gateway, Identity, Messaging y Market: se borran las copias y `KnockApplicationExtensions` encadena las llamadas a la biblioteca.
- `Knock.slnx` y los `.csproj` de los cuatro proyectos (`ProjectReference`); los cuatro `Dockerfile` (copian la biblioteca y su `packages.lock.json` antes del `restore`, R-14).
- Archivos protegidos que cambia o autoriza una persona (R-15): `.github/workflows/ci-pr.yml` y `ci-deploy.yml` (expresión `SHARED`) y `.github/CODEOWNERS`.
- `stryker-config.json` (`mutate` con `Knock.Hosting`, `Knock.Hosting.Data` y `Knock.Hosting.Mvc`, R-18) y `constitution.md` (§4 y estructura del repositorio; la misma enmienda en `.specify/memory/constitution.md`).
- `security/exceptions.yaml` (retiro de EXC-020 y EXC-025, acotado de EXC-007; renovación de las que quedan) y `docs/architecture/clones-baseline.json` (se regenera con `python scripts/codemap.py --update-baseline`).
- `tests/ArchitectureTest/HostingLibraryBoundaryTests.cs`, `tests/IntegrationTest/Hosting/` (`Spec055ForwardedHeadersTests`, `Spec055RedaccionTests`, `Spec055Hosts`) y las suites existentes de las specs 006, 011, 035 y BUG-005 apuntadas a la implementación compartida.
- `docs/memoria/` (una entrada por PR), `docs/arquitectura.md` y `Memoria.md`.

## Dependencias
- Specs 001 (R-04 y R-06), 006 (encabezados reenviados y límite compartido), 011 (registro y redacción), 012 (puntos por componente), 035 (redacción de consultas), 056 (credencial de servicio) y BUG-005.
- Antes de la etapa 1: spec Aprobada y enmienda de la constitución con dos aprobaciones (§11). Etapa 2 después de KNOCK-247; etapa 3 después de la etapa 2.
- Sin paquetes nuevos: solo Serilog y OpenTelemetry (etapa 1), `JwtBearer` (credencial de servicio), StackExchange.Redis (etapa 2), MongoDB.Driver solo en `Knock.Hosting.Data` y `Asp.Versioning.Mvc` solo en `Knock.Hosting.Mvc`, con las versiones que ya usaban los servicios (R-07).
- Cada PR que toca la biblioteca declara `puntos-<componente>-N` con al menos `-1` por componente afectado (R-16).

## Orden y paralelismo
1. Constitución y spec Aprobada, y los cambios protegidos de CI y `CODEOWNERS` (van antes o en el mismo PR que el proyecto, R-15).
2. Proyecto `Knock.Hosting` vacío con su prueba de fronteras; luego encabezados reenviados y redactor (se pueden mover a la vez, son piezas independientes) y las pruebas por proyecto.
3. Retiro de EXC-020 y acotado de EXC-007, regeneración de la base de clones, `Dockerfile` y Stryker.
4. Etapa 2 sobre el molde de la etapa 1; la etapa 3 por piezas (cada una es un PR que borra sus copias) y `Knock.Hosting.Data` antes de mover `MongoExtensions`.
5. Al final de cada etapa: retiro de sus excepciones y su prueba «sin copias» (`..._CA_055_03`, `..._CA_055_11`, `..._CA_055_12`).

## Verificación
- `python scripts/sdd_lint.py --trace 055` sin faltantes; los casos «(comando)» (CA-06 a CA-10 y CA-14) con su salida en el PR de cada etapa (`dotnet test` con el filtro de las specs 006, 011 y 035, `jscpd`, `codemap.py --check`, `check_exceptions.py` y el job `detect` del CI).
- Comandos de `AGENTS.md`; `Memoria.md` y la entrada de `docs/memoria/` al día.
