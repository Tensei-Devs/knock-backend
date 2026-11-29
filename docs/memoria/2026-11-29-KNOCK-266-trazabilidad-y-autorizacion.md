# KNOCK-266 · Trazabilidad sin falsos OK y autorización declarada

## Qué cambió

- `sdd_lint.py --trace` exige el nombre completo del caso con límites (`CA_NNN_NN`, `TC_HU_NNN_NN`), reconoce `CA-E01`, `CA-08a`, las filas TC de las specs numeradas y las viñetas con paréntesis o sangría, y falla con cero casos, sin pruebas o con casos sin prueba. El mantenedor autorizó modificar el script. El CI no cambia.
- `AutorizacionDeclaradaTests` exige autorización declarada en cada acción y hub de Identidad, Mercado y Mensajería, o una entrada comentada en la lista pública; las rutas mapeadas a mano también tienen lista.

## Por qué

- La traza daba OK por subcadenas o con cero casos, e Identidad y Mercado no tienen política de respaldo.

## A evitar

- Agregar una ruta a una lista pública sin escribir con qué credencial se protege o por qué es pública.
- Leer el OK de la traza como cobertura: solo reconoce nombres.

## Decidido

- Las specs que hoy quedan en rojo no se corrigen aquí. El CI solo traza specs BUG de la raíz y la única en rojo (BUG-001) ya lo estaba.
