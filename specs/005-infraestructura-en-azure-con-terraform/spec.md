# Spec 005 — Infraestructura en Azure con Terraform

> **Estado:** Aprobada · **Repositorio:** knock-backend · **Rector:** `constitution.md`

## 1. Objetivo
Definir en qué nube corre el backend, qué servicios usa y cómo se crea y se borra toda la infraestructura con comandos.

## 2. Alcance
**Dentro**
- Elección de la nube y los servicios de Azure que se usan.
- Módulos de Terraform (uno por servicio y uno compartido).
- Estado remoto, identidades y secretos.
- Los cuatro pasos manuales: crear, desplegar, eliminar lo desplegado y destruir.
- Región y límites de la suscripción de estudiante.

**Fuera**
- Pipeline de despliegue completo (spec 007).
- Estimación detallada de costos.

## 3. Requisitos
- **R-01:** Toda la infraestructura se describe con Terraform y se crea, cambia y borra con comandos.
- **R-02:** Hay un módulo por servicio (contenedor, identidad y secretos) y un módulo compartido (red, entorno de Container Apps, Key Vault, Blob Storage y registros).
- **R-03:** El estado de Terraform vive en un almacenamiento compartido de Azure.
- **R-04:** El pipeline entra a Azure con identidad federada y el rol mínimo sobre el grupo de recursos; no guarda contraseñas.
- **R-05:** Cada servicio lee sus secretos de Key Vault con una identidad administrada propia.
- **R-06:** Los recursos se crean solo en las cinco regiones que permite la suscripción; la base y los servicios van en la misma región, que es West US (ADR-006); el grupo de recursos puede estar en otra.
- **R-07:** El clúster gratuito de DocumentDB, único por suscripción, se importa y el paso de destruir lo excluye.

## 4. Criterios de aceptación
- **CA-01:** Dado un entorno vacío, cuando se ejecuta el paso de crear, entonces quedan la red, el entorno de contenedores, Key Vault, Blob Storage y los registros, sin servicios corriendo.
- **CA-02:** Dado `terraform plan` sin cambios, cuando se ejecuta, entonces no propone modificaciones.
- **CA-03:** Dado el paso de destruir, cuando termina, entonces el clúster gratuito de DocumentDB sigue existiendo.
- **CA-04:** Dado el repositorio, cuando se busca una contraseña o llave, entonces no se encuentra.

## 5. Contrato
No expone endpoints. Interfaces que fija: variables de Terraform (réplicas, tamaño, región, entorno), los cuatro procesos manuales y los nombres de los secretos en Key Vault.

## 6. Amenazas y controles
| Amenaza | Control |
|---|---|
| Credenciales del pipeline filtradas | Identidad federada (OIDC): el pipeline no guarda contraseñas y su rol es mínimo sobre el grupo de recursos |
| Un servicio lee secretos de otro | Una identidad administrada por servicio con acceso solo a sus secretos |
| Se borra por accidente el clúster gratuito de base de datos | El clúster se importa y el paso de destruir lo excluye; los pasos son manuales |
| Sobrecosto por recursos olvidados | Variables de réplicas, alertas de presupuesto y revisión semanal del consumo |

## 7. Plan de pruebas
| Tipo | ¿Aplica? | Motivo |
|---|---|---|
| Unitarias | Sí | Validación de variables (`terraform validate`) |
| Integración | Sí | `terraform plan` contra un entorno de prueba |
| Seguridad negativa | Sí | Revisión de la infraestructura con un analizador de Terraform |
| Humo / extremo a extremo | Sí | Crear, desplegar y destruir de punta a punta |
| Arquitectura | No | No aplica a infraestructura |
| Contrato | No | No hay contrato |

