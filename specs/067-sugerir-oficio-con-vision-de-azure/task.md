# Tareas 067 — Sugerir el oficio con el análisis de imágenes de Azure

> **Estado:** activadas el 2026-11-29. Nada se crea en Azure sin autorización expresa.

| Tarea | Qué se hace | Cubre | Depende de | Estado |
|---|---|---|---|---|
| T-01 | Fotos de ajuste y de evaluación, con autoría y licencia | R-13 · CA-14 | Aprobación | pendiente (hay validador; faltan las fotos) |
| T-02 | Tabla etiqueta → oficio y su validación | R-06 · CA-07, CA-13 | T-01 | parcial: tabla `1-provisional` y validación; ajuste pendiente de T-01 |
| T-03 | `IClasificadorDeFoto`, cliente de Azure y lectura en `IMediaApi` | R-04, R-05, R-15 · CA-02 | Aprobación | hecha |
| T-04 | Ruta, consentimiento, topes en Redis y respaldo por sinónimos | R-01 a R-03, R-07 a R-09, R-11, R-12 · CA-01, CA-03 a CA-06, CA-08 a CA-10 | T-02, T-03 | hecha |
| T-05 | Terraform `enable_azure_vision` (`F0`) y rol (con autorización, `deploy/**`) | R-10 · CA-12 | T-04 | hecha en código, sin `apply` |
| T-06 | Corrida real con autorización, reporte contra líneas base y contrato | R-13, R-14 · CA-11, CA-15 | T-04, T-05 | parcial: contrato y cálculo del reporte; sin corrida real |
| T-07 | Documentación, aviso de privacidad, gates y memoria | §8, §12 | T-06 | parcial: falta el aviso de privacidad (repositorio frontend) |
