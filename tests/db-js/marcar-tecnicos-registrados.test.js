// Pruebas de db/relleno/marcar-tecnicos-registrados.js sin MongoDB (spec 046, enmienda propuesta del 2026-11-30).
// El script es de mongosh (usa Mongo, print y quit como globales): se ejecuta en un contexto de `vm` con bases en memoria.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const SCRIPT = path.resolve(__dirname, '..', '..', 'db', 'relleno', 'marcar-tecnicos-registrados.js');

class Cuentas {
  constructor(docs) { this.docs = docs; }
  findOne(filter) { return this.docs.find((d) => d.sub === filter.sub) || null; }
  updateOne(filter, update) {
    const doc = this.docs.find((d) => d.sub === filter.sub && d.esTecnico !== true);
    if (!doc) return;
    Object.assign(doc, update.$set);
    doc.version += update.$inc.version;
  }
}

function ejecutar(env, tecnicos, cuentas) {
  const salida = [];
  const contexto = {
    process: { env },
    print: (linea) => salida.push(String(linea)),
    quit: (codigo) => { throw new Error(`quit(${codigo})`); },
    Date,
    Mongo: class {
      getDB(nombre) {
        return nombre === 'market' ? { tecnicos: { find: () => ({ forEach: (f) => tecnicos.forEach(f) }) } } : { usuarios: cuentas };
      }
    },
  };
  vm.runInNewContext(fs.readFileSync(SCRIPT, 'utf8'), contexto);
  return salida;
}

const tecnicos = [{ usuarioId: 'a' }, { usuarioId: 'b' }, { usuarioId: 'c' }, { usuarioId: 'd' }, { nombre: 'sin usuarioId' }];
const nuevasCuentas = () => new Cuentas([
  { sub: 'a', esTecnico: false, estado: 'activa', version: 3 },
  { sub: 'b', esTecnico: true, estado: 'activa', version: 5 },
  { sub: 'c', esTecnico: false, estado: 'eliminada', version: 1 },
]);

test('por omisión solo simula: cuenta y no escribe', () => {
  const cuentas = nuevasCuentas();
  const salida = ejecutar({ KNOCK_DB_URI: 'mongodb://falso' }, tecnicos, cuentas);

  assert.equal(cuentas.docs[0].esTecnico, false);
  assert.match(salida.at(-1), /Perfiles de técnico: 4\. Sin cuenta o eliminada: 2\. Ya marcadas: 1\. Por marcar \(simulación\): 1\./);
});

test('con KNOCK_APLICAR=si marca solo las cuentas vivas sin marca, sube su versión y no repite', () => {
  const cuentas = nuevasCuentas();
  const env = { KNOCK_DB_URI: 'mongodb://falso', KNOCK_APLICAR: 'si' };

  ejecutar(env, tecnicos, cuentas);
  const segunda = ejecutar(env, tecnicos, cuentas);

  assert.deepEqual(cuentas.docs.map((d) => [d.sub, d.esTecnico, d.version]), [['a', true, 4], ['b', true, 5], ['c', false, 1]]);
  assert.match(segunda.at(-1), /Ya marcadas: 2\. Marcadas: 0\./);
});

test('sin KNOCK_DB_URI termina con código 2 y con un nombre de base inválido también', () => {
  assert.throws(() => ejecutar({}, [], nuevasCuentas()), /quit\(2\)/);
  assert.throws(() => ejecutar({ KNOCK_DB_URI: 'x', KNOCK_DB_MARKET: 'mal nombre!' }, [], nuevasCuentas()), /quit\(2\)/);
});
