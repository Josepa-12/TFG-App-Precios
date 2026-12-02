'use strict';
const { test, before, beforeEach, after } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default; require('firebase/compat/firestore');
let env;
const db = (uid = 'A', token = { email: 'Info@Local.es', email_verified: true }) => env.authenticatedContext(uid, token).firestore();
const anon = () => env.unauthenticatedContext().firestore();
const ts = () => firebase.firestore.FieldValue.serverTimestamp();
const datos = (extra = {}) => ({ uid: 'A', estado: 'verificada', creado: ts(), ...extra });
const admin = (ruta, datos) => env.withSecurityRulesDisabled(c => datos === null ? c.firestore().doc(ruta).delete() : c.firestore().doc(ruta).set(datos));
const pendiente = () => admin('propiedad/bar', datos({ estado: 'pendiente', creado: new Date(0) }));
before(async () => { const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`); env = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: { host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '../firestore.rules'), 'utf8') } }); });
beforeEach(async () => { await env.clearFirestore(); await admin('usuarios/A', { tipo: 'negocio' }); await admin('usuarios/B', { tipo: 'negocio' }); await admin('contactosLugares/bar', { email: 'info@local.es' }); });
after(async () => env.cleanup());
test('contacto con mayusculas: verificada permitida', async () => { await admin('contactosLugares/bar', { email: 'Info@Local.es' }); await assertSucceeds(db('A', { email: 'info@local.es', email_verified: true }).doc('propiedad/bar').set(datos())); });
test('contacto sin email: verificada denegada, pendiente permitida', async () => { await admin('contactosLugares/bar', {}); await assertFails(db().doc('propiedad/bar').set(datos())); await assertSucceeds(db().doc('propiedad/bar').set(datos({ estado: 'pendiente' }))); });
for (const token of [{ email: 123, email_verified: true }, { email: 'info@local.es', email_verified: 'true' }]) test(`verificada rechaza tipos de token ${JSON.stringify(token)}`, () => assertFails(db('A', token).doc('propiedad/bar').set(datos())));
for (const email of ['info@local.es', 'Info@Local.es']) test(`verificada con ${email}`, () => assertSucceeds(db('A', { email, email_verified: true }).doc('propiedad/bar').set(datos())));
for (const token of [{ email: 'otro@local.es', email_verified: true }, { email: 'info@local.es', email_verified: false }, {}, { email_verified: true }]) {
  test(`verificada rechaza token ${JSON.stringify(token)}`, () => assertFails(db('A', token).doc('propiedad/bar').set(datos())));
  test(`pendiente admite token ${JSON.stringify(token)}`, () => assertSucceeds(db('A', token).doc('propiedad/bar').set(datos({ estado: 'pendiente' }))));
  test(`promocion rechaza token ${JSON.stringify(token)}`, async () => { await pendiente(); await assertFails(db('A', token).doc('propiedad/bar').update({ estado: 'verificada' })); });
}
test('sin contacto: verificada no, pendiente si, promocion no', async () => { await admin('contactosLugares/bar', null); await assertFails(db().doc('propiedad/bar').set(datos())); await assertSucceeds(db().doc('propiedad/bar').set(datos({ estado: 'pendiente' }))); await assertFails(db().doc('propiedad/bar').update({ estado: 'verificada' })); });
for (const tipo of ['cliente', null, 'sin-documento']) for (const estado of ['pendiente', 'verificada']) test(`${tipo} no crea ${estado}`, async () => { await admin('usuarios/A', tipo === 'sin-documento' ? null : tipo ? { tipo } : {}); await assertFails(db().doc('propiedad/bar').set(datos({ estado }))); });
for (const estado of ['pendiente', 'verificada']) test(`anonimo no crea ${estado}`, () => assertFails(anon().doc('propiedad/bar').set(datos({ estado }))));
for (const extra of [{ uid: 'B' }, { estado: 'otra' }, { creado: new Date(0) }, { extra: true }, { uid: 3 }]) test(`campos invalidos ${JSON.stringify(extra)}`, () => assertFails(db().doc('propiedad/bar').set(datos(extra))));
for (const campo of ['uid', 'estado', 'creado']) test(`falta ${campo}`, async () => { const d = datos(); delete d[campo]; await assertFails(db().doc('propiedad/bar').set(d)); });
for (const id of ['Bar', 'a'.repeat(61), 'osm:node:1']) test(`id invalido ${id}`, () => assertFails(db().doc(`propiedad/${id}`).set(datos())));
test('otro no reemplaza una reclamacion pendiente o verificada', async () => { for (const estado of ['pendiente', 'verificada']) { await admin('propiedad/bar', datos({ estado, creado: new Date(0) })); for (const nuevo of ['pendiente', 'verificada']) await assertFails(db('B').doc('propiedad/bar').set(datos({ uid: 'B', estado: nuevo }))); } });
test('promocion conserva uid y creado', async () => { await pendiente(); await assertSucceeds(db().doc('propiedad/bar').update({ estado: 'verificada' })); const d = (await db().doc('propiedad/bar').get()).data(); assert.equal(d.uid, 'A'); assert.equal(d.creado.toMillis(), 0); await assertFails(db().doc('propiedad/bar').update({ estado: 'pendiente' })); await assertFails(db().doc('propiedad/bar').update({ estado: 'verificada' })); });
for (const cambio of [{ creado: ts() }, { uid: 'B' }, { extra: true }]) test(`promocion no cambia ${Object.keys(cambio)}`, async () => { await pendiente(); await assertFails(db().doc('propiedad/bar').update({ estado: 'verificada', ...cambio })); });
test('otro, anonimo o cliente no promociona', async () => { await pendiente(); await assertFails(db('B').doc('propiedad/bar').update({ estado: 'verificada' })); await assertFails(anon().doc('propiedad/bar').update({ estado: 'verificada' })); await admin('usuarios/A', { tipo: 'cliente' }); await assertFails(db().doc('propiedad/bar').update({ estado: 'verificada' })); });
for (const coleccion of ['contactosLugares', 'propiedad']) test(`${coleccion}: get con sesion, sin list ni subcolecciones`, async () => { await pendiente(); await assertSucceeds(db('B').doc(`${coleccion}/bar`).get()); await assertSucceeds(db().doc(`${coleccion}/ausente`).get()); await assertFails(anon().doc(`${coleccion}/bar`).get()); await assertFails(db().collection(coleccion).get()); await assertFails(anon().collection(coleccion).get()); await assertFails(db().doc(`${coleccion}/bar/extra/doc`).set({})); });
test('contactos: ninguna escritura de app', async () => { for (const cliente of [db(), anon()]) { await assertFails(cliente.doc('contactosLugares/nuevo').set({ email: 'a@b.es' })); await assertFails(cliente.doc('contactosLugares/bar').update({ email: 'a@b.es' })); await assertFails(cliente.doc('contactosLugares/bar').delete()); } });
for (const estado of ['pendiente', 'verificada']) test(`borrar ${estado}: solo dueno, incluso sin perfil`, async () => { await admin('propiedad/bar', datos({ estado, creado: new Date(0) })); await assertFails(db('B').doc('propiedad/bar').delete()); await assertFails(anon().doc('propiedad/bar').delete()); await admin('usuarios/A', null); await assertSucceeds(db().doc('propiedad/bar').delete()); });

const espejo = (extra = {}) => ({ lugarId: 'bar', creado: ts(), ...extra });
test('locales: lote crea propiedad y espejo', async () => {
  const d = db(), b = d.batch(); b.set(d.doc('propiedad/bar'), datos()); b.set(d.doc('usuarios/A/locales/bar'), espejo());
  await assertSucceeds(b.commit()); await assertSucceeds(d.collection('usuarios/A/locales').get());
  await assertFails(db('B').collection('usuarios/A/locales').get()); await assertFails(anon().doc('usuarios/A/locales/bar').get());
  await assertFails(d.doc('usuarios/A/locales/bar').update({ creado: ts() }));
  await assertFails(db('B').doc('usuarios/A/locales/bar').delete());
  await admin('usuarios/A', null); await assertSucceeds(d.doc('usuarios/A/locales/bar').delete());
});
test('locales: sin propiedad, ajena, otro uid o cliente no crea', async () => {
  await assertFails(db().doc('usuarios/A/locales/bar').set(espejo()));
  await admin('propiedad/bar', datos({ uid: 'B', creado: new Date(0) }));
  await assertFails(db().doc('usuarios/A/locales/bar').set(espejo()));
  await assertFails(db().doc('usuarios/B/locales/bar').set(espejo()));
  await admin('propiedad/bar', datos({ creado: new Date(0) })); await admin('usuarios/A', { tipo: 'cliente' });
  await assertFails(db().doc('usuarios/A/locales/bar').set(espejo()));
});
for (const extra of [{ lugarId: 'otro' }, { creado: new Date(0) }, { extra: true }]) test(`locales: campos invalidos ${JSON.stringify(extra)}`, async () => {
  await pendiente(); await assertFails(db().doc('usuarios/A/locales/bar').set(espejo(extra)));
});
for (const campo of ['lugarId', 'creado']) test(`locales: falta ${campo}`, async () => {
  await pendiente(); const d = espejo(); delete d[campo]; await assertFails(db().doc('usuarios/A/locales/bar').set(d));
});
test('locales: lote denegado no deja propiedad', async () => {
  const d = db(), b = d.batch(); b.set(d.doc('propiedad/bar'), datos()); b.set(d.doc('usuarios/B/locales/bar'), espejo());
  await assertFails(b.commit()); assert.equal((await d.doc('propiedad/bar').get()).exists, false);
});
