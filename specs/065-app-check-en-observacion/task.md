# Tareas 065 — App Check en observación

> **Estado:** T-01 a T-05 hechas en la rama de KNOCK-266; la observación sigue apagada (sin despliegue ni medición).

| Tarea | Qué se hace | Cubre | Depende de | Estado |
|---|---|---|---|---|
| T-01 | Opciones `AppCheck` y validación de arranque | R-01 · CA-01, CA-08 | Aprobación | hecha |
| T-02 | Verificador y llaves en segundo plano | R-04 a R-07 · CA-03 a CA-05 | T-01 | hecha |
| T-03 | Middleware, métrica, registro y retiro del encabezado | R-02, R-03, R-08 a R-10 · CA-02, CA-06, CA-07, CA-09, CA-11 | T-02 | hecha |
| T-04 | Terraform: `enable_app_check_observe` y variables (con autorización, `deploy/**`) | R-12 · CA-10 | T-03 | hecha |
| T-05 | Documentación, gates y memoria | §12 | T-04 | hecha |
