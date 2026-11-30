# Tareas 055 — Biblioteca técnica compartida (`Knock.Hosting`) (KNOCK-251, KNOCK-280, KNOCK-281)

> **Estado:** etapas 1 y 2 en `sprint-05`; etapa 3 pendiente. Conciliado contra el código de `sprint-05` el 2026-11-23: cada «hecha» cita su evidencia; lo que no pude comprobar queda «parcial» o «pendiente». Ninguna tarea nueva se ejecuta sin que una persona lo indique.
>
> **Jira (2026-11-30):** KNOCK-251 (etapa 1) en Listo. T-11 sigue parcial (falta la sección de `docs/arquitectura.md`) y la etapa 3 sigue en KNOCK-281.

## Etapa 1 — KNOCK-251

| Tarea | Qué se hace | Cubre | Estado |
|---|---|---|---|
| T-01 | Enmienda a la constitución (versión 1.2.0) y spec Aprobada antes del primer commit de código | §12 | hecha (`constitution.md` §4 y estructura del repositorio nombran `Knock.Hosting` y `Knock.Hosting.Data`; aprobaciones de la spec) |
| T-02 | Crear `src/Knock.Hosting` (`net11.0`, `FrameworkReference` a ASP.NET Core), incluirlo en `Knock.slnx`, sin referencias a servicios ni a `Knock.Contracts` | R-01, R-02 · CA-01 | hecha (`src/Knock.Hosting/Knock.Hosting.csproj`; `HostingLibraryBoundaryTests.No_Referencia_Servicios_Ni_Contratos_CA_055_01`) |
| T-03 | Mover `AddKnockForwardedHeaders` y la lectura del gateway; borrar las copias | R-10, R-08 · CA-03, CA-04 | hecha (`src/Knock.Hosting/ForwardedHeaders`; `Gateway_Sin_Copia_Propia_De_Los_Encabezados_Reenviados_CA_055_03`) |
| T-04 | Mover el redactor (`TelemetryRedactor`, `RedactingJsonFormatter`, procesadores) y borrar las cuatro copias | R-11, R-08 · CA-03, CA-05 | hecha (`src/Knock.Hosting/Logging/TelemetryRedactor.cs`; ningún servicio define `TelemetryRedactor`) |
| T-05 | Pruebas de arquitectura de las fronteras de la biblioteca, con un caso negativo | R-03, R-06 · CA-02 | hecha (`tests/ArchitectureTest/HostingLibraryBoundaryTests.cs`: `Sin_Controladores_Ni_Modulos_CA_055_02` y `La_Regla_Puede_Fallar_CA_055_02`) |
| T-06 | Pruebas por proyecto de que cada uno usa la implementación compartida (`Spec055ForwardedHeadersTests`, `Spec055RedaccionTests`) y regresión de las specs 006, 011, 035 y BUG-005 | R-12 · CA-04, CA-05, CA-06 | hecha (2026-11-30): `Spec055ForwardedHeadersTests` (CA_055_04) y `Spec055RedaccionTests` (CA_055_05) en `IntegrationTest`; CI completo en verde en `sprint-05` (run 46363442297, commit 149b72ae), con el job de integración y jscpd |
| T-07 | `Dockerfile` de los cuatro componentes copian `Knock.Hosting` y su `packages.lock.json` | R-14 · CA-09 | hecha (los 4 `Dockerfile`; Gateway, Identity y Market verificados línea a línea, Messaging por la misma plantilla) |
| T-08 | `SHARED` de `ci-pr.yml` y `ci-deploy.yml` incluye `^src/Knock\.Hosting/` y `CODEOWNERS` agrega `/src/Knock.Hosting/` | R-15 · CA-10 | hecha (2026-11-24, KNOCK-266): `SHARED` de ambos flujos incluye `^src/Knock\.Hosting(\.Data)?/` (cubre también `Knock.Hosting.Data`) y `CODEOWNERS` agrega `/src/Knock.Hosting/` y `/src/Knock.Hosting.Data/`. Revisión por par y `security-reviewer` omitidas por decisión de José (2026-11-24); autorrevisión hecha por el asistente de código con IA (no por una persona): la expresión solo amplía qué servicios se construyen, no concede permisos |
| T-09 | `**/Knock.Hosting/**/*.cs` en `mutate` de `stryker-config.json` | R-18 · CA-14 | hecha (`stryker-config.json`) |
| T-10 | Retirar EXC-020 y acotar EXC-007 (sin `TelemetryRedactor.cs`); regenerar `clones-baseline.json` | R-13 · CA-07, CA-08 | hecha en este cambio (`security/exceptions.yaml`: EXC-020 retirada, EXC-007 acotada); la base de clones se regenera con `python scripts/codemap.py --update-baseline` si el CI lo pide |
| T-11 | `Memoria.md` con la decisión y `docs/arquitectura.md` con la biblioteca | §12 | parcial (verificado 2026-11-29, KNOCK-266): la constitución nombra la biblioteca y hay entradas en `docs/memoria/` por cada etapa, pero `docs/arquitectura.md` no menciona `Knock.Hosting`, `Knock.Hosting.Data` ni `Knock.Hosting.Mvc`; falta esa sección |

