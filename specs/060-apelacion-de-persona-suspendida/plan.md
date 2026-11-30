# Plan 060 — Apelación de una persona suspendida (KNOCK-124)

> Parte de `spec.md` (estado Aprobada). Redactado el 2026-11-29 a partir de la spec y de lo que ya hace el código de `sprint-05`; no agrega requisitos.

## Enfoque
1. **Reglas puras primero.** Validador del cuerpo (`texto` de 8 a 500) y reglas de la apelación (una sola vez por decisión, idempotencia por texto, una abierta a la vez, ninguna tras un rechazo) con pruebas unitarias.
2. **Prueba del control del número sin sesión.** La ruta pública reutiliza el verificador de `idToken` de Firebase de la spec 015 (expone `auth_time`; se exige de hasta 10 minutos) y no emite tokens de Knock (R-01, D-02). La persona se busca por la huella HMAC del número; sin cuenta, cuenta no suspendida o sin decisión apelable responden la misma 404 `not_found` (R-02).
3. **Servicio y almacén en `Safety`.** `SuspensionAppealService` y `SuspensionAppealStore` crean la apelación sobre `reportes.apelacion` (con `origen` y `resuelta`, sin colección ni índice nuevos) con relectura y `KeyedGate`, y la asignan a otra persona del panel o la marcan «misma persona» (spec 043 R-21). Mientras está pendiente la suspensión se mantiene (spec 059 R-14).
4. **Vigencia de la suspensión.** `usuarios.suspension.venceEn` (7 días) en la suspensión gradual y la tarea programada `VencerSuspension` (catálogo de la spec 054) que llama a `Reactivar`; la crítica no vence (R-06a).
5. **Resolución desde el panel.** `AdminApelacionesController` y `SuspensionAppealResolutionService`: permiso `reports:resolve` y doble factor; aceptar llama a `Reactivar` de la spec 059 en la misma transacción, rechazar cierra la apelación; auditoría en `panel_auditoria` y `ApelacionResuelta` en la bandeja solo para auditoría (sin push).
6. **Límites, gateway y registros.** Política `suspension-apelacion` en `IdentityRateLimits` (5 por hora por número y 20 por hora por IP) y tope de cuerpo de 2 KiB; ruta pública en el gateway sin autorización de Knock; redacción para que `idToken`, número y textos no salgan en registros, auditoría ni errores.

## Archivos que se crean o cambian
- `src/Knock.Identity.Api/Modules/Safety/`: `Controllers/V1/SuspensionAppealController.cs`, `Services/SuspensionAppealService.cs`, `Services/SuspensionAppealResolutionService.cs`, `Data/SuspensionAppealStore.cs`, `Domain/SuspensionAppealRules.cs`, `Dtos/SuspensionAppealDtos.cs`, `Validators/SuspensionAppealValidators.cs`, `SafetyModuleExtensions.cs` (registro y manejador `VencerSuspensionHandler`) y `Controllers/V1/AdminApelacionesController.cs` (la spec lo llamaba `PanelAppealResolutionController`).
- `src/Knock.Identity.Api/Modules/Moderation/` (`ReportReviewStore`, `ReportReviewService`: vínculo con la decisión del reporte) y `Hosting/Procesos/` (`CatalogoDeTareas.VencerSuspension`, `OutboxEventos` y `EntregaInternaHttp` para `ApelacionResuelta`).
- `src/Knock.Identity.Api/Hosting/IdentityRateLimits.cs` (política `suspension-apelacion`).
- `src/Knock.Gateway/appsettings.json` (ruta pública `identidad-suspension-apelacion`; la de panel entra por `panel-admin`).
- `tests/UnitTest/Safety/Spec060ReglasTests.cs`, `tests/IntegrationTest/Identity/Spec060ApelacionSuspensionTests.cs` y `Spec060ResolucionTests.cs`, casos de `GatewayRoutingTests` y los negativos de `tests/SecurityTest/Identity/`. La spec los reparte en `SecurityTest/Spec060*SeguridadTests` y `UnitTest/Spec060RegistrosTests`; lo que importa para el trazador es el ID `CA_060_NN` en el nombre.
- `docs/openapi.identity.v1.json` (regenerado con `scripts/export_openapi.py`), `docs/endpoints.md`, `docs/rate-limit-matrix.md`, `docs/events.md` (`ApelacionResuelta`) y una entrada en `docs/memoria/`.

## Dependencias
- Specs 043 (REP-03, R-21 y R-22), 059 (R-14, R-15, `Reactivar`), 033 (panel y doble factor), 053 (R-20, REP-05), 015 y 016 (huella del número y verificación de Firebase), 054 (bandeja y tareas programadas) y 056 (credencial de servicio de las rutas internas).
- Sin dependencias nuevas. Las pruebas con el emulador de Firebase corren en el CI (duda abierta de la spec, §15).

## Orden y paralelismo
1. Reglas y validador (T-01) y el verificador de `idToken` reutilizado (T-02), en paralelo.
2. Servicio y almacén (T-03), luego la vigencia con la tarea programada (T-03a).
3. Ruta pública con límites (T-04) y resolución del panel (T-05) se pueden hacer a la vez; después gateway (T-06), seguridad negativa (T-07) y registros (T-08).
4. Contrato y documentación (T-09) y los gates (T-10) al final.

## Verificación
- `python scripts/sdd_lint.py --trace 060` sin faltantes (CA-01 a CA-13); los gates de `AGENTS.md §5`; `docs/memoria/` al día.
- Par revisor y `security-reviewer` (hay autenticación y reactivación de cuentas): los hace una persona.
