'use strict';
// Sitios comunitarios (6a): alta sin autor, votos, premio y borrado con la cuenta.
const { test, before, beforeEach, after } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default;
require('firebase/compat/firestore');

let env;
const ID = 'alta-' + 'a'.repeat(20);
const db = (uid = 'A') => env.authenticatedContext(uid).firestore();
const ts = () => firebase.firestore.FieldValue.serverTimestamp();
const inc = n => firebase.firestore.FieldValue.increment(n);
const dia = () => new Date().toISOString().slice(0, 10).replaceAll('-', '');
const admin = (ruta, datos) => env.withSecurityRulesDisabled(c => c.firestore().doc(ruta).set(datos));
const lugar = extra => ({
  nombre: 'Bar Pepe', tipo: 'Bar', plantilla: 'hosteleria', lat: 36.78, lon: -6.35, direccion: '',
  creado: ts(), confirmado: false, si: 0, no: 0, ...extra,
});
const lugarAdmin = extra => lugar({ creado: new Date(0), ...extra });

function alta({ uid = 'A', id = ID, extra = {}, omitir = '', fecha = dia(), usuario = {} } = {}) {
  const d = db(uid);
  const b = d.batch();
  if (omitir !== 'lugar') b.set(d.doc(`lugares/${id}`), lugar(extra));
  if (omitir !== 'copia') b.set(d.doc(`usuarios/${uid}/sitios/${id}`), { creado: ts(), dia: fecha, premiado: false });
  if (omitir !== 'usuario') b.set(d.doc(`usuarios/${uid}`), { sitios: inc(1), sitioId: id, ...usuario }, { merge: true });
  if (omitir !== 'dia') b.set(d.doc(`usuarios/${uid}/sitiosDia/${fecha}`), { n: inc(1), sitioId: id }, { merge: true });
  return b.commit();
}

function voto(uid = 'B', valor = 'si', { id = ID, votoId = 'b'.repeat(20), omitir = '', extra = {} } = {}) {
  const d = db(uid);
  const b = d.batch();
  if (omitir !== 'publico') b.set(d.doc(`lugares/${id}/votos/${votoId}`), { voto: valor, creado: ts(), ...extra });
  if (omitir !== 'privado') b.set(d.doc(`usuarios/${uid}/votos/${id}`), { voto: valor, votoId, creado: ts() });
  if (omitir !== 'contador') b.update(d.doc(`lugares/${id}`), { [valor]: inc(1) });
  return b.commit();
}

function premio(uid = 'A', monedas = 25, xp = 30, marca = true) {
  const d = db(uid);
  const b = d.batch();
  b.set(d.doc(`usuarios/${uid}`), { monedas: inc(monedas), xp: inc(xp), recompensaColeccion: 'sitios', recompensaId: ID }, { merge: true });
  if (marca) b.update(d.doc(`usuarios/${uid}/sitios/${ID}`), { premiado: true });
  return b.commit();
}

// Un sitio de A ya creado (sin pasar por las reglas) con los contadores pedidos, para probar solo el premio.
async function sitioConContadores(extra) {
  await admin(`lugares/${ID}`, lugarAdmin(extra));
  await admin(`usuarios/A/sitios/${ID}`, { creado: new Date(0), dia: dia(), premiado: false });
  await admin('usuarios/A', { tipo: 'cliente', creado: new Date(0), aportes: 0, sitios: 1, sitioId: ID });
}

