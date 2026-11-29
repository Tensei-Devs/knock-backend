// Pruebas de db/entrega.js y db/relleno/tecnicos-busqueda.js sin MongoDB ni Redis (KNOCK-297, SonarCloud S2871, S7773 y S8786).
// Los scripts son de mongosh (usan Mongo, EJSON, print y quit como globales): se ejecutan en un contexto de `vm` con una base en memoria.
// Uso: node --test tests/db-js/
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const ROOT = path.resolve(__dirname, '..', '..');

class FinDelScript extends Error {
  constructor(code) {
    super(`quit(${code})`);
    this.code = code;
  }
}

function fakeObjectId(hex) {
  return { toString: () => hex, hex };
}

// EJSON mínimo: solo {"$oid": "..."} (lo único que usan las semillas del catálogo).
function ejsonParse(text) {
  return JSON.parse(text, (_key, value) => (value && typeof value === 'object' && typeof value.$oid === 'string' ? fakeObjectId(value.$oid) : value));
}

function matches(doc, filter) {
  return Object.entries(filter).every(([key, expected]) => {
    if (expected && typeof expected === 'object' && '$ne' in expected) return doc[key] !== expected.$ne;
    if (expected && typeof expected === 'object' && '$exists' in expected) return (doc[key] !== undefined) === expected.$exists;
    return String(doc[key]) === String(expected);
  });
}

class FakeCollection {
  constructor(docs = []) {
    this.docs = docs;
    this.replaced = 0;
    this.inserted = 0;
  }
  findOne(filter) { return this.docs.find((d) => matches(d, filter)) || null; }
  insertOne(doc) { this.docs.push({ ...doc }); this.inserted += 1; }
  replaceOne(filter, doc) {
    const i = this.docs.findIndex((d) => matches(d, filter));
    this.docs[i] = { ...doc };
    this.replaced += 1;
  }
  updateOne(filter, update) {
    let doc = this.docs.find((d) => matches(d, filter));
    if (!doc) {
      if (!update.$setOnInsert && !update.$inc) return { modifiedCount: 0 };
      doc = { ...filter, ...(update.$setOnInsert || {}) };
      this.docs.push(doc);
    }
    Object.assign(doc, update.$set || {});
    for (const [k, v] of Object.entries(update.$inc || {})) doc[k] = (doc[k] || 0) + v;
    for (const k of Object.keys(update.$unset || {})) delete doc[k];
    return { modifiedCount: 1 };
  }
  countDocuments() { return this.docs.length; }
  find(filter = {}) {
    const found = this.docs.filter((d) => matches(d, filter));
    const cursor = { toArray: () => found, sort: () => cursor, hasNext: () => found.length > 0, next: () => found.shift() };
    return cursor;
  }
}

function fakeDb(collections) {
  const cache = new Map();
  const get = (name) => {
    if (!cache.has(name)) cache.set(name, collections[name] || new FakeCollection());
    return cache.get(name);
  };
  return new Proxy({ getCollection: get }, { get: (target, name) => (name in target ? target[name] : get(name)) });
}

// Ejecuta un script de mongosh y devuelve lo impreso y el código con que terminó (null si no llamó a quit).
async function ejecutar(relativePath, env, db) {
  let source = fs.readFileSync(path.join(ROOT, relativePath), 'utf8');
  if (relativePath.endsWith('entrega.js')) {
    assert.ok(source.includes('deliver().then('));
    source = source.replace('deliver().then(', 'globalThis.__fin = deliver().then(');
  }
  const salida = [];
  const context = vm.createContext({
    process: { env },
    require,
    Buffer,
    setTimeout,
    clearTimeout,
    print: (text) => salida.push(String(text)),
    // En mongosh `quit` termina el proceso: aquí se recuerda el primer código aunque un `catch` del script atrape la excepción.
    quit: (code) => {
      primerCodigo ??= code;
      throw new FinDelScript(code);
    },
    Mongo: class { getDB() { return db; } },
    // Los scripts numerados de índices no se prueban aquí.
    load: () => true,
    EJSON: { parse: ejsonParse },
    ObjectId: fakeObjectId,
    Int32: Number,
    Double: Number,
  });
  let primerCodigo = null;
  try {
    vm.runInContext(source, context, { filename: relativePath });
    if (context.__fin) await context.__fin;
  } catch (error) {
    if (!(error instanceof FinDelScript)) throw error;
  }
  return { salida, codigo: primerCodigo };
}

