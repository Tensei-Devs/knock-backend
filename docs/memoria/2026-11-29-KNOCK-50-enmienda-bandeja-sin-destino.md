# KNOCK-50 · Enmienda de la spec 054: eventos de la bandeja sin destino

## Qué cambió

- La spec 054 recibe la nota de enmienda del 2026-11-29 (sin firmar) y su línea de firma sin marcar. Define el estado terminal `sin_destino` de `outbox`, la lista cerrada de tipos de Mercado e Identidad que no tienen entrega, la limpieza a los 14 días con el índice `limpiarEn` que ya existe, el efecto sobre la alerta y la reserva, un instrumento de métrica nuevo, la limpieza única de lo acumulado (script idempotente que no se ejecuta aquí), la reversa y los casos CA-26 a CA-32.
- `task.md` agrega T-11 a T-14, todas pendientes. No cambia código, scripts de `db/` ni documentación de eventos.

## Por qué

- Un evento sin consumidor no tiene estado final: en Mercado se queda `pendiente` y cuenta en la alerta de atraso; en Identidad termina `fallido` con un aviso que no corresponde a ningún fallo.

## A evitar

- Dejar un tipo nuevo en el buzón sin entrega y sin entrar a la lista de `sin_destino`: sigue quedando `pendiente` y alertando, por diseño.
- Ejecutar la limpieza única contra la base real sin la confirmación expresa del responsable del proyecto.

## Decidido

- El estado, la lista y que ningún tipo espera a un consumidor los decidió quien lleva la jefatura técnica del proyecto en esta sesión; la enmienda sigue sin firmar hasta que firme la persona que aprueba.
