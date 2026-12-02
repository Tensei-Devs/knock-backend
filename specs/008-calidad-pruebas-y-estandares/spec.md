# Spec 008 — Calidad, pruebas y estándares

> **Estado:** Aprobada · **Repositorio:** knock-backend · **Rector:** `constitution.md`

## 1. Objetivo
Definir las reglas de código y los tipos de pruebas que se esperan en todo el repositorio.

## 2. Alcance
**Dentro**
- `.editorconfig` y analizadores de .NET.
- Convenciones de nombres y complejidad máxima.
- Tipos de pruebas y cobertura mínima.
- Definición de terminado.

**Fuera**
- Pruebas de rendimiento y de mutación (se activan después).

## 3. Requisitos
- **R-01:** Los warnings se tratan como errores.
- **R-02:** La complejidad ciclomática por método es de 10 como máximo.
- **R-03:** Código y comentarios técnicos en inglés; specs y documentación en español.
- **R-04:** Cada criterio de aceptación de una spec tiene al menos una prueba que falla si la lógica está mal.
- **R-05:** La cobertura mínima es del 60 % de líneas y del 50 % de ramas.
- **R-06:** Las pruebas de integración y de base de datos usan servicios reales en contenedor con Testcontainers (`documentdb-local` para MongoDB, y Redis); los dobles solo en pruebas unitarias.
- **R-07:** No se agregan dependencias sin evaluar necesidad, licencia, mantenimiento y vulnerabilidades.
- **R-08:** El nombre de cada prueba lleva el identificador del criterio que cubre (por ejemplo, `..._CA_01`), para poder trazar criterio y prueba con un script.

## 4. Criterios de aceptación
- **CA-01:** Dado un método con complejidad mayor a 10, cuando se compila, entonces el analizador lo marca.
- **CA-02:** Dado un PR que baja la cobertura del mínimo, cuando corre el CI, entonces falla.
- **CA-03:** Dada una dependencia nueva, cuando se revisa el PR, entonces `Memoria.md` registra su evaluación.
- **CA-04:** Dado un criterio de aceptación de una spec Aprobada sin ninguna prueba que lo nombre, cuando corre el script de trazabilidad, entonces lo reporta.

## 5. Contrato
No aplica.

## 6. Amenazas y controles
| Amenaza | Control |
|---|---|
| Pruebas debilitadas o desactivadas para que pase el CI | Los umbrales no se bajan; la constitución lo prohíbe y la revisión lo comprueba |
| Dependencia con vulnerabilidad o licencia incompatible | Evaluación previa registrada en `Memoria.md` y auditoría automática en el CI |

## 7. Plan de pruebas
| Tipo | ¿Aplica? | Motivo |
|---|---|---|
| Unitarias | Sí | Analizadores y reglas |
| Integración | Sí | El CI sobre un PR de prueba |
| Arquitectura | Sí | Complejidad y fronteras |
| Seguridad negativa | No | Se cubre en la spec 009 |
| Contrato | No | No aplica |

## 8. Decisiones
- **Warnings como errores:** evita acumular deuda sin verla.
- **Real primero:** las pruebas de integración con servicios reales detectan problemas que los dobles ocultan.

## 9. Riesgos y dudas abiertas
- Ninguna duda abierta por ahora; se agregan aquí las que surjan al revisar la spec.

## Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-02 y CA-04)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-02 la hace cumplir el umbral del CI y CA-04 el script de trazabilidad; ninguno de los dos es código C#. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-02 | Verificación (comando): `python scripts/check_coverage.py --cobertura <informe> --min 60 --min-branch 50` (el comando del trabajo «API — cobertura combinada», con `MIN_LINES: 60` y `MIN_BRANCHES: 50` en `ci-pr.yml`). Con un informe de 55 % de líneas y 45 % de ramas imprime «ERROR: la cobertura está por debajo del mínimo» y termina con salida 1; con 65 % y 55 % termina con salida 0. |
| CA-04 | Verificación (comando): `python scripts/test_sdd_lint.py` → `Ran 22 tests ... OK` (salida 0). Incluye `test_missing_case_fails`: un criterio sin prueba que lo nombre hace que `sdd_lint.py --trace` informe DRIFT y termine con salida 1. |

## Nota de enmienda (2026-12-02, trazabilidad de CA-03)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-12-02 (trazabilidad de CA-03)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. Solo documentación: no cambia código, contratos ni valores.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno. La marca «(comando)» significa que se comprueba fuera de la traza, con la evidencia anotada en un PR: **mientras esa evidencia no exista, el criterio sigue sin cumplirse**.

| Caso | Verificación |
|---|---|
| CA-03 | Verificación manual (comando): en la revisión de un PR que agrega una dependencia, comprobar que la memoria del proyecto registra su evaluación; se anota el enlace al PR. Es un paso de revisión, no una prueba de código. |

## Aprobación
- [x] Revisor 1 — nombre: José Julián Hernández Hernández fecha: 2026-11-04
- [x] Sin conflicto con la constitución
- [x] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- [x] Enmienda 2026-12-02 (trazabilidad de CA-03) — nombre: José Julián Hernández Hernández fecha: 2026-12-02
- **Estados:** Borrador → Aprobada (una persona; habilita el código) → Implementada (tras el merge)
