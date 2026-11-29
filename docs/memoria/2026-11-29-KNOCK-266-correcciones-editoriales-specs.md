# Correcciones editoriales de las specs del backend (KNOCK-266)

## Qué cambió
- `specs/README.md`: una sola fila por spec, estados tomados de cada `spec.md` (060, 061 y 062 ya figuran Aprobada, 059 deja de estar duplicada, BUG-005 figura Aprobada) y las filas de 065, 066 y 067 reconstruidas.
- Los `task.md` de 004, 013, 020, 022, 024, 025, 026, 028, 031, 032, 033, 034, 040, 048, 051 y 061 resumen en su encabezado lo que dice su propia tabla (hechas, parciales y pendientes), en lugar de «pendientes, no se ejecutan». Se corrigieron referencias a archivos que no existen (`PARA_JOSE.md` y `DECISIONES_PENDIENTES.md`; la de `docs/observabilidad.md` en la 054 queda para después de fusionar el PR #446, que toca la misma tabla), el estado de T-01 de la 058 y un carácter de control sobrante.
- `specs/README.md` explica cómo leer el estado de las enmiendas: manda la casilla de la línea «Enmienda», no el texto «sin firma» de la nota; incluye el caso de la 066. Ningún `spec.md` cambia.

## Por qué
La auditoría de specs del 2026-11-29 encontró textos que contradecían el estado real. Es redacción: no cambia ninguna regla, ningún criterio ni ningún valor.

## A evitar
- No editar el `spec.md` de una spec firmada para aclarar redacción: `sdd_sign_amendments.py verify` compara la huella del archivo completo y lo marca como deriva. La aclaración va en `specs/README.md`.
- No corregir en este PR nada que cambie una regla; eso va como enmienda con su línea de firma (PR aparte, sin fusionar hasta la firma).
