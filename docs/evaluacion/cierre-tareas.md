# Cierre del 3 y 4 de diciembre: tareas, criterios y evidencia (backend)

Hoja para cerrar en Jira (KNOCK-288 y las historias que cada PR indica). Las cifras de pruebas son las de `ci-pr` 47306418895 sobre `d5a34680`; lo comprobado en vivo es contra dev. La app y el panel están en `docs/EVALUACION.md` de `knock-frontend`.

## Terminadas

| Tarea | PR (commit en `main`) | Spec y criterios | Evidencia automatizada | Evidencia en vivo |
|---|---|---|---|---|
| Publicar y retirar fotos de trabajos con permiso del cliente | #542 (`55f76665`) | 050: CA-51, CA-F01 a CA-F03 | `Spec050PublicacionDeFotosTests` | Autorizar, publicar, revalidar, retirar y 404; recorrido 19 de 19 |
| Moderar el texto del perfil del técnico, sus servicios y la solicitud de oficio | #543 (`a099366e`) | 031: R-13 | `Spec047CacheYReglasTests` | Sin comprobación en vivo propia |
| Moderación en Identity (reportes y nombre de la cuenta) | #544 (`33a3e4c1`) | 031: CA-01, CA-05, CA-13 | `ProfileServiceTests`, `Spec031ModeradorIdentidadTests` | Nombre ofensivo 422; reporte ofensivo 422; reporte limpio 201 |
| Exigencia de App Check construida y apagada | #544 (`33a3e4c1`) | 065: CA-10, CA-12, CA-13 | `Spec065SeguridadTests`, `Spec065TerraformTests` | No se activa |
| Conexión rechazada del chat respondía 500 | #544 (`33a3e4c1`) | 065 (CA-009-JWT) | `Un_Rechazo_Sin_Formato_Aceptado_Responde_401_No_500_CA_009_JWT` | 401 en dev |
| Reportar y avisar cuando la visita se bloquea | #545 (`d5a34680`) | HU-038, spec 022: CA-B01 a CA-B03 | `Spec022EntregaVisitaBloqueadaTests`, `Spec022AvisoVisitaBloqueadaTests` | Recorrido en teléfono: ver `knock-frontend` |
| Despliegue, Terraform e índices | — | 005, 031 | `ci-deploy` en verde | Terraform: 1 creado, 1 modificado, 0 destruidos; `db/031` y `db/043-reportes` aplicados |
| Chat con dos réplicas de Messaging | — | 006, 034 | — | 12 de 12 conexiones reciben el mensaje; reconexión e historial; en tableta, el técnico escribe y el cliente lee y contesta (11:25 a 11:38 UTC) |
| Cierre de sesión, caché, compresión y transporte | — | 016, 010, 009 | Pruebas de seguridad (702) | 204 y luego 401; 304; Brotli; HTTP 301; TLS 1.0 y 1.1 rechazados |

## Pendientes

| Tarea | Qué falta | Quién |
|---|---|---|
| Límite por IP con el proxy de entrada (#546) | Firma de la enmienda de la spec 035, fusión, despliegue, `terraform apply` conservando Messaging en 2 y repetir el conteo antes del 429 | Firma: Tech Lead |
| Rulesets de ramas | Reactivarlos en los dos repositorios al terminar las integraciones | Tech Lead o sesión de cierre |
| Aviso de ausencia del técnico (HU-041, criterio 1) | No construido: la spec 064 solo registra y avisa | Requiere decisión de alcance |
| CDN de imágenes | La suscripción rechaza Front Door (ADR-007) | Bloqueado |
| Exigencia de App Check | Apagada: llegan peticiones legítimas sin token | Decisión posterior |
| Copias de seguridad automáticas | No existen | Sin asignar |
| Foto indebida rechazada en vivo | Sin comprobar | Sin asignar |
