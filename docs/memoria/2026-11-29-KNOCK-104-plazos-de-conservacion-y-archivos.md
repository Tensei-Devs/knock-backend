# KNOCK-104 · Plazos de conservación y borrado de archivos al eliminar la cuenta (specs 020, 024, 025, 030, 032, 043, 051 y 058)

## Qué cambió

- Mercado borra los archivos privados y las imágenes públicas de una cuenta eliminada (antes solo vaciaba la lista de fotos de la solicitud y dejaba blobs y registros). Cada módulo implementa `IAccountEraser`; `AccountDataService` los llama.
- Nueva colección `cuentas_eliminadas` y tarea recurrente `BarrerCuentasEliminadas` (cada 60 minutos): reintenta los borrados pendientes y, a los 365 días, disocia el historial con un seudónimo al azar.
- `uso_ia` vence a los 180 días (TTL); los reportes decididos, a los 730; la verificación, su consentimiento y la huella de la CURP de una cuenta eliminada, a los 365 (`conservarHasta`).
- Scripts idempotentes en `db/` y un relleno con simulación previa en `db/relleno/`; ninguno se ejecutó contra una base real.
- Ocho enmiendas SIN FIRMA (una por spec); los plazos valen desde que José las firma.

## Por qué

- La página de eliminación de cuenta prometía borrados que el código no hacía y varios datos personales no tenían plazo.

## A evitar

- Guardar un dato personal nuevo en Mercado sin darle un `IAccountEraser` y un plazo.
- Borrar primero el registro y después el blob: si el almacenamiento falla, el blob queda sin dueño.

## Verificación

- Build sin advertencias, formato, unitarias, arquitectura y contrato en verde; `sdd_lint.py`, `codemap.py --check` y `memoria.py --check` en verde. Las pruebas de integración y de base de datos corren en el CI.