## 8. Decisiones
- **Azure:** el backend es .NET; la suscripción de estudiante da crédito sin tarjeta; Container Apps incluye uso mensual gratuito; y en la misma nube están la IA, los secretos, el almacenamiento y la monitorización.
- **Terraform:** es repetible, se revisa como código y permite levantar y tumbar todo en minutos, como se establece en los requerimientos.
- **Pasos manuales:** nada se crea ni se borra por accidente.
- **Una sola región para el backend:** replicarlo multiplicaría el costo; la CDN reparte las imágenes públicas.

## 9. Riesgos y dudas abiertas
- **Nota (2026-11-12, spec 037 R-11):** la entrega interna de avisos agrega dos secretos al Key Vault (`avisos-key-market` y `avisos-key-identity`) y exige que cada servicio solo lea el suyo (el módulo `service` ya asigna el rol «Key Vault Secrets User» por secreto, `deploy/modules/service/main.tf`) y que el gateway no enrute `/api/v1/interno/*`. Esta spec no cambia su contrato; los secretos y las variables se agregan en `deploy/apps/main.tf` al implementar la 037. **KNOCK-180** (fijar las redes conocidas de `ForwardedHeaders` en el despliegue) sigue por hacer y es un riesgo aparte: sin ella el límite por IP del gateway puede ver la IP del proxy.
- Ninguna duda abierta por ahora; se agregan aquí las que surjan al revisar la spec.

## Nota de enmienda (2026-11-29, nota informal del 2026-11-12)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-29» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: auditoría de specs del 2026-11-29 (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** la nota del 2026-11-12 (spec 037 R-11) no tiene línea de firma. Esta nota la deja como informativa y la pone al día.
- **Alcance de la nota del 2026-11-12:** informativa; ya decía que esta spec no cambia su contrato. No agrega reglas.
- **Estado verificado en `origin/sprint-05`:** los secretos `avisos-key-market` y `avisos-key-identity` existen en `deploy/apps/main.tf` y cada servicio recibe el suyo; las redes conocidas de `ForwardedHeaders` (`ForwardedHeaders__KnownNetworks__0`) se fijan en el mismo archivo. La credencial entre servicios la define después la spec 056.

## Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-04)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-04 (no hay contraseñas ni llaves en el repositorio) se verifica con la búsqueda de secretos. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-04 | Verificación (comando): `gitleaks detect --source . --config .gitleaks.toml`. Evidencia: Trabajo «Secretos (Gitleaks)» de la ejecución de CI de `sprint-05` https://github.com/Tensei-Devs/knock-backend/actions/runs/46348878698 (merge del PR #468, commit 2b174437): `success`. El trabajo corre `gitleaks detect --source . --config .gitleaks.toml --redact --exit-code 1` (`.github/workflows/ci-pr.yml`) y falla con cualquier hallazgo. |

## Nota de enmienda (2026-12-02, trazabilidad de CA-01 y CA-02)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-12-02 (trazabilidad de CA-01 y CA-02)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. Solo documentación: no cambia código, contratos ni valores.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno. La marca «(comando)» significa que se comprueba fuera de la traza, con la evidencia anotada en un PR: **mientras esa evidencia no exista, el criterio sigue sin cumplirse**.

| Caso | Verificación |
|---|---|
| CA-01 | Verificación (comando): `terraform apply` de `deploy/` sobre un entorno vacío, con la salida en el PR. Requiere Azure y la autorización de quien aprueba. Evidencia: pendiente. |
| CA-02 | Verificación (comando): `terraform plan` sobre ese entorno sin cambios en el código; debe no proponer modificaciones. Evidencia: pendiente. |

## Aprobación
- [x] Revisor 1 — nombre: José Julián Hernández Hernández fecha: 2026-11-04
- [x] Sin conflicto con la constitución
- [x] Enmienda 2026-11-29 — nombre: José Julián Hernández Hernández fecha: 2026-11-29
- [x] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- [x] Enmienda 2026-12-02 (trazabilidad de CA-01 y CA-02) — nombre: José Julián Hernández Hernández fecha: 2026-12-02
- **Estados:** Borrador → Aprobada (una persona; habilita el código) → Implementada (tras el merge)
