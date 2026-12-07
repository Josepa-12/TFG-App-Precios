// Historia 5.1: las monedas solo bajan con una compra válida del catálogo y solo se equipa lo que es tuyo.
'use strict';
const { test, before, beforeEach, after } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default;
require('firebase/compat/firestore');
const horaServidor = () => firebase.firestore.FieldValue.serverTimestamp();
const sumar = n => firebase.firestore.FieldValue.increment(n);
let entorno;
const de = (uid = 'A') => entorno.authenticatedContext(uid).firestore();
const compra = (id, precio, extra = {}) => ({ monedas: sumar(-precio), compras: { [id]: horaServidor() }, ...extra });
const comprar = (id, precio, { uid = 'A', extra } = {}) =>
  de(uid).doc(`usuarios/${uid}`).set(compra(id, precio, extra), { merge: true });
const equipar = (equipados, uid = 'A') => de(uid).doc(`usuarios/${uid}`).set({ equipados }, { merge: true });
const leer = async (uid = 'A') => (await de(uid).doc(`usuarios/${uid}`).get()).data();

before(async () => {
  if (!process.env.FIRESTORE_EMULATOR_HOST) throw new Error('Ejecuta npm test con el emulador.');
  const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`);
  entorno = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: {
    host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8'),
  } });
});
beforeEach(async () => {
  await entorno.clearFirestore();
  await entorno.withSecurityRulesDisabled(async contexto => {
    const db = contexto.firestore();
    const ahora = new Date();
    await db.doc('usuarios/A').set({ tipo: 'cliente', creado: ahora, monedas: 120, xp: 300 });
    await db.doc('usuarios/P').set({ tipo: 'cliente', creado: ahora, monedas: 100, xp: 0 });
    await db.doc('usuarios/B').set({ tipo: 'negocio', creado: ahora, monedas: 500 });
    await db.doc('usuarios/R').set({ tipo: 'cliente', creado: ahora, monedas: 1000, xp: 0 });
  });
});
after(async () => { if (entorno) await entorno.cleanup(); });

test('coche: compra por 200 y equipo; sin compra, saldo o precio correcto se rechaza', async () => {
  await assertFails(equipar({ posicion: 'posicion/coche' }, 'R'));
  await assertFails(comprar('posicion/coche', 200));
  await assertFails(comprar('posicion/coche', 199, { uid: 'R' }));
  await assertFails(comprar('posicion/coche', 201, { uid: 'R' }));
  await assertSucceeds(comprar('posicion/coche', 200, { uid: 'R' }));
  await assertSucceeds(equipar({ posicion: 'posicion/coche' }, 'R'));
  assert.equal((await leer('R')).monedas, 800);
  await assertFails(comprar('posicion/coche', 200, { uid: 'R' }));
  await assertFails(comprar('posicion/coche', 200, { uid: 'B' }));
  await assertFails(entorno.unauthenticatedContext().firestore().doc('usuarios/R')
    .set({ equipados: { posicion: 'posicion/coche' } }, { merge: true }));
});

test('comprar la discontinua con 120: permitido, quedan 20 y es suya', async () => {
  await assertSucceeds(comprar('ruta/discontinua', 100));
  const d = await leer();
  assert.equal(d.monedas, 20);
  assert.equal(d.xp, 300);
  assert.ok(d.compras['ruta/discontinua']);
});
test('comprar con el saldo justo (queda 0): permitido', async () => {
  await assertSucceeds(comprar('ruta/discontinua', 100, { uid: 'P' }));
  assert.equal((await leer('P')).monedas, 0);
});
test('cada precio del catálogo: permitido', async () => {
  for (const [id, precio] of [['posicion/dorada', 150], ['posicion/neon', 200], ['posicion/coche', 200], ['ruta/discontinua', 100], ['ruta/dorada', 250]])
    await assertSucceeds(comprar(id, precio, { uid: 'R' }));
  assert.equal((await leer('R')).monedas, 100);
});
test('precio falso (−1 por la dorada): denegado', async () => {
  await assertFails(comprar('posicion/dorada', 1, { uid: 'R' }));
  await assertFails(comprar('posicion/dorada', 151, { uid: 'R' }));
  assert.equal((await leer('R')).monedas, 1000);
});
test('doble compra (la clave ya está en compras): denegado', async () => {
  await assertSucceeds(comprar('ruta/discontinua', 100, { uid: 'R' }));
  await assertFails(comprar('ruta/discontinua', 100, { uid: 'R' }));
  assert.equal((await leer('R')).monedas, 900);
});
test('quedar en negativo (dorada 150 con 100): denegado', async () => {
  await assertFails(comprar('posicion/dorada', 150, { uid: 'P' }));
  assert.equal((await leer('P')).monedas, 100);
});
test('equipar algo no comprado (neón): denegado', async () => {
  await assertFails(equipar({ posicion: 'posicion/neon' }));
});
test('equipar lo comprado y las clásicas: permitido', async () => {
  await assertSucceeds(comprar('ruta/discontinua', 100));
  await assertSucceeds(equipar({ ruta: 'ruta/discontinua' }));
  await assertSucceeds(equipar({ posicion: 'posicion/clasica' }));
  await assertSucceeds(equipar({ ruta: 'ruta/clasica' }));
  assert.deepEqual((await leer()).equipados, { posicion: 'posicion/clasica', ruta: 'ruta/clasica' });
});
test('equipar con un id de otro tipo, inventado o con otra clave: denegado', async () => {
  await assertSucceeds(comprar('ruta/discontinua', 100));
  await assertFails(equipar({ posicion: 'ruta/discontinua' }));
  await assertFails(equipar({ ruta: 'ruta/arcoiris' }));
  await assertFails(equipar({ sombrero: 'posicion/clasica' }));
  await assertFails(equipar('posicion/clasica'));
});
test('negocio: ni compra ni equipa', async () => {
  await assertFails(comprar('ruta/discontinua', 100, { uid: 'B' }));
  await assertFails(equipar({ ruta: 'ruta/clasica' }, 'B'));
  assert.equal((await leer('B')).monedas, 500);
});
test('comprar en el documento de otro: denegado', async () => {
  await assertFails(de('R').doc('usuarios/A').set(compra('ruta/discontinua', 100), { merge: true }));
});
for (const [caso, campos] of Object.entries({
  'una clásica (gratis)': compra('ruta/clasica', 0),
  'un id fuera del catálogo': compra('ruta/arcoiris', 100),
  'dos cosméticos a la vez': { monedas: sumar(-250), compras: { 'ruta/discontinua': horaServidor(), 'posicion/dorada': horaServidor() } },
  'con XP': compra('ruta/discontinua', 100, { xp: sumar(5) }),
  'tocando otro campo': compra('ruta/discontinua', 100, { ajustes: { tema: 'oscuro' } }),
  'equipando a la vez': compra('ruta/discontinua', 100, { equipados: { ruta: 'ruta/discontinua' } }),
  'sin la hora del servidor': { monedas: sumar(-100), compras: { 'ruta/discontinua': new Date() } },
  'compras sin restar monedas': { compras: { 'ruta/discontinua': horaServidor() } },
  'restar monedas sin compra': { monedas: sumar(-100) },
})) test(`trampa (${caso}): denegado y nada cambia`, async () => {
  await assertFails(de().doc('usuarios/A').set(campos, { merge: true }));
  const d = await leer();
  assert.equal(d.monedas, 120);
  assert.equal(d.compras, undefined);
});
test('quitar o cambiar una compra: denegado', async () => {
  await assertSucceeds(comprar('ruta/discontinua', 100, { uid: 'R' }));
  await assertFails(de('R').doc('usuarios/R').update({ compras: {} }));
  await assertFails(de('R').doc('usuarios/R').set({ compras: { 'ruta/discontinua': horaServidor() } }, { merge: true }));
});
test('crear el usuario con compras o equipados: denegado', async () => {
  await assertFails(de('N').doc('usuarios/N').set({ tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 0,
    compras: { 'ruta/dorada': horaServidor() } }));
  await assertFails(de('N').doc('usuarios/N').set({ tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 0,
    equipados: { ruta: 'ruta/clasica' } }));
  await assertSucceeds(de('N').doc('usuarios/N').set({ tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 0 }));
});
test('ajustes con compras y equipados guardados: sigue permitido', async () => {
  await assertSucceeds(comprar('ruta/discontinua', 100));
  await assertSucceeds(equipar({ ruta: 'ruta/discontinua' }));
  await assertSucceeds(de().doc('usuarios/A').set({ ajustes: { tema: 'oscuro' } }, { merge: true }));
});