before(async () => {
  const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`);
  env = await initializeTestEnvironment({
    projectId: 'demo-pricemap',
    firestore: { host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8') },
  });
});
beforeEach(async () => {
  await env.clearFirestore();
  for (const uid of ['A', 'B', 'C', 'D']) {
    await admin(`usuarios/${uid}`, { tipo: uid === 'D' ? 'negocio' : 'cliente', creado: new Date(0), aportes: 0 });
  }
});
after(async () => env.cleanup());

test('cliente y negocio crean sin propiedad ni autor publico', async () => {
  await assertSucceeds(alta());
  await assertSucceeds(alta({ uid: 'D', id: 'alta-' + 'd'.repeat(20) }));
  const l = (await db('B').doc(`lugares/${ID}`).get()).data();
  assert.equal(l.confirmado, false);
  assert.equal(Object.keys(l).length, 10);
});

for (const omitir of ['lugar', 'copia', 'usuario', 'dia']) {
  test('lote incompleto ' + omitir, () => assertFails(alta({ omitir })));
}

for (const extra of [{ dueno: 'A' }, { email: 'a@b.es' }, { propiedad: 'A' }, { si: 1 }, { no: 1 }, { confirmado: true },
  { nombre: 'ab' }, { tipo: 'Otro' }, { plantilla: 'ocio' }, { lat: 40 }, { lon: -3 }, { creado: new Date(0) }]) {
  test('campos rechazados ' + JSON.stringify(extra), () => assertFails(alta({ extra })));
}

test('fiable nace confirmado obligatoriamente', async () => {
  await admin('usuarios/A', { tipo: 'cliente', aportes: 5 });
  await assertFails(alta());
  await assertSucceeds(alta({ extra: { confirmado: true } }));
  await assertFails(premio());
});

test('el confirmado se decide con los aportes de antes del lote, no con los de despues', async () => {
  // Con 4 aportes no es fiable: subir a 5 en el mismo lote no cambia lo que se exige (y el contador de aportes no
  // se puede tocar en un lote de alta).
  await admin('usuarios/A', { tipo: 'cliente', aportes: 4 });
  await assertFails(alta({ extra: { confirmado: true }, usuario: { aportes: 5 } }));
  await assertFails(alta({ usuario: { aportes: 5 } }));
  await assertSucceeds(alta());
});

test('sexto del dia y 51 total denegados', async () => {
  for (let i = 0; i < 5; i++) await assertSucceeds(alta({ id: 'alta-' + String(i).repeat(20) }));
  await assertFails(alta());
  await admin('usuarios/B', { tipo: 'cliente', sitios: 50 });
  await assertFails(alta({ uid: 'B' }));
});

test('dia UTC falso denegado', () => assertFails(alta({ fecha: '20000101' })));

test('usuario no puede resetear contadores', async () => {
  await alta();
  await assertFails(db().doc('usuarios/A').update({ sitios: 0 }));
  await assertFails(db().doc(`usuarios/A/sitiosDia/${dia()}`).update({ n: 0 }));
  await assertFails(db().doc(`usuarios/A/sitios/${ID}`).delete());
});

test('dos sitios no comparten un incremento', async () => {
  const d = db();
  const b = d.batch();
  const otro = 'alta-' + 'z'.repeat(20);
  for (const id of [ID, otro]) {
    b.set(d.doc(`lugares/${id}`), lugar());
    b.set(d.doc(`usuarios/A/sitios/${id}`), { creado: ts(), dia: dia(), premiado: false });
  }
  b.set(d.doc('usuarios/A'), { sitios: inc(1), sitioId: ID }, { merge: true });
  b.set(d.doc(`usuarios/A/sitiosDia/${dia()}`), { n: inc(1), sitioId: ID });
  await assertFails(b.commit());
});

test('voto unico, propio denegado y contador protegido', async () => {
  await alta();
  await assertFails(voto('A'));
  await assertSucceeds(voto());
  await assertFails(voto('B', 'no', { votoId: 'c'.repeat(20) }));
  await assertFails(db().doc(`lugares/${ID}`).update({ si: 10 }));
  await assertFails(db().doc(`usuarios/B/votos/${ID}`).delete());
});

test('un voto no de otra cuenta suma al contador no', async () => {
  await alta();
  await assertSucceeds(voto('B', 'no'));
  await assertSucceeds(voto('C', 'no', { votoId: 'c'.repeat(20) }));
  const l = (await db('D').doc(`lugares/${ID}`).get()).data();
  assert.equal(l.no, 2);
  assert.equal(l.si, 0);
});

for (const omitir of ['publico', 'privado', 'contador']) {
  test('voto incompleto ' + omitir, async () => {
    await alta();
    await assertFails(voto('B', 'si', { omitir }));
  });
}

test('voto sin autor y solo alta', async () => {
  await alta();
  await assertFails(voto('B', 'si', { extra: { uid: 'B' } }));
  await assertFails(voto('B', 'si', { id: 'bar-base' }));
});

test('premio exacto una vez despues de dos si', async () => {
  await alta();
  await assertFails(premio());
  await voto();
  await assertFails(premio());
  await voto('C', 'si', { votoId: 'c'.repeat(20) });
  await assertFails(premio('A', 26));
  await assertFails(premio('A', 25, 30, false));
  await assertSucceeds(premio());
  await assertFails(premio());
});

test('premio denegado si el lugar ya esta confirmado, aunque tenga dos si', async () => {
  await sitioConContadores({ confirmado: true, si: 2 });
  await assertFails(premio());
});

test('premio denegado si hay mas no que si y al menos tres no', async () => {
  await sitioConContadores({ si: 2, no: 3 });
  await assertFails(premio());
  await admin(`lugares/${ID}`, lugarAdmin({ si: 2, no: 4 }));
  await assertFails(premio());
});

test('premio permitido con dos si y pocos no', async () => {
  await sitioConContadores({ si: 2, no: 2 });
  await assertSucceeds(premio());
});

test('negocio tambien recibe premio', async () => {
  await alta({ uid: 'D' });
  await voto();
  await voto('C', 'si', { votoId: 'c'.repeat(20) });
  await assertSucceeds(premio('D'));
});

test('privacidad y borrado conserva lugar', async () => {
  await alta();
  await voto();
  await assertFails(db('B').doc(`usuarios/A/sitios/${ID}`).get());
  await assertFails(db().doc(`usuarios/B/votos/${ID}`).get());
  await db().doc('usuarios/A').delete();
  await assertSucceeds(db().doc(`usuarios/A/sitios/${ID}`).delete());
  await assertSucceeds(db().doc(`usuarios/A/sitiosDia/${dia()}`).delete());
  await assertFails(db().doc(`lugares/${ID}`).delete());
  await assertSucceeds(db('B').doc(`lugares/${ID}`).get());
});

test('los votos de una cuenta se borran con la cuenta, no antes', async () => {
  await alta();
  await voto();
  await assertFails(db('B').doc(`usuarios/B/votos/${ID}`).delete());
  await db('B').doc('usuarios/B').delete();
  await assertSucceeds(db('B').doc(`usuarios/B/votos/${ID}`).delete());
  // El voto publico (sin autor) y el contador se quedan
  const l = (await db('C').doc(`lugares/${ID}`).get()).data();
  assert.equal(l.si, 1);
});
