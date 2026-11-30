# Sugerencia de oficio con Azure AI Vision (spec 067, KNOCK-266)

## Qué cambió
Ruta `POST /api/v1/asistente/sugerencia-oficio` en Mercado, con su entrada en la puerta de entrada y en el contrato (cambio aditivo). Puerto `IClasificadorDeFoto` con el adaptador de Azure AI Vision (solo etiquetas, identidad administrada, 5 s, un reintento, cortacircuito de 60 s), tabla versionada etiqueta → oficio, topes atómicos en Redis, respaldo por sinónimos de la spec 027 y métricas `Knock.SugerenciaOficio`. Métodos nuevos de solo lectura `IMediaApi.ReadReducedPhotoAsync` e `ICatalogApi.DetectTradesByTextAsync`. Terraform: `enable_azure_vision` (`false`), cuenta `ComputerVision` F0 en `westus` sin llaves, rol `Cognitive Services User` para Mercado y alcance de EXC-034 ampliado a esa cuenta. Sin eventos nuevos, sin colecciones y sin paquetes nuevos.

## Por qué
Es la función de aprendizaje automático que pide el profesor con un servicio de la nube elegida, sin modelo propio.

## Decidido
Con solo texto y la función encendida, `motivoRespaldo = no_match` (el contrato no tiene un valor para «sin foto»). Si la detección por sinónimos no entiende el texto, `fuente = ninguna`. La clave de Redis por persona lleva una huella SHA-256 del `sub`, no el `sub`. Un fallo de la cuenta de archivos o de la base durante el análisis usa el respaldo. Los cambios de `deploy/**` van en un commit aparte.

## Pendiente
Las fotos de ajuste y de evaluación, la corrida real con autorización y el reporte (T-01, T-06): el umbral (0.5) y la tabla `1-provisional` no están ajustados y no hay ninguna cifra de acierto. El recurso de Azure no existe y la función sigue apagada. El aviso de privacidad de la landing y de la app (repositorio frontend) falta de actualizar.

## A evitar
No llamar aprendizaje automático al respaldo ni a «Recomendadas». No subir de F0 sin enmienda. No encender sin el aviso de privacidad publicado y sin la autorización de la persona dueña de la suscripción. No ajustar la tabla con las fotos de evaluación. En pruebas de Mercado, la configuración en memoria de `WebApplicationFactory` no la ve el registro de módulos: para encender un interruptor en pruebas hay que sustituir el servicio o usar `UseSetting`.