## Etapa 2 — KNOCK-280

| Tarea | Qué se hace | Cubre | Estado |
|---|---|---|---|
| T-12 | Mover `SharedRateLimiter`, `RedisRequestCounter` y `RateLimitingExtensions`; borrar las copias | R-08 · CA-11 | hecha (`src/Knock.Hosting/RateLimiting`; PR #257) |
| T-13 | Retirar EXC-025 y la parte de rate limiting de EXC-021 | R-13 · CA-11 | hecha para EXC-025 (no existe en `security/exceptions.yaml`); EXC-021 sigue por las demás piezas |
| T-14 | `HostingLibraryBoundaryTests.Servicios_Sin_Copias_De_La_Etapa_2_CA_055_11` | CA-11 | hecha: `HostingLibraryBoundaryTests.Servicios_Sin_Copias_De_La_Etapa_2_CA_055_11` en `tests/ArchitectureTest` |
| — | `KeyedGate` (turnos por clave con relectura) agregado a `Knock.Hosting.Concurrency` por las auditorías de concurrencia (#270) | R-04 | **hecho sin estar en el catálogo de §3.2:** requiere la enmienda de R-04 (cambiar la spec con dos aprobaciones y entrada en `Memoria.md`) |

## Etapa 3 — KNOCK-281

| Tarea | Qué se hace | Cubre | Estado |
|---|---|---|---|
| T-15 | `LoggingExtensions` y `ObservabilityExtensions` a `Knock.Hosting` | R-08 · CA-12 | hecha (`src/Knock.Hosting/Logging/LoggingExtensions.cs` y `Observability/ObservabilityExtensions.cs`; sin copias en los cuatro proyectos; EXC-007 retirada) |
| T-16 | `RedisExtensions` y `HealthExtensions` a `Knock.Hosting`; `MongoExtensions` y la parte técnica de `DataExtensions` a `src/Knock.Hosting.Data` (no existe) | R-07a · CA-12, CA-13 | hecha (`RedisExtensions` y `HealthExtensions` en `src/Knock.Hosting`; `MongoExtensions` en `src/Knock.Hosting.Data`, que solo referencian los tres servicios; `DataExtensions` de cada servicio conserva solo la clave de su base; `Sin_MongoDB_En_Hosting_Ni_Gateway_CA_055_13`) |
| T-17 | `SecurityHeadersMiddleware`, `HstsExtensions`, `ProblemResponses`, `CorsExtensions`/`CorsMiddleware`, `RequestBodyLimitMiddleware`, `JwtSettings` y la validación del JWT | R-08 · CA-12 | hecha en esta rama: la política CORS del gateway pasa a `Knock.Hosting.Http` y conserva `UseCors`, las listas explícitas y su posición en el pipeline. La protección contra copias de CA-12 incluye `CorsExtensions`. |
| T-18 | `JsonCompressionMiddleware` y la validación de opciones de caché | R-08 · CA-12 | parcial: `JsonCompressionMiddleware` y la validación de opciones de caché ya están en `Knock.Hosting` (`Http/`), sin copias; EXC-018 sigue por el método `Matches` de `MeController` y `OficiosController`, que no está en el catálogo de §3.2 (se necesita la enmienda de R-04 para moverlo o aceptar la copia) |
| T-19 | El resto de `Common/` y `Hosting/` de Identity copiado de Market | R-08 · CA-12 | hecha en lo movible (2026-11-25, KNOCK-266): `ApiVersioningExtensions` y `PrivateNoStoreAttribute` pasaron a `Knock.Hosting.Mvc` (biblioteca aparte para que el gateway no cargue `Asp.Versioning.Mvc`) y `SecurityExtensions`/`SecuritySettings` a `Knock.Hosting/Security/`; se borraron las copias de Identity y Market y los marcadores EXC-015 de esos archivos. `ValidationExtensions`, `OpenApiExtensions`, `DomainExceptionHandler`, `ModulesExtensions`, `AuthenticationExtensions` y `DomainException` **no** se mueven: usan tipos de dominio o de módulos propios de cada servicio, que R-03 prohíbe mover. La enmienda de la spec 055 (proyecto nuevo y R-04) queda sin firmar |
| T-20 | Retirar EXC-007, EXC-008, EXC-015, EXC-016, EXC-018 y EXC-021; `**/Knock.Hosting.Data/**/*.cs` en `mutate` de Stryker | R-13, R-18 · CA-12 | pendiente (EXC-015, EXC-016, EXC-018 y EXC-021 renovadas el 2026-11-24 hasta 2027-01-15 en KNOCK-266, cada una con su plan por pieza; se retiran cuando T-17 a T-19 muevan lo que les queda; revisión por par y `security-reviewer` omitidas por decisión de José, autorrevisión hecha por el asistente de código con IA)**Nota (enmienda 2026-11-24, pendiente de firma):** EXC-018 no se retira con esta tarea: queda renovada y acotada al método `Matches` (fuera del catálogo de §3.2) hasta una enmienda futura de R-04; los tipos de opciones de Redis y MongoDB son `public` para `DatabaseTest` (R-06 enmendada) |
| T-21 | `HostingLibraryBoundaryTests.Servicios_Sin_Copias_Del_Catalogo_CA_055_12` y `Sin_MongoDB_En_Hosting_Ni_Gateway_CA_055_13` | CA-12, CA-13 | parcial: `Sin_MongoDB_En_Hosting_Ni_Gateway_CA_055_13` existe; `Servicios_Sin_Copias_Del_Catalogo_CA_055_12` existe y cubre las piezas ya movidas (registro, observabilidad, Redis, salud, Mongo, encabezados de seguridad, HSTS, JWT, compresión, `ProblemResponses`, `RequestBodyLimitMiddleware`, `CorsMiddleware`, `SecurityExtensions`, `SecuritySettings` y su validador); el 2026-11-25 se agregaron `Servicios_Sin_Copias_De_Las_Piezas_De_Mvc_CA_055_12`, `Gateway_Y_Hosting_No_Dependen_De_Mvc_CA_055_12` y `Hosting_Mvc_No_Referencia_Servicios_Ni_Contratos_Ni_Datos_CA_055_01` (65/65 arquitectura en local). Falta la etapa 3 completa |

## Definición de terminado
- Los casos CA de `spec.md` tienen prueba con su ID; `python scripts/sdd_lint.py --trace 055` en OK, salvo CA-11 y CA-12 hasta sus etapas y los marcados «(comando)».
- Gates de `AGENTS.md §5` en verde, par revisor y `Memoria.md` al día.
- Revisión por par y `security-reviewer` omitidas por decisión de José (2026-11-24) en el PR de seguridad de T-17; autorrevisión de seguridad hecha (sin presentarla como hecha por una persona).
