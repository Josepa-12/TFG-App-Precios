// Historia 4.11: monedas y XP solo suben en el mismo lote que un aporte o una valoración nuevos propios.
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
const ID = 'Abc12345678901234567';
const OTRO = 'Def12345678901234567';
const VAL = 'Val12345678901234567';
const LUGAR = 'bar-pepe';
const dia = fecha => fecha.toISOString().slice(0, 10).replaceAll('-', '');
let entorno, ahora, visitaId;
const de = (uid = 'A') => entorno.authenticatedContext(uid).firestore();
const aporte = () => ({ lugarId: LUGAR, conceptoId: 'menu', forma: 'fijo', importeCent: 1200, creado: horaServidor() });
const valoracion = () => ({ lugarId: LUGAR, criterios: { calidad: 4 }, creado: horaServidor() });
const recompensa = (monedas, xp, coleccion = 'aportes', id = ID) =>
  ({ monedas: sumar(monedas), xp: sumar(xp), recompensaColeccion: coleccion, recompensaId: id });

before(async () => {
  if (!process.env.FIRESTORE_EMULATOR_HOST) throw new Error('Ejecuta npm test con el emulador.');
  const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`);
  entorno = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: {
    host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8'),
  } });
});
beforeEach(async () => {
  ahora = new Date();
  visitaId = `${LUGAR}_${dia(ahora)}`;
  await entorno.clearFirestore();
  await entorno.withSecurityRulesDisabled(async contexto => {
    const db = contexto.firestore();
    await db.doc('usuarios/A').set({ tipo: 'cliente', creado: ahora, monedas: 0, xp: 0 });
    await db.doc('usuarios/B').set({ tipo: 'negocio', creado: ahora });
    await db.doc('usuarios/C').set({ tipo: 'cliente', creado: ahora }); // sin monedas ni XP: valen 0
    for (const uid of ['A', 'B', 'C']) await db.doc(`usuarios/${uid}/visitas/${visitaId}`).set({
      lugarId: LUGAR, creado: new Date(ahora.getTime() - 60000), aporteHecho: false, estado: 'nueva' });
  });
});
after(async () => { if (entorno) await entorno.cleanup(); });

// El lote del aporte (4.4) con la recompensa en «usuarios/<uid>» (null: sin ella)
function loteAporte({ uid = 'A', id = ID, premio = recompensa(10, 15), db = de(uid) } = {}) {
  const batch = db.batch();
  batch.set(db.doc(`lugares/${LUGAR}/aportes/${id}`), aporte());
  batch.set(db.doc(`usuarios/${uid}/aportes/${id}`), { ...aporte(), visitaId });
  batch.update(db.doc(`usuarios/${uid}/visitas/${visitaId}`), { aporteHecho: true, aporteId: id, estado: 'respondida' });
  if (premio) batch.set(db.doc(`usuarios/${uid}`), premio, { merge: true });
  return batch;
}
function loteValoracion({ uid = 'A', id = VAL, premio = recompensa(5, 10, 'valoraciones', VAL), db = de(uid) } = {}) {
  const batch = db.batch();
  batch.set(db.doc(`lugares/${LUGAR}/valoraciones/${id}`), valoracion());
  batch.set(db.doc(`usuarios/${uid}/valoraciones/${id}`), { ...valoracion(), visitaId });
  batch.update(db.doc(`usuarios/${uid}/visitas/${visitaId}`), { valoracionId: id });
  if (premio) batch.set(db.doc(`usuarios/${uid}`), premio, { merge: true });
  return batch;
}
const saldo = async (uid = 'A') => {
  const d = (await de(uid).doc(`usuarios/${uid}`).get()).data();
  return [d.monedas ?? 0, d.xp ?? 0];
};

test('aporte con +10 / +15 en el mismo lote: permitido y sumado', async () => {
  await assertSucceeds(loteAporte().commit());
  assert.deepEqual(await saldo(), [10, 15]);
});
test('sin monedas ni XP guardadas, cuentan como 0', async () => {
  await assertSucceeds(loteAporte({ uid: 'C', premio: recompensa(25, 30) }).commit());
  assert.deepEqual(await saldo('C'), [25, 30]);
});
test('el tope por lote (+35 / +40): permitido', async () => {
  await assertSucceeds(loteAporte({ premio: recompensa(35, 40) }).commit());
});
test('aporte y después valoración: se suman los dos lotes', async () => {
  await assertSucceeds(loteAporte().commit());
  await assertSucceeds(loteValoracion().commit());
  assert.deepEqual(await saldo(), [15, 25]);
});
for (const [caso, premio] of Object.entries({
  '+500 monedas': recompensa(500, 15),
  '+36 monedas': recompensa(36, 15),
  '+41 XP': recompensa(10, 41),
  'solo monedas, sin XP': { monedas: sumar(10), recompensaColeccion: 'aportes', recompensaId: ID },
  'restar monedas': recompensa(-5, 15),
  'restar XP': recompensa(10, -5),
  'monedas decimales': recompensa(10.5, 15),
  'sin nombrar el aporte': { monedas: sumar(10), xp: sumar(15) },
  'nombrando otra colección': recompensa(10, 15, 'favoritos'),
  'nombrando un id mal formado': recompensa(10, 15, 'aportes', 'corto'),
})) test(`trampa (${caso}): denegado y nada escrito`, async () => {
  await assertFails(loteAporte({ premio }).commit());
  assert.deepEqual(await saldo(), [0, 0]);
  assert.equal((await de().doc(`usuarios/A/aportes/${ID}`).get()).exists, false);
});
test('subir monedas y XP sin aporte en el lote: denegado', async () => {
  await assertFails(de().doc('usuarios/A').set(recompensa(10, 15), { merge: true }));
  await assertFails(de().doc('usuarios/A').update(recompensa(10, 15)));
});
test('nombrar un aporte que no está en el lote: denegado', async () => {
  await assertFails(loteAporte({ premio: recompensa(10, 15, 'aportes', OTRO) }).commit());
});
test('reutilizar un aporte ya existente: denegado', async () => {
  await assertSucceeds(loteAporte().commit());
  await assertFails(de().doc('usuarios/A').set(recompensa(10, 15, 'aportes', ID), { merge: true }));
  // Ni colándolo junto a una valoración nueva
  await assertFails(loteValoracion({ premio: recompensa(5, 10, 'aportes', ID) }).commit());
  assert.deepEqual(await saldo(), [10, 15]);
});
test('reutilizar una valoración ya existente: denegado', async () => {
  await assertSucceeds(loteAporte().commit());
  await assertSucceeds(loteValoracion().commit());
  await assertFails(de().doc('usuarios/A').set(recompensa(5, 10, 'valoraciones', VAL), { merge: true }));
});
test('poner monedas y XP a mano sin aporte nuevo: denegado', async () => {
  await assertFails(de().doc('usuarios/A').update({ monedas: 10, xp: 15, recompensaColeccion: 'aportes', recompensaId: ID }));
});
test('cambiar solo recompensaId sin subir nada: denegado', async () => {
  await assertSucceeds(loteAporte().commit());
  await assertFails(de().doc('usuarios/A').update({ recompensaId: OTRO }));
});
test('negocio: nunca recibe recompensa', async () => {
  await assertFails(loteAporte({ uid: 'B' }).commit());
  await assertFails(de('B').doc('usuarios/B').set(recompensa(10, 15), { merge: true }));
});
test('otro cliente sube las monedas de A: denegado', async () => {
  await assertFails(de('C').doc('usuarios/A').set(recompensa(10, 15), { merge: true }));
});
test('aporte sin recompensa: sigue permitido y no suma nada', async () => {
  await assertSucceeds(loteAporte({ premio: null }).commit());
  assert.deepEqual(await saldo(), [0, 0]);
});
test('ajustes sin tocar monedas: sigue permitido', async () => {
  await assertSucceeds(loteAporte().commit());
  await assertSucceeds(de().doc('usuarios/A').set({ ajustes: { tema: 'oscuro' } }, { merge: true }));
});

// Historia 5.4: el contador «aportes» (la reputación sale de él) solo sube +1 con un aporte nuevo en el lote.
const conContador = (premio, n = 1) => ({ ...premio, aportes: sumar(n) });
const contador = async (uid = 'A') => (await de(uid).doc(`usuarios/${uid}`).get()).data().aportes ?? 0;

test('aporte con recompensa y +1 aportes: permitido y contado', async () => {
  await assertSucceeds(loteAporte({ premio: conContador(recompensa(10, 15)) }).commit());
  assert.equal(await contador(), 1);
  assert.deepEqual(await saldo(), [10, 15]);
});
test('aporte sin recompensa y +1 aportes (solo el contador nombrando la copia): permitido', async () => {
  const premio = { aportes: sumar(1), recompensaColeccion: 'aportes', recompensaId: ID };
  await assertSucceeds(loteAporte({ premio }).commit());
  assert.equal(await contador(), 1);
  assert.deepEqual(await saldo(), [0, 0]);
});
test('sin aportes guardados, cuenta como 0; cinco aportes seguidos: 5', async () => {
  const ids = ['Aaa12345678901234567', 'Bbb12345678901234567', 'Ccc12345678901234567', 'Ddd12345678901234567', 'Eee12345678901234567'];
  for (const id of ids) {
    await entorno.withSecurityRulesDisabled(c => c.firestore().doc(`usuarios/C/visitas/${visitaId}`)
      .set({ lugarId: LUGAR, creado: new Date(ahora.getTime() - 60000), aporteHecho: false, estado: 'nueva' }));
    await assertSucceeds(loteAporte({ uid: 'C', id, premio: conContador(recompensa(10, 15, 'aportes', id)) }).commit());
  }
  assert.equal(await contador('C'), 5);
});
for (const [caso, premio] of Object.entries({
  '+5 aportes': conContador(recompensa(10, 15), 5),
  '+2 aportes': conContador(recompensa(10, 15), 2),
  'bajar aportes': conContador(recompensa(10, 15), -1),
  '+0 aportes': conContador(recompensa(10, 15), 0),
  'aportes decimal': conContador(recompensa(10, 15), 1.5),
  'aportes sin nombrar la copia': { monedas: sumar(10), xp: sumar(15), aportes: sumar(1) },
  'aportes nombrando una valoración': conContador(recompensa(10, 15, 'valoraciones', ID)),
  'aportes nombrando un id mal formado': conContador(recompensa(10, 15, 'aportes', 'corto')),
  'aportes nombrando una copia que no está en el lote': conContador(recompensa(10, 15, 'aportes', OTRO)),
})) test(`trampa del contador (${caso}): denegado y nada escrito`, async () => {
  await assertFails(loteAporte({ premio }).commit());
  assert.equal(await contador(), 0);
  assert.equal((await de().doc(`usuarios/A/aportes/${ID}`).get()).exists, false);
});
test('subir aportes a mano, sin aporte en el lote: denegado', async () => {
  await assertFails(de().doc('usuarios/A').update({ aportes: 1 }));
  await assertFails(de().doc('usuarios/A').update({ aportes: sumar(1) }));
  await assertFails(de().doc('usuarios/A').set({ aportes: 1, recompensaColeccion: 'aportes', recompensaId: ID }, { merge: true }));
  assert.equal(await contador(), 0);
});
test('un lote de valoración no toca el contador: +1 denegado, sin él permitido', async () => {
  await assertSucceeds(loteAporte({ premio: conContador(recompensa(10, 15)) }).commit());
  await assertFails(loteValoracion({ premio: conContador(recompensa(5, 10, 'valoraciones', VAL)) }).commit());
  await assertSucceeds(loteValoracion().commit());
  assert.equal(await contador(), 1);
});
test('reutilizar un aporte ya contado: denegado', async () => {
  await assertSucceeds(loteAporte({ premio: conContador(recompensa(10, 15)) }).commit());
  await assertFails(de().doc('usuarios/A').set({ aportes: sumar(1), recompensaColeccion: 'aportes', recompensaId: ID }, { merge: true }));
  assert.equal(await contador(), 1);
});
test('bajar o borrar el contador una vez subido: denegado', async () => {
  await assertSucceeds(loteAporte({ premio: conContador(recompensa(10, 15)) }).commit());
  await assertFails(de().doc('usuarios/A').update({ aportes: 0 }));
  await assertFails(de().doc('usuarios/A').update({ aportes: sumar(-1) }));
  assert.equal(await contador(), 1);
});
test('negocio: nunca cuenta aportes', async () => {
  await assertFails(loteAporte({ uid: 'B', premio: conContador(recompensa(10, 15)) }).commit());
  await assertFails(loteAporte({ uid: 'B', premio: { aportes: sumar(1), recompensaColeccion: 'aportes', recompensaId: ID } }).commit());
});
test('otro cliente sube los aportes de A: denegado', async () => {
  await assertFails(de('C').doc('usuarios/A').set({ aportes: sumar(1), recompensaColeccion: 'aportes', recompensaId: ID }, { merge: true }));
});
test('crear el documento con aportes ya puestos: denegado; con 0 o sin ellos, permitido', async () => {
  await entorno.withSecurityRulesDisabled(c => c.firestore().doc('usuarios/D').delete());
  const db = entorno.authenticatedContext('D').firestore();
  await assertFails(db.doc('usuarios/D').set({ tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 0, aportes: 5 }));
  await assertFails(db.doc('usuarios/D').set({ tipo: 'negocio', creado: horaServidor(), aportes: 0 }));
  await assertSucceeds(db.doc('usuarios/D').set({ tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 0, aportes: 0 }));
});
