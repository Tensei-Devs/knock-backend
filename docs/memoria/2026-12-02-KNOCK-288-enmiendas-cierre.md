# KNOCK-288 · Enmiendas de trazabilidad pendientes de firma

## Qué cambió

- Notas de enmienda sin firma del 2026-12-02 en las specs 004, 005, 008, 014, 052 y BUG-001: cómo se verifican los casos sin prueba nominal; CA-23 de la 052 deja de definir un caso.

## Por qué

- `sdd_lint --trace` los informaba como faltantes aunque son manuales, de entorno, retirados o cubiertos por un script que la traza no lee.

## A evitar

- Dar por cumplido un criterio marcado «(comando)» sin la evidencia: 004 CA-02 hoy no se cumple.
- Marcar 020 CA-E01 a CA-E05: el script no existe y el conteo previo todavía no está registrado.
