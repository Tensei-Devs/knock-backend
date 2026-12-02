# Spec 014 — Entrega del proyecto y reproducibilidad

> **Estado:** Aprobada · **Repositorio:** knock-backend · **Rector:** `constitution.md`

## 1. Objetivo
Definir qué se entrega al final del proyecto y cómo se comprueba que todo se puede levantar y tumbar desde cero.

## 2. Alcance
**Dentro**
- Script de la base de datos.
- Proyecto comprimido y su contenido.
- Ventana de evaluación y estado del entorno.
- Lista de verificación antes de entregar.

**Fuera**
- Presentación y material de exposición.

## 3. Requisitos
- **R-01:** El proyecto se entrega comprimido en `.rar` junto con el script de la base de datos.
- **R-02:** El script de la base de datos crea las colecciones, los índices y los datos de ejemplo desde cero y se genera y prueba durante el desarrollo, no al final.
- **R-03:** El archivo entregado no contiene secretos, claves, binarios ni datos personales reales.
- **R-04:** La infraestructura se levanta y se tumba con los comandos documentados.
- **R-05:** Durante la ventana de evaluación cada servicio de negocio y el gateway corren con al menos dos copias.
- **R-06:** Existe una lista de verificación previa a la entrega que se ejecuta y se registra.

## 4. Criterios de aceptación
- **CA-01:** Dada una instancia vacía, cuando se aplica el script de la base, entonces quedan las colecciones, los índices y los datos de ejemplo.
- **CA-02:** Dado el archivo entregado, cuando se busca un secreto, entonces no se encuentra.
- **CA-03:** Dado un entorno vacío, cuando se ejecutan los comandos de crear y desplegar, entonces el sistema responde.
- **CA-04:** Dada la ventana de evaluación, cuando se revisa el entorno, entonces hay dos copias por servicio de negocio.

## 5. Contrato
No aplica.

## 6. Amenazas y controles
| Amenaza | Control |
|---|---|
| Secretos en el archivo entregado | Revisión con el escáner de secretos y exclusión de archivos locales antes de comprimir |
| Entorno que no se puede reconstruir en la evaluación | Ensayo completo de crear, desplegar y destruir antes de la fecha |
| Sobrecosto por dejar dos copias encendidas fuera de la ventana | Variable de réplicas y revisión de consumo |

## 7. Plan de pruebas
| Tipo | ¿Aplica? | Motivo |
|---|---|---|
| Integración | Sí | Aplicar el script de la base en una instancia vacía |
| Seguridad negativa | Sí | Escaneo de secretos del archivo entregado |
| Humo / extremo a extremo | Sí | Ensayo de crear, desplegar y destruir |
| Unitarias | No | No hay lógica |
| Arquitectura | No | No aplica |

## 8. Decisiones
- **El script de la base se prueba durante el desarrollo:** es parte de la entrega y no debe improvisarse al final.
- **Ensayo previo:** evita sorpresas el día de la evaluación.

## 9. Riesgos y dudas abiertas
- Ninguna duda abierta por ahora; se agregan aquí las que surjan al revisar la spec.

## Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-02 y CA-04)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-02 se verifica con la búsqueda de secretos y CA-04 con las pruebas de Terraform del perfil de evaluación. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-02 | Verificación (comando): `gitleaks detect --source . --config .gitleaks.toml`. Evidencia: Trabajo «Secretos (Gitleaks)» de la ejecución de CI de `sprint-05` https://github.com/Tensei-Devs/knock-backend/actions/runs/46348878698 (merge del PR #468, commit 2b174437): `success`. El trabajo corre `gitleaks detect --source . --config .gitleaks.toml --redact --exit-code 1` (`.github/workflows/ci-pr.yml`) y falla con cualquier hallazgo. |
| CA-04 | Verificación (comando): `terraform -chdir=deploy/apps init -backend=false` y `terraform -chdir=deploy/apps test -var-file=envs/evaluacion.tfvars -var resource_group_name=rg-prueba -var subscription_id=00000000-0000-0000-0000-000000000000 -var image_tag=prueba` (Terraform 1.17.0) → `Success! 10 passed, 0 failed.` (salida 0). `evaluacion_dos_replicas_fijas_CA_034_01` comprueba mínimo y máximo de 2 réplicas en gateway, identity, messaging y market con el perfil de evaluación. |

## Nota de enmienda (2026-12-02, trazabilidad de CA-03)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-12-02 (trazabilidad de CA-03)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. Solo documentación: no cambia código, contratos ni valores.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno. La marca «(comando)» significa que se comprueba fuera de la traza, con la evidencia anotada en un PR: **mientras esa evidencia no exista, el criterio sigue sin cumplirse**.

| Caso | Verificación |
|---|---|
| CA-03 | Verificación (comando): sobre un entorno vacío, los comandos de crear y desplegar y una petición de salud que responda, con la salida en el PR. Requiere Azure y la autorización de quien aprueba. Evidencia: pendiente. |

## Aprobación
- [x] Revisor 1 — nombre: José Julián Hernández Hernández fecha: 2026-11-04
- [x] Sin conflicto con la constitución
- [x] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- [x] Enmienda 2026-12-02 (trazabilidad de CA-03) — nombre: José Julián Hernández Hernández fecha: 2026-12-02
- **Estados:** Borrador → Aprobada (una persona; habilita el código) → Implementada (tras el merge)
