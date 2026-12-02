'use strict';
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { mkdtempSync, writeFileSync, rmSync, readFileSync } = require('node:fs');
const { tmpdir } = require('node:os');
const { join } = require('node:path');
const { sembrar } = require('../sembrar/sembrar');
const { validarContactos, leerContactos } = require('../sembrar/contactos');
const lugares = { lugares: [{ id: 'bar' }, { id: 'cafe' }] };
test('tabla vacia y normalizacion', () => { assert.deepEqual(validarContactos('{}', lugares), []); assert.deepEqual(validarContactos('{"bar":"Info@Local.es"}', lugares), [{ id: 'bar', email: 'info@local.es' }]); });
for (const entrada of ['"desconocido":"a@b.es"', '"bar":"sin-arroba"', '"bar":null', '"bar":"a@@b.es"', '"bar":" a@b.es"', '"bar":"a..b@b.es"', '"bar":"a@-b.es"']) test(`rechaza con linea ${entrada}`, () => assert.throws(() => validarContactos(`{\n${entrada}\n}`, lugares), /línea 2/));
for (const texto of ['[]', 'null', '5', '{', '{"bar":"a@b.es","bar":"c@b.es"}']) test(`tabla invalida ${texto}`, () => assert.throws(() => validarContactos(texto, lugares)));
test('Sembrado en emulador: dos ejecuciones iguales, tabla mala no escribe', async () => {
  assert.ok(process.env.FIRESTORE_EMULATOR_HOST);
  const cargar = require('node:module').createRequire(join(__dirname, '../sembrar/package.json'));
  const { initializeApp, deleteApp } = cargar('firebase-admin/app');
  const { getFirestore } = cargar('firebase-admin/firestore');
  const app = initializeApp({ projectId: 'demo-pricemap' }, 'prueba-sembrado');
  const db = getFirestore(app);
  const carpeta = mkdtempSync(join(tmpdir(), 'pricemap-contactos-'));
  const ruta = join(carpeta, 'contactos.json');
  const base = join(__dirname, '../../unity/PriceMap/Assets/Datos/Resources/lugares.json');
  const ids = JSON.parse(readFileSync(base, 'utf8')).lugares.slice(0, 2).map(l => l.id);
  const proyectoAnterior = process.env.GCLOUD_PROJECT;
  process.env.GCLOUD_PROJECT = 'demo-pricemap';
  const ejecutar = () => sembrar(ruta);
  const leer = async () => (await db.collection('contactosLugares').get()).docs.map(d => ({ id: d.id, ...d.data() }));
  try {
    await db.recursiveDelete(db.collection('contactosLugares'));
    writeFileSync(ruta, JSON.stringify({ [ids[0]]: 'Info@Local.es', [ids[1]]: 'Cafe@Local.es' }));
    assert.equal(leerContactos(ruta, base).length, 2);
    await ejecutar(); const primera = await leer(); assert.equal(primera.length, 2); assert.ok(primera.every(d => d.email === d.email.toLowerCase()));
    await ejecutar(); assert.deepEqual(await leer(), primera);
    for (const malo of [{ desconocido: 'a@b.es' }, { [ids[1]]: 'invalido' }]) {
      writeFileSync(ruta, JSON.stringify({ [ids[0]]: 'cambiado@local.es', ...malo }, null, 2));
      await assert.rejects(ejecutar, /línea 3/); assert.deepEqual(await leer(), primera);
    }
  } finally { if (proyectoAnterior === undefined) delete process.env.GCLOUD_PROJECT; else process.env.GCLOUD_PROJECT = proyectoAnterior; rmSync(carpeta, { recursive: true, force: true }); await deleteApp(app); }
});
