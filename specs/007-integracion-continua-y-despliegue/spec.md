# Spec 007 — Integración continua y despliegue

> **Estado:** Aprobada · **Repositorio:** knock-backend · **Rector:** `constitution.md`

## 1. Objetivo
Definir las verificaciones automáticas de cada cambio y cómo el código llega de la computadora del equipo a la nube.

## 2. Alcance
**Dentro**
- Workflow por pull request con filtros por servicio.
- Compilación, formato, pruebas, arquitectura, secretos y dependencias.
- Construcción y publicación de la imagen de cada servicio.
- Despliegue desde la rama principal.

**Fuera**
- Escaneo dinámico (ZAP) y mutación incremental (Stryker): se activan cuando haya un servicio desplegado y una línea de base de pruebas.

## 3. Requisitos
- **R-01:** Cada PR detecta qué servicio cambió y construye y prueba solo ese.
- **R-02:** Cada PR corre restauración, compilación en Release, formato, pruebas unitarias, de integración y de arquitectura.
- **R-03:** Un job busca secretos y otro audita dependencias y licencias.
- **R-04:** Las acciones de terceros se fijan por SHA y los permisos del workflow son los mínimos.
- **R-05:** Al fusionar, el pipeline construye la imagen, la publica en el registro con la etiqueta de versión y despliega.
- **R-06:** Los secretos del pipeline viven en GitHub Secrets.
- **R-07:** Cada PR corre además análisis estático del código (Semgrep con reglas del proyecto), búsqueda de secretos (Gitleaks) y auditoría de dependencias y licencias; Dependabot propone las actualizaciones; y la imagen se escanea con Trivy antes de publicarse. Un hallazgo crítico bloquea.

## 4. Criterios de aceptación
- **CA-01:** Dado un PR que solo toca un servicio, cuando corre el CI, entonces solo se construye ese.
- **CA-02:** Dado un PR con una prueba fallida, cuando corre el CI, entonces el check falla y no se puede fusionar.
- **CA-03:** Dado un cambio aprobado y fusionado, cuando termina el despliegue, entonces la prueba de humo responde.
- **CA-04:** Dado un PR con un secreto de ejemplo o una dependencia con vulnerabilidad crítica, cuando corre el CI, entonces el check falla.

| Caso | Verificación |
|---|---|
| CA-01 | Inspección de la matriz de imágenes y del build .NET (comando). Ver el alcance comprobado en [tareas y evidencia](task.md#evidencia-de-ci-y-despliegue-knock-272). |
| CA-02 | Corrida de `ci-pr` con una prueba de integración y el gate fallidos (comando). Ver [tareas y evidencia](task.md#evidencia-de-ci-y-despliegue-knock-272). |
| CA-03 | Corrida histórica de `ci-deploy` en `main` con humo en verde (comando). Ver [tareas y evidencia](task.md#evidencia-de-ci-y-despliegue-knock-272). |
| CA-04 | Corrida de `ci-pr` con SCA y gate fallidos ante una dependencia vulnerable (comando). Ver [evidencia de KNOCK-202](../../docs/evidencia/KNOCK-202-ca04-sca.md). |

## 5. Contrato
No aplica. Interfaces que fija: los nombres de los checks obligatorios y las etiquetas de imagen con la versión.

## 6. Amenazas y controles
| Amenaza | Control |
|---|---|
| Una acción de terceros cambia y roba secretos | Acciones fijadas por SHA y permisos mínimos por job |
| Un secreto se filtra en los registros del pipeline | Los secretos viven en GitHub Secrets y los registros los ocultan |
| Se despliega código sin pasar las pruebas | El despliegue solo corre sobre la rama principal y después del CI en verde |

## 7. Plan de pruebas
| Tipo | ¿Aplica? | Motivo |
|---|---|---|
| Unitarias | Sí | Scripts de detección de cambios |
| Integración | Sí | Workflow ejecutado sobre un PR de prueba |
| Seguridad negativa | Sí | Secreto de ejemplo en un PR |
| Arquitectura | No | No aplica |
| Contrato | No | No aplica |

## 8. Decisiones
- **Un solo entorno desplegado desde `main`:** simplifica el costo y el proceso.
- **Acciones fijadas por SHA:** reduce el riesgo de cambios inesperados.

## 9. Riesgos y dudas abiertas
- Ninguna duda abierta por ahora; se agregan aquí las que surjan al revisar la spec.

## Nota de enmienda (2026-12-01, despliegue de lo no desplegado)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-12-01 (despliegue de lo no desplegado)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** la auditoría del 2026-12-01 encontró que la fusión #490 a `main` (`7999c4ea`) no disparó `ci-pr` ni `ci-deploy`. La fusión siguiente (`2a0164c3`) solo reconstruyó lo que cambió respecto de su primer padre (`git diff HEAD~1 HEAD`), así que Mensajería quedó con la imagen `fb710d09`, sin la ruta interna que usa el asistente (KNOCK-99). Esto incumple R-05 («al fusionar, el pipeline construye la imagen… y despliega»). José autorizó el 2026-12-01 corregir `ci-deploy.yml`.
- **DEP-01 (precisa R-05):** al desplegar desde `main`, cada servicio se compara contra el commit de la imagen que corre en su Container App (la etiqueta de la imagen es el SHA). Se reconstruye y despliega todo servicio cuyo código o cuyas bibliotecas compartidas cambiaron entre ese commit y el de `main`. Si no se puede leer la imagen viva o su etiqueta no es un SHA del historial, se reconstruyen los cuatro (dirección segura).
- **CA-05:** Dado un servicio que cambió en una fusión que no llegó a desplegarse, cuando se fusiona a `main` otro cambio que no lo toca, entonces `ci-deploy` lo reconstruye y despliega.
- **CA-06:** Dado un servicio cuya imagen viva ya corresponde a un commit sin cambios posteriores en su código, cuando corre `ci-deploy`, entonces no se reconstruye.
- **Decisiones tomadas sin consulta:** comparar contra la imagen viva y no contra la última corrida verde de `ci-deploy` (alternativa: guardar el último SHA desplegado como variable del repositorio).
- **No cambia:** la detección de cambios de los PR (R-01) ni los escaneos.

## Aprobación
- [x] Revisor 1 — nombre: José Julián Hernández Hernández fecha: 2026-11-04
- [x] Sin conflicto con la constitución
- [x] Enmienda 2026-12-01 (despliegue de lo no desplegado) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- **Estados:** Borrador → Aprobada (una persona; habilita el código) → Implementada (tras el merge)
