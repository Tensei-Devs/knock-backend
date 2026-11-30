# 2026-11-29 · KNOCK-266 · Planes de las specs 055, 060 a 064 y conciliación de task.md

## Qué cambió
Se agregó `plan.md` a las specs 055, 060, 061, 062, 063 y 064, que no lo tenían; cada uno describe el enfoque, los archivos, las dependencias y el orden con los que ya se implementó la spec, tomado de la spec aprobada y del código de `sprint-05`, sin requisitos nuevos. Además se comparó la columna de estado de los `task.md` con el código y las pruebas, y se marcaron como hechas solo las tareas con evidencia verificada: 008 T-03, T-04 y T-05, 013 T-01 a T-04, 044 T-00 y 061 T-08. La 053 T-08 pasó de pendiente a parcial (CA-38 no inspecciona los registros), la 055 T-11 anota que `docs/arquitectura.md` no menciona las bibliotecas `Knock.Hosting*`, y las 063 T-04 y 064 T-03 aclaran que el 422 del `id` quedó sustituido por el 400 de su T-07. No se tocó ningún `spec.md`.

## Por qué
Una spec aprobada sin plan rompe el flujo de AGENTS.md, y un `task.md` desactualizado hace creer que falta trabajo que ya está o que ya está lo que falta. Cada estado cita archivo o prueba y lo que no se pudo comprobar (CI, Azure, revisión de par) queda abierto con su motivo.

## A evitar
- Marcar «hecha» una tarea cuyo caso no tiene prueba con su ID o cuya evidencia solo existe en una rama: se deja parcial y se nombra lo que falta.
- Dar por pendiente lo que otra spec ya entregó (por ejemplo, el aviso dentro de la app de la 044 lo cubre la 037): buscar primero el código y su prueba.
- Escribir un plan que invente archivos o requisitos: se redacta solo desde la spec y desde lo que el código ya hace, y donde el código difiere de la spec (nombres de controladores o ubicación de pruebas) se dice cuál es el real.
