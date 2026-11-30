# Conciliar la trazabilidad de casos del backend (KNOCK-266)

## Qué cambió
`sdd_lint.py --trace` reportaba casos sin prueba en las specs 001, 004, 005, 008, 009, 010, 012, 013, 014, 019, 020, 032, 038, 043 y 052 (la 066 ya estaba completa). Se cerraron así:
- **Con el identificador en una prueba que ya existía:** 009 CA-05 (`PhoneProtectorTests` y `AccountStoreTests`) y 043 CA-E01 (dos pruebas de la spec 066).
- **Con una prueba nueva, escrita antes de la corrección:** 004 CA-03 y CA-06 (`Spec004RepositorioTests`; el README no explicaba cómo compilar y probar, ahora sí), 005 CA-03 (`Spec005DestruirTests`), 010 CA-05 (`Spec010PaginacionTests`), 013 CA-03 y 032 CA-07 y CA-08 (`Spec032AlmacenamientoTests`, lectura estática del módulo compartido de Terraform), 019 CA-04 (`Spec019McpTests`) y 032 CA-22 (`Spec032RegistrosTests`, captura la salida de Serilog).
- **Propuestos como «(comando)»:** 001 CA-01, 004 CA-01 y CA-04, 005 CA-04, 008 CA-02 y CA-04, 012 CA-01 a CA-05, 014 CA-02 y CA-04, 019 CA-01 y 038 CA-09 y CA-10, en `docs/firmas/propuesta-trazabilidad-2026-11-30.md` con la salida de cada comando. No se editó ninguna `spec.md`: la propuesta vale solo cuando cada nota se pega a su spec y se firma.
- **Siguen abiertos:** 004 CA-02, 005 CA-01 y CA-02, 008 CA-01 y CA-03, 014 CA-03, 019 CA-02, CA-03 y CA-05, 020 CA-E01 a CA-E05 y 052 CA-23.

## Por qué
Ningún caso se cierra sin una verificación real. Las pruebas estáticas de Terraform y de documentación siguen el precedente de `Spec001AislamientoTests` y `Spec011AlertRuleTests`. Lo que depende de Azure, de OAuth o de un proceso de revisión no se puede probar en una máquina sin ellos y se deja abierto con su motivo.

## A evitar
Capturar registros del host con un `ILoggerProvider` agregado a la fábrica de pruebas: el host usa Serilog (`AddKnockLogging`), que reemplaza la fábrica y deja el proveedor vacío, así que una prueba de «no hay datos en los registros» pasa sin comprobar nada (la `Registros_Sin_Datos_Personales_CA_052_37` de la spec 052 tiene ese problema). Hay que capturar la salida estándar y comprobar antes que la captura no está vacía. Tampoco renombrar pruebas que una spec firmada cita por su nombre (020 CA-14, HU-001 TC-14): el nombre de la spec dejaría de existir.
