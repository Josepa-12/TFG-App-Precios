'use strict';
// Regresión: la persistencia del alta antigua (8.2) ya no está permitida.
const { test, before, beforeEach, after } = require('node:test');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default;
require('firebase/compat/firestore');

let env;
const id = 'alta-' + 'a'.repeat(20);
const ts = () => firebase.firestore.FieldValue.serverTimestamp();
const db = () => env.authenticatedContext('A').firestore();

before(async () => {
  const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`);
  env = await initializeTestEnvironment({
    projectId: 'demo-pricemap',
    firestore: { host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8') },
  });
});
beforeEach(async () => {
  await env.clearFirestore();
  await env.withSecurityRulesDisabled(c => c.firestore().doc('usuarios/A').set({ tipo: 'negocio', creado: new Date(0) }));
});
after(async () => env.cleanup());

test('8.2: lote antiguo con propietario rechazado', async () => {
  const d = db();
  const b = d.batch();
  b.set(d.doc(`lugares/${id}`), { nombre: 'Bar Pepe', tipo: 'Bar', plantilla: 'hosteleria', lat: 36.78, lon: -6.35, direccion: '', dueno: 'A', creado: ts() });
  b.set(d.doc(`propiedad/${id}`), { uid: 'A', estado: 'pendiente', creado: ts() });
  b.set(d.doc(`usuarios/A/locales/${id}`), { lugarId: id, email: 'a@b.es', creado: ts() });
  b.set(d.doc('usuarios/A'), { altas: 1, altaId: id }, { merge: true });
  await assertFails(b.commit());
});

test('8.2: contador altas/altaId retirado', () =>
  assertFails(db().doc('usuarios/A').set({ altas: 1, altaId: id }, { merge: true })));

test('8.2: lugar anterior tampoco se borra con su propietario', async () => {
  await env.withSecurityRulesDisabled(c => c.firestore().doc(`lugares/${id}`).set({ dueno: 'A' }));
  await db().doc('usuarios/A').delete();
  await assertFails(db().doc(`lugares/${id}`).delete());
});
