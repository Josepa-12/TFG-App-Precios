'use strict';
const { test, before, beforeEach, after } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default; require('firebase/compat/firestore');

// Historia 8.2a: alta de un local nuevo (lugares/<id>, propiedad pendiente, espejo y contador altas en un lote).
let env;
const ID = 'alta-' + 'a1b2c3d4e5f6g7h8i9j0';
const db = (uid = 'A') => env.authenticatedContext(uid).firestore();
const anon = () => env.unauthenticatedContext().firestore();
const ts = () => firebase.firestore.FieldValue.serverTimestamp();
const inc = () => firebase.firestore.FieldValue.increment(1);
const admin = (ruta, datos) => env.withSecurityRulesDisabled(c => datos === null ? c.firestore().doc(ruta).delete() : c.firestore().doc(ruta).set(datos));
const lugar = (extra = {}) => ({ nombre: 'Bar Pepe', tipo: 'Bar', plantilla: 'hosteleria', lat: 36.78, lon: -6.35, direccion: 'Calle Ancha 1',
  dueno: 'A', creado: ts(), ...extra });
async function lote({ datos = lugar(), id = ID, uid = 'A', contador = { altas: inc(), altaId: id }, propiedad = { uid, estado: 'pendiente', creado: ts() },
  espejo = { lugarId: id, email: 'pepe@bar.es', creado: ts() }, d = db(uid), sinPropiedad = false, sinEspejo = false } = {}) {
  const b = d.batch();
  b.set(d.doc(`lugares/${id}`), datos);
  if (!sinPropiedad) b.set(d.doc(`propiedad/${id}`), propiedad);
  if (!sinEspejo) b.set(d.doc(`usuarios/${uid}/locales/${id}`), espejo);
  if (contador) b.set(d.doc(`usuarios/${uid}`), contador, { merge: true });
  return b.commit();
}
before(async () => { const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`); env = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: { host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8') } }); });
beforeEach(async () => { await env.clearFirestore(); await admin('usuarios/A', { tipo: 'negocio', creado: new Date(0) }); await admin('usuarios/B', { tipo: 'negocio', creado: new Date(0) }); await admin('usuarios/C', { tipo: 'cliente', creado: new Date(0), monedas: 0, xp: 0, aportes: 0 }); });
after(async () => env.cleanup());

test('alta valida: lote completo permitido y legible con sesion', async () => {
  await assertSucceeds(lote());
  await assertSucceeds(db('C').doc(`lugares/${ID}`).get());
  await assertSucceeds(db('B').collection('lugares').get());
  await assertFails(anon().doc(`lugares/${ID}`).get());
  await assertFails(anon().collection('lugares').get());
  const p = (await db().doc(`propiedad/${ID}`).get()).data(); assert.equal(p.estado, 'pendiente');
  assert.equal((await db().doc('usuarios/A').get()).data().altas, 1);
});
test('tope: un segundo alta de la misma cuenta se deniega', async () => { await assertSucceeds(lote()); await assertFails(lote({ id: 'alta-' + 'b'.repeat(20) })); });
test('tope: otra cuenta puede dar de alta el suyo', async () => { await assertSucceeds(lote()); await assertSucceeds(lote({ uid: 'B', id: 'alta-' + 'b'.repeat(20), datos: lugar({ dueno: 'B' }) })); });
test('sin contador no hay alta, y el contador solo no pasa de 0 a 1 sin lugar... pero solo gasta su cupo', async () => {
  await assertFails(lote({ contador: null }));
  await assertSucceeds(db().doc('usuarios/A').set({ altas: inc(), altaId: ID }, { merge: true }));
  await assertFails(lote());
});
test('contador: no vale 2, ni bajarlo, ni borrarlo, ni acompanado de otro campo', async () => {
  await assertFails(db().doc('usuarios/A').set({ altas: 2, altaId: ID }, { merge: true }));
  await assertFails(db().doc('usuarios/A').set({ altas: 1 }, { merge: true }));
  await assertFails(db().doc('usuarios/A').set({ altas: 1, altaId: 'bar-cachon' }, { merge: true }));
  await assertSucceeds(db().doc('usuarios/A').set({ altas: 1, altaId: ID }, { merge: true }));
  await assertFails(db().doc('usuarios/A').set({ altas: 0, altaId: ID }, { merge: true }));
  await assertFails(db().doc('usuarios/A').update({ altas: firebase.firestore.FieldValue.delete() }));
  await admin('usuarios/B', { tipo: 'negocio', creado: new Date(0) });
  await assertFails(db('B').doc('usuarios/B').set({ altas: 1, altaId: ID, otro: 1 }, { merge: true }));
});
test('un cliente no sube altas ni crea lugares', async () => {
  await assertFails(db('C').doc('usuarios/C').set({ altas: 1, altaId: ID }, { merge: true }));
  await assertFails(lote({ uid: 'C', datos: lugar({ dueno: 'C' }) }));
});
test('creacion de usuario con altas denegada', async () => { await assertFails(db('Z').doc('usuarios/Z').set({ tipo: 'negocio', creado: ts(), altas: 1, altaId: ID })); });
test('anonimo no crea', async () => assertFails(anon().doc(`lugares/${ID}`).set(lugar())));
test('dueno distinto', async () => assertFails(lote({ datos: lugar({ dueno: 'B' }) })));
test('lugar suelto sin lote', async () => assertFails(db().doc(`lugares/${ID}`).set(lugar())));
test('sin propiedad o sin espejo', async () => { await assertFails(lote({ sinPropiedad: true })); await assertFails(lote({ sinEspejo: true })); });
test('propiedad verificada o de otro en el lote', async () => {
  await assertFails(lote({ propiedad: { uid: 'A', estado: 'verificada', creado: ts() } }));
  await assertFails(lote({ propiedad: { uid: 'B', estado: 'pendiente', creado: ts() } }));
});
for (const id of ['alta-corto', 'Alta-' + 'a'.repeat(20), 'alta:' + 'a'.repeat(20), 'bar-cachon', 'alta-' + 'a'.repeat(21)])
  test(`id invalido ${id}`, () => assertFails(lote({ id })));
const malos = [
  ['nombre corto', { nombre: 'Ba' }], ['nombre de espacios', { nombre: '   ab  ' }], ['nombre largo', { nombre: 'x'.repeat(61) }], ['nombre no texto', { nombre: 5 }],
  ['tipo fuera de lista', { tipo: 'Gasolinera' }], ['tipo con plantilla de otra', { tipo: 'Bar', plantilla: 'ocio' }], ['plantilla desconocida', { plantilla: 'otra' }],
  ['madrid', { lat: 40.41, lon: -3.70 }], ['lat fuera', { lat: 36.69 }], ['lon fuera', { lon: -6.2 }], ['lat texto', { lat: '36.78' }],
  ['direccion larga', { direccion: 'x'.repeat(201) }], ['direccion no texto', { direccion: 3 }],
  ['email en el lugar (va solo en el espejo)', { email: 'pepe@bar.es' }], ['creado falso', { creado: new Date(0) }], ['campo extra', { extra: true }]];
for (const [nombre, extra] of malos) test(`campos invalidos: ${nombre}`, () => assertFails(lote({ datos: lugar(extra) })));
for (const campo of ['nombre', 'tipo', 'plantilla', 'lat', 'lon', 'direccion', 'dueno', 'creado']) test(`falta ${campo}`, () => { const d = lugar(); delete d[campo]; return assertFails(lote({ datos: d })); });
test('tipos validos de cada plantilla', async () => {
  const casos = [['Barbería', 'servicio'], ['Taller', 'servicio'], ['Taberna', 'hosteleria'], ['Visita turística', 'ocio'], ['Pista de pádel', 'ocio']];
  for (const [tipo, plantilla] of casos) {
    await env.clearFirestore(); await admin('usuarios/A', { tipo: 'negocio', creado: new Date(0) });
    await assertSucceeds(lote({ datos: lugar({ tipo, plantilla }) }));
  }
});
test('limites de la zona', async () => {
  await assertSucceeds(lote({ datos: lugar({ lat: 36.70, lon: -6.46 }) }));
});
test('sin editar desde la app, ni lugares base', async () => {
  await assertSucceeds(lote());
  await assertFails(db().doc(`lugares/${ID}`).update({ nombre: 'Otro nombre' }));
  await assertFails(db().doc('lugares/bar-cachon').set(lugar()));
});

test('dos lugares en un lote con un solo contador: denegado', async () => {
  const d = db(), b = d.batch(), otro = 'alta-' + 'b'.repeat(20);
  for (const id of [ID, otro]) {
    b.set(d.doc(`lugares/${id}`), lugar());
    b.set(d.doc(`propiedad/${id}`), { uid: 'A', estado: 'pendiente', creado: ts() });
    b.set(d.doc(`usuarios/A/locales/${id}`), { lugarId: id, email: 'pepe@bar.es', creado: ts() });
  }
  b.set(d.doc('usuarios/A'), { altas: inc(), altaId: ID }, { merge: true });
  await assertFails(b.commit());
  assert.equal((await d.doc(`lugares/${ID}`).get()).exists, false);
});
test('altaId de otro lugar: denegado', () => assertFails(lote({ contador: { altas: inc(), altaId: 'alta-' + 'b'.repeat(20) } })));
test('espejo: correo obligatorio y valido en el alta', async () => {
  await assertFails(lote({ espejo: { lugarId: ID, creado: ts() } }));
  for (const email of ['pepe@', 'pe pe@bar.es', 'pepe@bar', 'a'.repeat(120) + '@b.es', 5]) { await assertFails(lote({ espejo: { lugarId: ID, email, creado: ts() } })); }
  await assertSucceeds(lote({ espejo: { lugarId: ID, email: 'Pepe@Bar.ES', creado: ts() } }));
});
test('espejo de una reclamacion (8.1b) sigue sin correo', async () => {
  await admin('propiedad/bar', { uid: 'A', estado: 'pendiente', creado: new Date(0) });
  await assertSucceeds(db().doc('usuarios/A/locales/bar').set({ lugarId: 'bar', creado: ts() }));
});
test('el espejo con correo lo lee solo su dueno', async () => {
  await assertSucceeds(lote());
  await assertSucceeds(db().doc(`usuarios/A/locales/${ID}`).get());
  await assertFails(db('B').doc(`usuarios/A/locales/${ID}`).get());
  await assertFails(db('C').doc(`usuarios/A/locales/${ID}`).get());
});
test('borrar con la cuenta: el dueno borra su lugar solo sin usuarios/<uid>', async () => {
  await assertSucceeds(lote());
  await assertFails(db().doc(`lugares/${ID}`).delete());          // con el documento de usuario aun vivo
  await assertFails(db('B').doc(`lugares/${ID}`).delete());
  await assertFails(anon().doc(`lugares/${ID}`).delete());
  await admin('usuarios/A', null);
  await assertFails(db('B').doc(`lugares/${ID}`).delete());        // otro, aunque ya no exista el usuario
  await assertFails(anon().doc(`lugares/${ID}`).delete());
  await assertSucceeds(db().doc(`lugares/${ID}`).delete());
});
