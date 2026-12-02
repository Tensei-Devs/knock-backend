# KNOCK-75: la herramienta de alta del panel arranca en Development

## Qué cambió

- `PanelCliHost` registra `JwtSettings` (misma fábrica que el servidor) y `IOutboxStore`, que Sesiones necesita desde la bandeja de salida (spec 054) y el JWT. El registro quedó en `ConfigureServices`.
- `builder.Build()` y la creación del host ahora están dentro del `try`: cualquier fallo de dependencias imprime el mensaje seguro y sale con código 1.
- Pruebas unitarias nuevas en `Spec033HerramientaArranqueTests`: el contenedor valida en Development y un fallo de dependencias no muestra detalle.

## Por qué

En Development el contenedor valida los descriptores al construirse y fallaba por `IOutboxStore` y `JwtSettings` sin registrar. La excepción salía cruda porque `Build()` estaba fuera del `try`, y podía traer cadenas de conexión.

## A evitar

- Al agregar dependencias a `AddSesionesModule` o `AddPanelModule`, registrarlas también en `PanelCliHost.ConfigureServices`; la prueba de arranque lo detecta.
- No llamar a `AddProcesosDeFondo` desde la herramienta: registra servicios hospedados que no debe ejecutar.