test('entrega.js: carga el catálogo y, al repetirla con los campos en otro orden, no reescribe nada (serialización estable con sort)', async () => {
  const market = fakeDb({});
  const env = { KNOCK_DB_URI: 'mongodb://falso', KNOCK_DB_DIR: path.join(ROOT, 'db') + '/' };

  const primera = await ejecutar('db/entrega.js', env, market);
  assert.equal(primera.codigo, 2, 'sin KNOCK_REDIS_HOST y con escrituras debe terminar con código 2');
  const oficios = market.getCollection('oficios');
  assert.ok(oficios.inserted > 0);

  // Mismos datos con las claves en orden inverso: el contenido es igual, así que no debe subir `version`.
  for (const nombre of ['oficios', 'colonias']) {
    const coleccion = market.getCollection(nombre);
    coleccion.docs = coleccion.docs.map((d) => Object.fromEntries(Object.entries(d).reverse()));
  }
  const versiones = oficios.docs.map((d) => d.version);
  const segunda = await ejecutar('db/entrega.js', env, market);
  assert.equal(segunda.codigo, null);
  assert.equal(oficios.replaced, 0);
  assert.equal(market.getCollection('colonias').replaced, 0);
  assert.deepEqual(oficios.docs.map((d) => d.version), versiones);
  assert.ok(segunda.salida.some((l) => l.startsWith('Sin cambios en MongoDB')));
});

test('entrega.js: cambia de verdad un campo y sube la versión una sola vez', async () => {
  const market = fakeDb({});
  const env = { KNOCK_DB_URI: 'mongodb://falso', KNOCK_DB_DIR: path.join(ROOT, 'db') };
  await ejecutar('db/entrega.js', env, market);
  const oficios = market.getCollection('oficios');
  oficios.docs[0].nombre = 'Cambiado';
  await ejecutar('db/entrega.js', env, market);
  assert.equal(oficios.replaced, 1);
  assert.equal(oficios.docs[0].version, 2);
});

test('entrega.js: las barras finales de KNOCK_DB_DIR se quitan sin expresión regular (también con miles de barras)', async () => {
  const market = fakeDb({});
  const barras = '/'.repeat(50000) + '\\'.repeat(50000);
  const inicio = Date.now();
  const resultado = await ejecutar('db/entrega.js', { KNOCK_DB_URI: 'mongodb://falso', KNOCK_DB_DIR: path.join(ROOT, 'db') + barras }, market);
  assert.equal(resultado.codigo, 2);
  assert.ok(Date.now() - inicio < 5000, 'no debe tardar tiempo cuadrático');
});

test('entrega.js: sin KNOCK_DB_URI termina con código 2 y no imprime la URI', async () => {
  const resultado = await ejecutar('db/entrega.js', {}, fakeDb({}));
  assert.equal(resultado.codigo, 2);
});

test('tecnicos-busqueda.js: los conteos por campo salen en orden alfabético', async () => {
  const tecnicos = new FakeCollection([
    { _id: fakeObjectId('a'.repeat(24)), nombre: 'Ana Pérez', nombreNegocio: 'Taller Ana', reputacion: { total: 3, promedio: 4.5 } },
    { _id: fakeObjectId('b'.repeat(24)), nombre: 'Luis Gómez', reputacion: { total: 0, promedio: null }, calificacion: 3 },
  ]);
  const market = fakeDb({ tecnicos, colonias: new FakeCollection() });
  const resultado = await ejecutar('db/relleno/tecnicos-busqueda.js', { KNOCK_DB_URI: 'mongodb://falso' }, market);
  assert.equal(resultado.codigo, null);
  const campos = resultado.salida
    .filter((l) => /^ {2}[-\w]+: \d+$/.test(l))
    .map((l) => l.trim().split(':')[0]);
  assert.ok(campos.length >= 3, `se esperaban varios campos y llegaron ${campos.join(', ')}`);
  assert.deepEqual(campos, [...campos].sort((a, b) => (a < b ? -1 : a > b ? 1 : 0)));
  assert.ok(resultado.salida.some((l) => l.startsWith('Simulación terminada')));
});
