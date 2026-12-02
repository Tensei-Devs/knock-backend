# KNOCK-133 · Bloque C del backend: panel completo, avisos y agenda

## Qué cambió

- Agenda: `zona` (centro de la colonia) en cada elemento de `GET /api/v1/agenda` (spec 050, AGE-01 a AGE-03).
- Avisos: `OpinionCreada` ya no es `sin_destino`; Mercado entrega `opinion_nueva` (categoría `visitas`, texto fijo) y Mensajería lo agrega al catálogo (spec 051, AVI-01 a AVI-03). Identidad agrega `recuperacion_solicitada` (categoría `seguridad`) al crear un caso de recuperación (spec 039, SEL-03).
- Bloqueo: `TechnicianBlockFilter` en mapa, autocompletar y búsqueda, y 404 `technician_not_found` en el perfil y sus subrutas; el mapa guarda en caché los puntos y filtra y agrupa después (spec 043, BLQ-01 a BLQ-03).
- Reportes de respuestas del asistente: `referencia.tipo = respuesta_asistente` en `POST /reportes`, con cuerpo de hasta 16 KB; la decisión del panel no toca cuentas (specs 043 REP-IA y 053 PAN-04).
- Panel: cola de reportes con `referencia` y `apelacion`, `GET /admin/reportes/{id}` con auditoría `reporte_consultado`, `GET /admin/apelaciones`, `GET /admin/opiniones/{id}` con auditoría `opinion_consultada` por la bandeja (specs 053, 060 y 061).
- Recuperación de acceso sin selfie: actividad reciente, aprobación en espera de 24 h con la tarea `EjecutarRecuperacion` y rechazo del titular (spec 039, SEL-01 a SEL-03).
- Pruebas de trazabilidad de la auditoría por evento (spec 033, AUD-01 y AUD-02).

## Por qué

- Enmiendas del 2026-12-01 firmadas por José; cada punto cita su criterio en el nombre de la prueba.

## A evitar

- Cachear por persona: el filtro de bloqueos va después de la caché compartida; ninguna clave lleva datos de quien consulta.
- Ejecutar la recuperación al aprobar cuando hay actividad reciente y no han pasado 24 horas: el número cambia solo por la tarea.
- Registrar o devolver el texto de reportes, apelaciones u opiniones fuera de sus detalles del panel.

## Decidido

- Pendientes que decide una persona: la evidencia del detalle de reportes sale vacía hasta que exista una vía hacia las imágenes (spec 032); las fotos del detalle de opinión usan el uso `trabajo`; `mismaPersona` de la lista de apelaciones es `false` mientras están pendientes; el `correlationId` de la auditoría por evento es el de la entrega interna, no el de la petición original del panel; el rechazo del titular usa la política `reportes`.
