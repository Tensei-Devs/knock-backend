# Inventario de endpoints y sus pruebas

Generado el 2026-12-04 sobre `db5d17d4`. **No lo edites:** `python docs/evaluacion/generar_evidencia.py`.

Fuente: `docs/openapi.*.v1.json` (sin `/health`; el hub `/hubs/chat` y las rutas del gateway no están en los contratos).

Es una **heurística de citas**: «integración», «seguridad» y «contrato» son archivos de prueba que contienen la ruta (sin distinguir el método HTTP); «unitarias», archivos que nombran el controlador o un servicio de su constructor. «—» significa que no se encontró cita, no que la función no funcione. Un número `(+N)` indica más archivos: están en `cifras.json`.

## Resumen

| Grupo | Operaciones | Sin spec | Sin unitarias | Sin integración | Sin seguridad |
|---|---|---|---|---|---|
| app o pública | 132 | 0 | 66 | 19 | 60 |
| panel | 22 | 0 | 2 | 0 | 15 |
| interna | 26 | 5 | 21 | 10 | 17 |

## Detalle

| Servicio | Operación | Tipo | Spec | Unitarias | Integración | Seguridad | Contrato |
|---|---|---|---|---|---|---|---|
| identity | `GET /api/v1/admin/apelaciones` | panel | 060 | — | Spec060ColaApelacionesTests | — | — |
| identity | `POST /api/v1/admin/apelaciones/{id}/resolucion` | panel | 053, 060 | — | Spec060ResolucionTests | — | — |
| identity | `GET /api/v1/admin/reportes` | panel | 053 | Spec053Tests | Spec033GatewayTests (+3) | Spec053SeguridadTests | — |
| identity | `GET /api/v1/admin/reportes/{id}` | panel | 053, 059 | Spec053Tests | PanelReportKit (+1) | — | — |
| identity | `POST /api/v1/admin/reportes/{id}/decision` | panel | 053, 059 | Spec053Tests | PanelReportKit | — | — |
| identity | `GET /api/v1/admin/verificaciones` | panel | 053, 057 | Spec053Tests | Spec033GatewayTests (+5) | Spec053SeguridadTests | — |
| identity | `GET /api/v1/admin/verificaciones/{id}` | panel | 053 | Spec053Tests | Spec039RecuperacionGarantiasTests (+3) | AccesoPanelYExportacionSecurityTests | — |
| identity | `POST /api/v1/admin/verificaciones/{id}/decision` | panel | 053 | Spec053Tests | Spec039RecuperacionGarantiasTests (+1) | — | — |
| identity | `GET /api/v1/admin/verificaciones/{id}/fotos/{tipo}` | panel | 053 | Spec053Tests | Spec053VerificacionesPanelTests | AccesoPanelYExportacionSecurityTests | — |
| identity | `POST /api/v1/auth/firebase` | app o pública | 015, 039, 059, 060 | AuthenticationSecurityTests (+3) | AuthHttp (+3) | FirebaseExchangeSecurityTests (+3) | — |
| identity | `POST /api/v1/auth/logout` | app o pública | 016 | AuthenticationSecurityTests (+1) | GatewaySecurityTests (+2) | BearerValidationTests (+2) | — |
| identity | `POST /api/v1/auth/refresh` | app o pública | 016, 026, 059 | AuthenticationSecurityTests (+1) | GatewaySecurityTests (+4) | SessionSecurityTests (+1) | — |
| identity | `POST /api/v1/interno/cambios-de-oficio` | interna | 045 | — | Spec033TrazabilidadAuditoriaTests (+1) | — | — |
| identity | `POST /api/v1/interno/opiniones-moderadas` | interna | — | — | Spec033TrazabilidadAuditoriaTests (+1) | — | — |
| identity | `POST /api/v1/interno/permisos-del-panel` | interna | 061 | Spec033PermisosTests (+1) | — | — | — |
| identity | `POST /api/v1/interno/reportes-no-terminados` | interna | — | — | Spec053DespachadorBandejaTests (+1) | — | — |
| identity | `POST /api/v1/interno/reportes-visita-bloqueada` | interna | 022 | — | Spec053ReporteNoTerminadoTests | — | — |
| identity | `POST /api/v1/interno/tecnicos-eliminados` | interna | — | — | — | — | — |
| identity | `POST /api/v1/interno/tecnicos-registrados` | interna | 046 | — | Spec046MarcaDeTecnicoTests | — | — |
| identity | `GET /api/v1/me` | app o pública | 002, 015, 017, 023, 025, 026, 031, 032, 039, 040, 041, 042, 043, 044, 045, 046, 047, 048, 049, 050, 051, 052, 053, BUG | MarketColoniaCatalogTests (+1) | GatewayRoutingTests (+4) | BearerValidationTests (+5) | — |
| identity | `PUT /api/v1/me` | app o pública | 002, 015, 017, 023, 025, 026, 031, 032, 039, 040, 041, 042, 043, 044, 045, 046, 047, 048, 049, 050, 051, 052, 053, BUG | MarketColoniaCatalogTests (+1) | GatewayRoutingTests (+4) | BearerValidationTests (+5) | — |
| identity | `GET /api/v1/me/bloqueos` | app o pública | 043, 066 | — | GatewayRoutingTests (+2) | — | — |
| identity | `GET /api/v1/me/bloqueos/conversaciones` | app o pública | 043, 066 | — | Spec066BloqueosConversacionTests | — | — |
| identity | `POST /api/v1/me/bloqueos/conversaciones/{conversacionId}` | app o pública | 043, 066 | — | Spec066BloqueosConversacionTests | — | — |
| identity | `DELETE /api/v1/me/bloqueos/{bloqueoId}` | app o pública | 043, 066 | — | Spec066BloqueosConversacionTests | — | — |
| identity | `POST /api/v1/me/cambio-numero` | app o pública | 039 | Spec039FirebaseUidTests (+3) | — | Spec039DeletionApiTests (+1) | — |
| identity | `POST /api/v1/me/cambio-numero/confirmar` | app o pública | 039 | Spec039FirebaseUidTests (+3) | — | Spec039DeletionApiTests (+1) | — |
| identity | `GET /api/v1/me/casa-y-auto` | app o pública | 041 | — | Spec041HistorialTests | HomeAndCarHttp | — |
| identity | `POST /api/v1/me/casa-y-auto` | app o pública | 041 | — | Spec041HistorialTests | HomeAndCarHttp | — |
| identity | `PUT /api/v1/me/casa-y-auto/{id}` | app o pública | 041 | — | Spec041HistorialTests | — | — |
| identity | `DELETE /api/v1/me/casa-y-auto/{id}` | app o pública | 041 | — | Spec041HistorialTests | — | — |
| identity | `GET /api/v1/me/casa-y-auto/{id}/historial` | app o pública | 041 | — | Spec041HistorialTests | — | — |
| identity | `GET /api/v1/me/consentimientos` | app o pública | 039 | Spec039ConsentTests | — | Spec039ConsentApiTests (+1) | — |
| identity | `PUT /api/v1/me/consentimientos` | app o pública | 039 | Spec039ConsentTests | — | Spec039ConsentApiTests (+1) | — |
| identity | `GET /api/v1/me/direcciones` | app o pública | 040 | — | AddressesHost | Spec040DireccionesSecurityTests | — |
| identity | `POST /api/v1/me/direcciones` | app o pública | 040 | — | AddressesHost | Spec040DireccionesSecurityTests | — |
| identity | `PUT /api/v1/me/direcciones/{id}` | app o pública | 040 | — | — | Spec040DireccionesSecurityTests | — |
| identity | `DELETE /api/v1/me/direcciones/{id}` | app o pública | 040 | — | — | Spec040DireccionesSecurityTests | — |
| identity | `POST /api/v1/me/eliminacion` | app o pública | 039 | Spec039DeletionTests | — | Spec039DeletionApiTests | — |
| identity | `POST /api/v1/me/eliminacion/cancelar` | app o pública | 039 | Spec039DeletionTests | — | Spec039DeletionApiTests | — |
| identity | `POST /api/v1/me/eliminacion/inmediata` | app o pública | 039 | Spec039DeletionTests | — | Spec039DeletionApiTests | — |
| identity | `POST /api/v1/me/exportaciones` | app o pública | 039 | Spec039DataExportTests (+1) | — | AccesoPanelYExportacionSecurityTests (+2) | — |
| identity | `GET /api/v1/me/exportaciones/ultima` | app o pública | 039 | Spec039DataExportTests (+1) | — | — | — |
| identity | `GET /api/v1/me/pendientes` | app o pública | 039 | Spec039PendingTests | — | Spec039PendingApiTests | — |
| identity | `POST /api/v1/me/recuperaciones/{id}/rechazo` | app o pública | 039 | — | Spec039RecuperacionGarantiasTests | — | — |
| identity | `GET /api/v1/me/sesiones` | app o pública | 010, 018 | SessionManagementServiceTests | GatewayRoutingTests (+1) | Spec018SesionesSecurityTests | — |
| identity | `DELETE /api/v1/me/sesiones/{id}` | app o pública | 018 | SessionManagementServiceTests | SessionManagementApiTests (+1) | Spec018SesionesSecurityTests | — |
| identity | `POST /api/v1/me/verificacion` | app o pública | 015, 025, 057 | Spec025ServicioTests (+1) | Spec025VerificacionTests | Spec025VerificacionSecurityTests | — |
| identity | `GET /api/v1/me/verificacion` | app o pública | 015, 025, 057 | Spec025ServicioTests (+1) | Spec025VerificacionTests | Spec025VerificacionSecurityTests | — |
| identity | `POST /api/v1/me/verificacion/{id}/enviar` | app o pública | 025 | Spec025ServicioTests (+1) | — | AccesoVerificacionSecurityTests | — |
| identity | `POST /api/v1/me/verificacion/{id}/fotos/{tipo}/confirmar` | app o pública | 025 | Spec025ServicioTests (+1) | — | AccesoVerificacionSecurityTests | — |
| identity | `POST /api/v1/panel/activacion` | panel | 033 | PanelWorld | Spec033GatewayTests (+1) | — | — |
| identity | `POST /api/v1/panel/sesion/celular` | panel | 033 | PanelWorld (+1) | Spec033GatewayTests | — | — |
| identity | `POST /api/v1/panel/sesion/cerrar` | panel | 033 | InputGuardServiceContractTests (+1) | Spec033GatewayTests | SesionRequeridaIdentidadSecurityTests | — |
| identity | `POST /api/v1/panel/sesion/renovar` | panel | 033 | InputGuardServiceContractTests (+1) | Spec033GatewayTests | — | — |
| identity | `POST /api/v1/panel/sesion/totp` | panel | 033 | PanelWorld (+1) | Spec033GatewayTests | — | — |
| identity | `POST /api/v1/recuperacion-acceso` | app o pública | 039 | Spec039AccessRecoveryTests (+2) | GatewayRoutingTests | Spec039AccessRecoveryApiTests (+1) | — |
| identity | `POST /api/v1/reportes` | app o pública | 043 | — | GatewayRoutingTests (+2) | Spec043LimitesTests | — |
| identity | `GET /api/v1/reportes/me` | app o pública | 043 | — | GatewayRoutingTests (+1) | — | — |
| identity | `POST /api/v1/reportes/{id}/apelacion` | app o pública | 043 | — | GatewayRoutingTests (+1) | Spec043LimitesTests | — |
| identity | `POST /api/v1/suspension/apelacion` | app o pública | 060 | — | GatewayRoutingTests (+1) | SesionRequeridaIdentidadSecurityTests | — |
| identity | `GET /api/v1/suspension/apelacion` | app o pública | 060 | — | GatewayRoutingTests (+1) | SesionRequeridaIdentidadSecurityTests | — |
| identity | `POST /api/v1/usuarios/{id}/bloqueo` | app o pública | 043, 066 | — | GatewayRoutingTests (+2) | AccesoBloqueosSecurityTests (+1) | — |
| identity | `DELETE /api/v1/usuarios/{id}/bloqueo` | app o pública | 043, 066 | — | GatewayRoutingTests (+2) | AccesoBloqueosSecurityTests (+1) | — |
| messaging | `GET /api/v1/avisos` | app o pública | 037, 044 | Spec044AvisosTests.Contador (+4) | — | AccesoEntrePersonasSecurityTests (+4) | — |
| messaging | `POST /api/v1/avisos/leidos` | app o pública | 044 | Spec044AvisosTests.Contador (+4) | — | — | — |
| messaging | `GET /api/v1/avisos/no-leidos/contador` | app o pública | 044 | Spec044AvisosTests.Contador (+4) | — | Spec044AvisoCreadoPorElDespachadorTests | — |
| messaging | `POST /api/v1/avisos/{id}/leido` | app o pública | 044 | Spec044AvisosTests.Contador (+4) | — | AccesoEntrePersonasSecurityTests (+2) | — |
| messaging | `POST /api/v1/conversaciones` | app o pública | 020, 030 | — | ConversacionesHost (+6) | AccesoEntrePersonasSecurityTests (+1) | — |
| messaging | `GET /api/v1/conversaciones` | app o pública | 020, 030 | — | ConversacionesHost (+6) | AccesoEntrePersonasSecurityTests (+1) | — |
| messaging | `GET /api/v1/conversaciones/no-leidas` | app o pública | 030 | — | GatewayRoutingTests (+2) | Spec030ConversacionesSeguridadTests | — |
| messaging | `GET /api/v1/conversaciones/{id}` | app o pública | 030 | — | ConversacionesScenario (+8) | Spec030ConversacionesSeguridadTests | — |
| messaging | `POST /api/v1/conversaciones/{id}/leido` | app o pública | 030 | — | GatewayRoutingTests (+3) | Spec030ConversacionesSeguridadTests | — |
| messaging | `GET /api/v1/conversaciones/{id}/mensajes` | app o pública | 030 | — | ConversacionesScenario (+4) | Spec030ConversacionesSeguridadTests (+1) | — |
| messaging | `POST /api/v1/conversaciones/{id}/mensajes` | app o pública | 030 | — | ConversacionesScenario (+4) | Spec030ConversacionesSeguridadTests (+1) | — |
| messaging | `POST /api/v1/dispositivos` | app o pública | 037 | — | GatewayRoutingTests | Spec037DeviceAvailabilityTests (+1) | — |
| messaging | `DELETE /api/v1/dispositivos/{id}` | app o pública | 037 | — | — | Spec037DeviceAvailabilityTests | — |
| messaging | `POST /api/v1/interno/avisos` | interna | 037, 039, 051, 054, 056, 061, 064 | — | Spec037AvisosDeMercadoFlujoTests (+1) | AvisoTecnicoRechazos (+5) | — |
| messaging | `POST /api/v1/interno/bloqueos` | interna | 066 | — | Spec053ReporteNoTerminadoMarketTests | — | — |
| messaging | `GET /api/v1/interno/conversaciones/{conversacionId}/contraparte` | interna | 066 | — | GatewayRoutingTests (+1) | Spec066ContraparteSecurityTests | — |
| messaging | `GET /api/v1/interno/conversaciones/{conversacionId}/texto` | interna | 052 | — | — | Spec052TextoConversacionSecurityTests | — |
| messaging | `GET /api/v1/interno/cuentas/{usuarioId}/eliminacion/verificacion` | interna | 037, 039 | Spec039CuentaEliminadaTests | — | Spec039CuentaEliminadaMensajeriaTests | — |
| messaging | `POST /api/v1/interno/cuentas/{usuarioId}/eliminada` | interna | 039, 054 | Spec039CuentaEliminadaTests | Spec020CuentaEliminadaTests (+2) | Spec039CuentaEliminadaMensajeriaTests | — |
| messaging | `GET /api/v1/interno/cuentas/{usuarioId}/exportacion` | interna | 039, 054 | — | — | Spec039ExportacionMensajeriaTests | — |
| messaging | `POST /api/v1/interno/eventos` | interna | 048, 054, 059, 061 | — | Spec048CotizacionElegidaTests (+1) | — | — |
| messaging | `POST /api/v1/interno/tecnicos/{usuarioId}/eliminado` | interna | — | Spec039CuentaEliminadaTests | — | — | — |
| messaging | `GET /api/v1/me/preferencias-avisos` | app o pública | 037, 044 | Spec044AvisosTests.Preferencias (+3) | GatewayRoutingTests | Spec044AvisosSeguridadTests | — |
| messaging | `PUT /api/v1/me/preferencias-avisos` | app o pública | 037, 044 | Spec044AvisosTests.Preferencias (+3) | GatewayRoutingTests | Spec044AvisosSeguridadTests | — |
| market | `GET /api/v1/admin/lista-espera` | panel | 045 | Spec045OficiosTests.Transversales | Spec045AdminHttpTests (+1) | — | — |
| market | `GET /api/v1/admin/oficios` | panel | 045 | Spec045OficiosTests.AdminAlta (+4) | Spec045OficiosHttpTests | — | — |
| market | `POST /api/v1/admin/oficios` | panel | 045 | Spec045OficiosTests.AdminAlta (+4) | Spec045OficiosHttpTests | — | — |
| market | `GET /api/v1/admin/oficios-pedidos` | panel | 045 | Spec045OficiosTests.Transversales | Spec045AdminHttpTests | — | — |
| market | `PUT /api/v1/admin/oficios/{clave}` | panel | 045 | Spec045OficiosTests.AdminAlta (+4) | Spec045OficiosHttpTests | — | — |
| market | `GET /api/v1/admin/opiniones/{id}` | panel | 061 | Spec061OcultarOpinionTests | Spec061DetalleOpinionTests (+2) | AccesoModeracionDeOpinionesSecurityTests (+2) | — |
| market | `POST /api/v1/admin/opiniones/{id}/mostrar` | panel | 061 | Spec061OcultarOpinionTests | Spec033GatewayTests | AccesoModeracionDeOpinionesSecurityTests | — |
| market | `POST /api/v1/admin/opiniones/{id}/ocultar` | panel | 061 | Spec061OcultarOpinionTests | Spec033GatewayTests (+3) | — | — |
| market | `GET /api/v1/agenda` | app o pública | 050 | — | GatewayRoutingTests (+2) | AccesoAgendaSecurityTests | — |
| market | `POST /api/v1/ajustes/{id}/decision` | app o pública | 049 | — | GatewayRoutingTests (+2) | — | — |
| market | `PUT /api/v1/asistente/bitacora/{solicitudId}` | app o pública | 052 | Spec052ConversacionRealTests (+2) | GatewayRoutingTests (+1) | AccesoBitacoraSecurityTests | — |
| market | `GET /api/v1/asistente/bitacora/{solicitudId}` | app o pública | 052 | Spec052ConversacionRealTests (+2) | GatewayRoutingTests (+1) | AccesoBitacoraSecurityTests | — |
| market | `POST /api/v1/asistente/borrador-cotizacion` | app o pública | 052 | Spec052ConversacionRealTests (+2) | GatewayRoutingTests (+1) | — | — |
| market | `POST /api/v1/asistente/conversaciones` | app o pública | 052 | Spec052ConversacionRealTests (+2) | GatewayRoutingTests (+1) | — | — |
| market | `GET /api/v1/asistente/rango-precio` | app o pública | 052 | Spec052ConversacionRealTests (+2) | GatewayRoutingTests (+1) | — | — |
| market | `POST /api/v1/asistente/resumen-chat` | app o pública | 052 | Spec052ConversacionRealTests (+2) | GatewayRoutingTests (+1) | — | — |
| market | `POST /api/v1/asistente/sugerencia-oficio` | app o pública | 067 | — | GatewayRoutingTests (+1) | Spec067SeguridadTests | — |
| market | `GET /api/v1/busqueda` | app o pública | 027, 043, 046 | Spec027BusquedaServiceTests (+1) | GatewayRoutingTests (+4) | Spec027BusquedaSecurityTests | — |
| market | `GET /api/v1/colonias/en-punto` | app o pública | 023, 035 | ColoniasControllerTests (+1) | GatewayRoutingTests (+6) | BearerValidationTests (+5) | — |
| market | `GET /api/v1/colonias/existe` | app o pública | 023, 030 | ColoniaExistsControllerTests | Spec023MarketPipelineTests | ColoniaExistsSecurityTests | — |
| market | `GET /api/v1/cotizaciones/referencia-mercado` | app o pública | 048 | — | Spec048ReferenciaMercadoTests | — | — |
| market | `POST /api/v1/cotizaciones/{id}/ajuste-precio` | app o pública | 049 | — | GatewayRoutingTests (+2) | — | — |
| market | `GET /api/v1/explorar` | app o pública | 046 | Spec046MapaYExplorarTests | Spec043BloqueoBusquedasTests (+2) | — | — |
| market | `POST /api/v1/imagenes/subidas` | app o pública | 010, 020, 032, 058, 062 | Spec032SubidaServiceTests | Spec032HttpTests (+2) | — | — |
| market | `POST /api/v1/imagenes/subidas/{id}/confirmar` | app o pública | 020, 032, 058 | Spec032SubidaServiceTests | Spec032HttpTests (+4) | SesionRequeridaMercadoSecurityTests | — |
| market | `POST /api/v1/interno/bloqueos` | interna | 066 | — | Spec053ReporteNoTerminadoMarketTests | — | — |
| market | `POST /api/v1/interno/cuentas/{usuarioId}/cancelaciones` | interna | 039 | — | — | — | — |
| market | `GET /api/v1/interno/cuentas/{usuarioId}/eliminacion/verificacion` | interna | 037, 039 | — | — | Spec039CuentaEliminadaMensajeriaTests | — |
| market | `POST /api/v1/interno/cuentas/{usuarioId}/eliminada` | interna | 039, 054 | — | Spec020CuentaEliminadaTests (+2) | Spec039CuentaEliminadaMensajeriaTests | — |
| market | `GET /api/v1/interno/cuentas/{usuarioId}/exportacion` | interna | 039, 054 | — | — | Spec039ExportacionMensajeriaTests | — |
| market | `GET /api/v1/interno/cuentas/{usuarioId}/pendientes` | interna | 039 | — | — | — | — |
| market | `POST /api/v1/interno/eventos` | interna | 048, 054, 059, 061 | — | Spec048CotizacionElegidaTests (+1) | — | — |
| market | `GET /api/v1/interno/historial` | interna | 041, 054, 056 | — | Spec041HistorialInternoTests (+2) | — | — |
| market | `POST /api/v1/interno/tecnicos-ocultados` | interna | 053 | Spec053TecnicoOcultadoTests | Spec053TecnicoOcultadoTests | — | — |
| market | `GET /api/v1/interno/visitas/{visitaId}/reporte-no-terminado` | interna | — | — | Spec053ReporteNoTerminadoMarketTests | — | — |
| market | `GET /api/v1/mapa/tecnicos` | app o pública | 043, 046 | Spec046MapaYExplorarTests | Spec043BloqueoSuperficiesTests (+1) | — | — |
| market | `GET /api/v1/me/tecnicos-confianza` | app o pública | 042 | — | GatewayRoutingTests (+1) | Spec042ConfianzaSecurityTests | — |
| market | `PUT /api/v1/me/tecnicos-confianza/{tecnicoId}` | app o pública | 042 | — | GatewayRoutingTests (+1) | Spec042ConfianzaSecurityTests | — |
| market | `DELETE /api/v1/me/tecnicos-confianza/{tecnicoId}` | app o pública | 042 | — | GatewayRoutingTests (+1) | Spec042ConfianzaSecurityTests | — |
| market | `GET /api/v1/oficios` | app o pública | 010, 027 | CatalogETagTests (+2) | CorrelationAcrossServicesTests (+5) | HstsTests (+3) | — |
| market | `POST /api/v1/oficios-pedidos` | app o pública | 045 | Spec045OficiosTests.Pedidos (+1) | Spec045OficiosHttpTests | — | — |
| market | `GET /api/v1/oficios/{clave}` | app o pública | 045 | CatalogETagTests (+2) | Spec045OficiosHttpTests (+1) | MarketEndpointsSecurityTests (+1) | — |
| market | `POST /api/v1/opiniones/{id}/respuesta` | app o pública | 051 | Spec051ReviewsTests (+1) | Spec051OpinionesHttpTests (+2) | — | — |
| market | `POST /api/v1/solicitudes` | app o pública | 020, 021, 029, 041, 058, 062 | — | GatewayRoutingTests (+8) | AccesoSolicitudesSecurityTests | — |
| market | `GET /api/v1/solicitudes` | app o pública | 020, 021, 029, 041, 058, 062 | — | GatewayRoutingTests (+8) | AccesoSolicitudesSecurityTests | — |
| market | `GET /api/v1/solicitudes/{id}` | app o pública | 020, 021, 028, 029, 030, 048 | — | ChatTestHost (+17) | AccesoSolicitudesSecurityTests | — |
| market | `POST /api/v1/solicitudes/{id}/ampliar` | app o pública | 048 | — | Spec048AmpliarTests | — | — |
| market | `POST /api/v1/solicitudes/{id}/cancelar` | app o pública | 029 | — | GatewayRoutingTests (+4) | — | — |
| market | `GET /api/v1/solicitudes/{id}/conversacion` | app o pública | 030 | — | ChatTestHost (+3) | — | — |
| market | `POST /api/v1/solicitudes/{id}/cotizaciones` | app o pública | 020, 021, 028 | QuoteServiceTests | GatewayRoutingTests (+9) | — | — |
| market | `GET /api/v1/solicitudes/{id}/cotizaciones` | app o pública | 020, 021, 028 | — | GatewayRoutingTests (+9) | — | — |
| market | `POST /api/v1/solicitudes/{id}/descartar` | app o pública | 028 | — | GatewaySecurityTests (+1) | — | — |
| market | `POST /api/v1/solicitudes/{id}/elegir` | app o pública | 021 | — | GatewayRoutingTests (+3) | — | — |
| market | `POST /api/v1/tecnicos` | app o pública | 043, 046 | Spec046BusquedaTests (+6) | Spec027BusquedaCierreTests (+7) | — | — |
| market | `GET /api/v1/tecnicos` | app o pública | 043, 046 | Spec046BusquedaTests (+6) | Spec027BusquedaCierreTests (+7) | — | — |
| market | `GET /api/v1/tecnicos/autocompletar` | app o pública | 043, 046 | Spec046BusquedaTests (+6) | GatewaySecurityTests (+3) | — | — |
| market | `GET /api/v1/tecnicos/me` | app o pública | 046 | Spec046FotosYReputacionTests (+1) | GatewayRoutingTests (+4) | Spec046PerfilPropioSeguridadTests | — |
| market | `PUT /api/v1/tecnicos/me` | app o pública | 046 | Spec046FotosYReputacionTests (+1) | GatewayRoutingTests (+4) | Spec046PerfilPropioSeguridadTests | — |
| market | `DELETE /api/v1/tecnicos/me` | app o pública | 046 | — | GatewayRoutingTests (+4) | Spec046PerfilPropioSeguridadTests | — |
| market | `GET /api/v1/tecnicos/me/cotizaciones` | app o pública | 048 | — | GatewayRoutingTests (+1) | — | — |
| market | `PUT /api/v1/tecnicos/me/disponibilidad` | app o pública | 046 | Spec046FotosYReputacionTests (+1) | Spec046PropioHttpTests | — | — |
| market | `GET /api/v1/tecnicos/me/horarios` | app o pública | 046 | Spec046FotosYReputacionTests (+1) | Spec046PropioHttpTests | — | — |
| market | `PUT /api/v1/tecnicos/me/horarios` | app o pública | 046 | Spec046FotosYReputacionTests (+1) | Spec046PropioHttpTests | — | — |
| market | `GET /api/v1/tecnicos/me/reputacion` | app o pública | 046 | Spec046FotosYReputacionTests (+1) | GatewayRoutingTests (+1) | — | — |
| market | `POST /api/v1/tecnicos/me/servicios` | app o pública | 002, 047 | Spec047CacheYReglasTests | GatewayRoutingTests (+4) | SesionRequeridaMercadoSecurityTests | — |
| market | `PUT /api/v1/tecnicos/me/servicios/{id}` | app o pública | 047 | Spec047CacheYReglasTests | GatewayRoutingTests (+2) | SesionRequeridaMercadoSecurityTests | — |
| market | `DELETE /api/v1/tecnicos/me/servicios/{id}` | app o pública | 047 | Spec047CacheYReglasTests | GatewayRoutingTests (+2) | SesionRequeridaMercadoSecurityTests | — |
| market | `GET /api/v1/tecnicos/me/solicitudes` | app o pública | 028 | — | Spec028BandejaTests | — | — |
| market | `GET /api/v1/tecnicos/me/trabajo` | app o pública | 028, 036, 046 | — | GatewaySecurityTests (+1) | — | — |
| market | `GET /api/v1/tecnicos/{id}` | app o pública | 043, 046, 047, 051, 061 | Spec046BusquedaTests (+6) | GatewayRoutingTests (+17) | Spec046PerfilPropioSeguridadTests | — |
| market | `GET /api/v1/tecnicos/{id}/fotos-trabajos` | app o pública | 046 | Spec046BusquedaTests (+6) | GatewayRoutingTests (+2) | — | — |
| market | `GET /api/v1/tecnicos/{id}/llega-a-mi-colonia` | app o pública | 046 | Spec046BusquedaTests (+6) | Hu005ExploracionPublicaTests (+1) | — | — |
| market | `GET /api/v1/tecnicos/{id}/opiniones` | app o pública | 051, 061 | Spec051ReviewsTests (+1) | Spec051OpinionesHttpTests (+2) | — | — |
| market | `GET /api/v1/tecnicos/{id}/servicios` | app o pública | 002, 047 | Spec047CacheYReglasTests | GatewayRoutingTests (+4) | SesionRequeridaMercadoSecurityTests | — |
| market | `GET /api/v1/visitas/{id}` | app o pública | 021, 022, 026, 049, 050, 051, 056, 063, 064 | Spec050VisitFieldsTests | ChatTestHost (+16) | AccesoVisitasSecurityTests (+2) | — |
| market | `GET /api/v1/visitas/{id}/ajustes-pendientes` | app o pública | 063 | — | GatewayRoutingTests (+1) | — | — |
| market | `POST /api/v1/visitas/{id}/aviso` | app o pública | 022 | — | GatewayRoutingTests (+2) | — | — |
| market | `POST /api/v1/visitas/{id}/cancelar` | app o pública | 050 | — | GatewayRoutingTests (+1) | — | — |
| market | `POST /api/v1/visitas/{id}/cliente-ausente` | app o pública | 050 | — | GatewayRoutingTests (+2) | — | — |
| market | `POST /api/v1/visitas/{id}/cotizacion-final` | app o pública | 049, 063 | — | GatewayRoutingTests (+3) | — | — |
| market | `GET /api/v1/visitas/{id}/cotizacion-final` | app o pública | 049, 063 | — | GatewayRoutingTests (+3) | — | — |
| market | `POST /api/v1/visitas/{id}/cotizacion-final/decision` | app o pública | 049 | — | GatewayRoutingTests (+2) | — | — |
| market | `POST /api/v1/visitas/{id}/llegada` | app o pública | 022, 064 | — | GatewayRoutingTests (+2) | — | — |
| market | `POST /api/v1/visitas/{id}/no-terminado` | app o pública | 050 | — | GatewayRoutingTests (+1) | — | — |
| market | `POST /api/v1/visitas/{id}/opinion` | app o pública | 051 | Spec051ReviewsTests (+1) | Spec020EstadosPorVisitaTests (+5) | — | — |
| market | `PUT /api/v1/visitas/{id}/permiso-fotos` | app o pública | 050 | — | GatewayRoutingTests (+2) | — | — |
| market | `POST /api/v1/visitas/{id}/reprogramar` | app o pública | 050 | — | GatewayRoutingTests (+1) | — | — |
| market | `POST /api/v1/visitas/{id}/reprogramar/respuesta` | app o pública | 050 | — | GatewayRoutingTests | — | — |
| market | `POST /api/v1/visitas/{id}/tecnico-ausente` | app o pública | 064 | — | GatewayRoutingTests (+2) | — | — |
| market | `POST /api/v1/visitas/{id}/terminar` | app o pública | 050 | — | GatewayRoutingTests | — | — |
| market | `GET /api/v1/zonas/cp/{cp}` | app o pública | 023 | — | GatewayRoutingTests (+1) | — | — |
| market | `POST /api/v1/zonas/lista-espera` | app o pública | 023 | Spec002ServiceStructureTests (+1) | GatewayRoutingTests (+3) | — | — |
