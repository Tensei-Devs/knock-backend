# Propuesta de enmiendas de trazabilidad (2026-11-30, KNOCK-266)

**Sin firma.** Este archivo no es una spec ni entra al libro `docs/firmas/enmiendas.jsonl`: reúne en un solo lugar las notas de enmienda que, una vez revisadas, se pegan al final de cada `spec.md` (antes de «Aprobación») junto con su línea de firma sin marcar. Mientras la nota no esté en la spec y firmada, `python scripts/sdd_lint.py --trace` seguirá informando esos casos.

Cada nota solo declara cómo se verifica un caso que ya existe; no cambia ningún criterio, contrato ni valor. Los casos que no se pueden declarar así (porque la verificación no existe o está incompleta) no aparecen aquí: están en el informe del PR.

---

## Spec `001-arquitectura-de-microservicios-y-puerta-de-entrada`

Texto de la nota, para pegar en `spec.md`:

### Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-01 (compilar y probar))
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-01 se verifica con `dotnet build` y `dotnet test`, no con una prueba que cite el caso. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-01 | Verificación (comando): `dotnet build Knock.slnx -c Release` y `dotnet test Knock.slnx -c Release`. Evidencia: en la ejecución de CI de `sprint-05` https://github.com/Tensei-Devs/knock-backend/actions/runs/46348878698 (merge del PR #468, commit 2b174437) los trabajos «API — build, formato y pruebas», «API — base de datos», «API — integración» y `gate` terminan en `success` (compilan los cuatro proyectos y pasan las pruebas). |

Línea de firma, para la sección Aprobación (sin marcar):

```
- [ ] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: ________ fecha: ________
```

---

## Spec `004-estructura-del-repositorio-y-flujo-de-trabajo`

Texto de la nota, para pegar en `spec.md`:

### Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-01 y CA-04)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-01 y CA-04 las cubre el script `scripts/ci/branch_rules.py` (el que usan el hook `commit-msg` y el trabajo de metadatos del PR) y sus pruebas, que no son de C#. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-01 | Verificación (comando): `python scripts/ci/test_branch_rules.py` → `Ran 14 tests ... OK` (salida 0). Incluye `test_a_commit_with_another_format_is_rejected_CA_01`: un commit con otro formato se rechaza. |
| CA-04 | Verificación (comando): el mismo comando. Incluye `test_a_pr_without_the_ai_section_fails_CA_04`, `test_a_pr_with_an_empty_ai_section_fails_CA_04` y `test_a_complete_pr_passes_CA_04`: un PR sin la sección «Uso de IA» (o con ella vacía) falla la comprobación. |

Línea de firma, para la sección Aprobación (sin marcar):

```
- [ ] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: ________ fecha: ________
```

---

## Spec `005-infraestructura-en-azure-con-terraform`

Texto de la nota, para pegar en `spec.md`:

### Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-04)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-04 (no hay contraseñas ni llaves en el repositorio) se verifica con la búsqueda de secretos. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-04 | Verificación (comando): `gitleaks detect --source . --config .gitleaks.toml`. Evidencia: Trabajo «Secretos (Gitleaks)» de la ejecución de CI de `sprint-05` https://github.com/Tensei-Devs/knock-backend/actions/runs/46348878698 (merge del PR #468, commit 2b174437): `success`. El trabajo corre `gitleaks detect --source . --config .gitleaks.toml --redact --exit-code 1` (`.github/workflows/ci-pr.yml`) y falla con cualquier hallazgo. |

Línea de firma, para la sección Aprobación (sin marcar):

```
- [ ] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: ________ fecha: ________
```

---

## Spec `008-calidad-pruebas-y-estandares`

Texto de la nota, para pegar en `spec.md`:

### Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-02 y CA-04)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-02 la hace cumplir el umbral del CI y CA-04 el script de trazabilidad; ninguno de los dos es código C#. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-02 | Verificación (comando): `python scripts/check_coverage.py --cobertura <informe> --min 60 --min-branch 50` (el comando del trabajo «API — cobertura combinada», con `MIN_LINES: 60` y `MIN_BRANCHES: 50` en `ci-pr.yml`). Con un informe de 55 % de líneas y 45 % de ramas imprime «ERROR: la cobertura está por debajo del mínimo» y termina con salida 1; con 65 % y 55 % termina con salida 0. |
| CA-04 | Verificación (comando): `python scripts/test_sdd_lint.py` → `Ran 22 tests ... OK` (salida 0). Incluye `test_missing_case_fails`: un criterio sin prueba que lo nombre hace que `sdd_lint.py --trace` informe DRIFT y termine con salida 1. |

Línea de firma, para la sección Aprobación (sin marcar):

```
- [ ] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: ________ fecha: ________
```

---

## Spec `012-versionamiento-por-puntos`

Texto de la nota, para pegar en `spec.md`:

### Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-01 a CA-05)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. Los cinco casos los cubre `scripts/ci/version.py` con `scripts/ci/test_version.py`, que el trabajo de gobierno del CI ya corre; sus pruebas llevan el identificador del caso (`..._CA_012_NN`) pero no son de C#. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-01 | Verificación (comando): `python scripts/ci/test_version.py` → `Ran 18 tests ... OK` (salida 0). `test_one_point_fix_plus_three_point_endpoint_gives_1_0_4_CA_012_01`: 1.0.0 más 1 y 3 puntos da 1.0.4. |
| CA-02 | Verificación (comando): el mismo comando. `test_eight_more_points_carry_z_into_y_CA_012_02`: 1.0.4 más 8 puntos da 1.1.2. |
| CA-03 | Verificación (comando): el mismo comando. `test_breaking_change_raises_x_and_zeroes_y_and_z_CA_012_03`: un cambio que rompe compatibilidad sube X y deja Y y Z en cero. |
| CA-04 | Verificación (comando): el mismo comando. `test_pr_without_points_label_fails_CA_012_04`: un PR sin etiqueta de puntos falla la comprobación. |
| CA-05 | Verificación (comando): el mismo comando. `test_zero_points_do_not_change_the_version_CA_012_05`: un despliegue con cero puntos no cambia la versión. |

Línea de firma, para la sección Aprobación (sin marcar):

```
- [ ] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: ________ fecha: ________
```

---

## Spec `014-entrega-del-proyecto-y-reproducibilidad`

Texto de la nota, para pegar en `spec.md`:

### Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-02 y CA-04)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-02 se verifica con la búsqueda de secretos y CA-04 con las pruebas de Terraform del perfil de evaluación. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-02 | Verificación (comando): `gitleaks detect --source . --config .gitleaks.toml`. Evidencia: Trabajo «Secretos (Gitleaks)» de la ejecución de CI de `sprint-05` https://github.com/Tensei-Devs/knock-backend/actions/runs/46348878698 (merge del PR #468, commit 2b174437): `success`. El trabajo corre `gitleaks detect --source . --config .gitleaks.toml --redact --exit-code 1` (`.github/workflows/ci-pr.yml`) y falla con cualquier hallazgo. |
| CA-04 | Verificación (comando): `terraform -chdir=deploy/apps init -backend=false` y `terraform -chdir=deploy/apps test -var-file=envs/evaluacion.tfvars -var resource_group_name=rg-prueba -var subscription_id=00000000-0000-0000-0000-000000000000 -var image_tag=prueba` (Terraform 1.17.0) → `Success! 10 passed, 0 failed.` (salida 0). `evaluacion_dos_replicas_fijas_CA_034_01` comprueba mínimo y máximo de 2 réplicas en gateway, identity, messaging y market con el perfil de evaluación. |

Línea de firma, para la sección Aprobación (sin marcar):

```
- [ ] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: ________ fecha: ________
```

---

## Spec `019-mcp-del-proyecto`

Texto de la nota, para pegar en `spec.md`:

### Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-01)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-01 (la configuración de MCP no tiene secretos) se verifica con la búsqueda de secretos, como ya dice `docs/mcp.md`. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-01 | Verificación (comando): `gitleaks detect --source . --config .gitleaks.toml`. Evidencia: Trabajo «Secretos (Gitleaks)» de la ejecución de CI de `sprint-05` https://github.com/Tensei-Devs/knock-backend/actions/runs/46348878698 (merge del PR #468, commit 2b174437): `success`. El trabajo corre `gitleaks detect --source . --config .gitleaks.toml --redact --exit-code 1` (`.github/workflows/ci-pr.yml`) y falla con cualquier hallazgo. |

Línea de firma, para la sección Aprobación (sin marcar):

```
- [ ] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: ________ fecha: ________
```

---

## Spec `038-semillas-de-demo-de-clientes`

Texto de la nota, para pegar en `spec.md`:

### Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-09 y CA-10)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-09 y CA-10 ya dicen «Verificación: (comando)» en su texto, pero como viñetas; esta tabla las pone en la forma que lee el script de trazabilidad. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-09 | Verificación (comando): dos arranques de Identidad contra `documentdb-local` con `identity` vacía. Evidencia: sección «Evidencia» del PR #112 (fusionado el 2026-11-14): `Arranque 1: countDocuments({ demo: true }) = 10` y `Arranque 2: countDocuments({ demo: true }) = 10`, sin credenciales ni cadenas. |
| CA-10 | Verificación (comando): `dotnet build Knock.slnx -c Release --no-restore` → `0 Warning(s)`, `0 Error(s)`, y `dotnet format Knock.slnx --verify-no-changes` → salida 0 sin cambios. Evidencia: sección «Evidencia» del PR #112 y, en la ejecución de CI de `sprint-05` https://github.com/Tensei-Devs/knock-backend/actions/runs/46348878698 (merge del PR #468, commit 2b174437), el trabajo «API — build, formato y pruebas» en `success`. |

Línea de firma, para la sección Aprobación (sin marcar):

```
- [ ] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: ________ fecha: ________
```
