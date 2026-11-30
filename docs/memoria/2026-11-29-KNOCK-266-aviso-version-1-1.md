# KNOCK-266 · Versión 1.1 del aviso de privacidad en Identidad

## Qué cambió

- `Consentimientos:AvisoPrivacidad`, `Consentimientos:Opcionales` y `Verificacion:AvisoVersion` pasan de `1.0` a `1.1`; `Consentimientos:Terminos` sigue en `1.0`. También el valor por omisión de `OptionalConsentOptions` y el aviso de las cuentas de demo.
- Enmienda sin firma en la spec 015 (§9 exige una spec para cambiar la constante).

## Por qué

- La página de privacidad pasa a 1.1 (CURP, chat, asistente de IA, sugerencia con foto y comprobación de integridad inactiva) y cada consentimiento debe apuntar al texto vigente.

## A evitar

- Desplegar la app o el sitio 1.1 antes que Identidad, o dejar `Verificacion:AvisoVersion` distinto de `versionDelAvisoBiometrico`: crear la verificación responde 422 `consent_required`.
- Reescribir los consentimientos ya guardados: son la prueba de lo que cada persona aceptó.
