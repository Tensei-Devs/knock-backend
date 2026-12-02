# Restauración de respaldos: procedimiento y registro de evidencia (KNOCK-288)

**Alcance.** Comprobar que un respaldo se puede restaurar y que lo restaurado coincide con lo respaldado (colecciones, documentos e índices). Es el control 41 de la matriz de seguridad. Nada de este procedimiento se conecta a Azure ni a producción.

## Qué existe hoy (comprobado el 2-dic-2026, solo lectura)

| Pieza | Estado |
|---|---|
| `deploy/backup/mongo-backup.sh` (`dump` y `restore` con `mongodump` y `mongorestore`) | Existe. La prueba `Spec003BackupRestoreTests` (CA_003_04) respalda y restaura una base sembrada en documentdb-local dentro del CI y compara documentos e índices. Es una prueba sobre datos sintéticos, no sobre el respaldo del entorno. |
| Contenedor `respaldos` en el almacenamiento (Terraform, spec 003 R-08) | Declarado en `deploy/modules/shared/main.tf`. **No pudimos listar su contenido**: la cuenta de la persona que consultó no tiene un rol de datos de Blob (no se usaron llaves de la cuenta). Hay que verificar con quien tenga el rol. |
| Copia periódica programada de `mongodump` a Blob | **No hay evidencia** de que exista (la tarea T-07 de la spec 003 la anota como parcial; no hay trabajo programado en el repositorio ni en los workflows). |
| Respaldo administrado del clúster `knock-docdb` | La propiedad `backup.earliestRestoreTime` del clúster indica `2026-11-22T00:58:13Z`, es decir, Azure conserva puntos de restauración desde esa fecha. Restaurar un punto crea un clúster nuevo y puede costar: no se probó. |

## Simulacro aislado (`deploy/backup/restore-drill.sh`)

Restaura un archivo de respaldo en un contenedor MongoDB temporal: sin red (`--network none`), sistema de archivos de solo lectura, sin capacidades, sin puertos publicados, archivo montado de solo lectura y contenedor eliminado al terminar. No usa cadenas de conexión.

```bash
# 1) Obtener el archivo (lo hace una persona con acceso; la URI va en el entorno, nunca como argumento)
KNOCK_BACKUP_MONGO_URI=... KNOCK_BACKUP_SOURCE_DB=<base> bash deploy/backup/mongo-backup.sh dump respaldo.archive.gz
# 2) Manifiesto esperado de la base de origen (conteos e índices por colección, solo lectura)
#    {"coleccion": {"documentos": N, "indices": M}, ...}
# 3) Simulacro aislado
bash deploy/backup/restore-drill.sh respaldo.archive.gz <base> manifiesto.json
```

El script sale con 0 solo si todas las colecciones del manifiesto existen con el mismo número de documentos e índices. Sin manifiesto solo comprueba que la restauración termina y que hay datos, y lo dice en la salida.

## Registro de evidencia

| Fecha | Archivo (origen) | Quién | Resultado | Notas |
|---|---|---|---|---|
| 2-dic-2026 | Archivo sintético de 2 colecciones (3 y 1 documentos, un índice único), creado en un contenedor local | Verificación del script | Coincide con el manifiesto; con un manifiesto alterado el script falla con salida 1 | Valida el script, **no** el respaldo del entorno |
| _pendiente_ | Respaldo real del entorno `dev` | _persona con acceso_ | _sin ejecutar_ | Para cerrar el control 41 hace falta esta fila con un respaldo real |

El control 41 se considera cumplido solo cuando haya una fila real con fecha, origen, manifiesto y resultado. Mientras no exista, sigue «No cumple» (o «Parcial» si se acepta la prueba de CI como evidencia del procedimiento).
