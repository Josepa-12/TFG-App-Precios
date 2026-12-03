'use strict';
const { test, before, beforeEach, after } = require('node:test');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default; require('firebase/compat/firestore');

// Historia 8.4: ofertas del negocio en lugares/<id>/ofertas/<20 [a-z0-9]>.
let env;
const db = (uid = 'A') => env.authenticatedContext(uid).firestore();
const anon = () => env.unauthenticatedContext().firestore();
const ts = () => firebase.firestore.FieldValue.serverTimestamp();
const admin = (ruta, datos) => env.withSecurityRulesDisabled(c => datos === null ? c.firestore().doc(ruta).delete() : c.firestore().doc(ruta).set(datos));
const ID = 'abcdefghij0123456789';
const RUTA = 'lugares/bar/ofertas/' + ID;
const dias = (n) => new Date(Date.now() + n * 86400000);
const oferta = (extra = {}) => ({ texto: '2x1 en cañas', fin: dias(5), creado: ts(), ...extra });
const crear = (d, datos = oferta(), ruta = RUTA) => d.doc(ruta).set(datos);

before(async () => { const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`); env = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: { host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8') } }); });
beforeEach(async () => {
  await env.clearFirestore();
  await admin('usuarios/A', { tipo: 'negocio' }); await admin('usuarios/B', { tipo: 'negocio' }); await admin('usuarios/C', { tipo: 'cliente' });
  await admin('propiedad/bar', { uid: 'A', estado: 'verificada', creado: new Date(0) });
  await admin('propiedad/otro', { uid: 'B', estado: 'pendiente', creado: new Date(0) });
});
after(async () => env.cleanup());

test('dueno verificado publica una oferta sin precio y con precio', async () => {
  await assertSucceeds(crear(db()));
  await assertSucceeds(crear(db(), oferta({ precioCent: 990 }), 'lugares/bar/ofertas/' + 'z'.repeat(20)));
});
test('lectura publica, tambien sin sesion', async () => {
  await assertSucceeds(crear(db()));
  await assertSucceeds(anon().doc(RUTA).get()); await assertSucceeds(db('C').collection('lugares/bar/ofertas').get());
});
test('otro negocio, cliente, anonimo, propiedad pendiente o sin propiedad: denegado', async () => {
  await assertFails(crear(db('B'))); await assertFails(crear(db('C'))); await assertFails(crear(anon()));
  await assertFails(crear(db('B'), oferta(), 'lugares/otro/ofertas/' + ID));
  await assertFails(crear(db(), oferta(), 'lugares/sinpropiedad/ofertas/' + ID));
});
for (const [nombre, extra] of [
  ['precio 0', { precioCent: 0 }], ['precio negativo', { precioCent: -500 }], ['precio decimal', { precioCent: 9.9 }], ['precio texto', { precioCent: '9' }],
  ['precio enorme', { precioCent: 10000001 }], ['precio null', { precioCent: null }],
  ['texto corto', { texto: 'abcd' }], ['texto de espacios', { texto: '       ' }], ['texto largo', { texto: 'x'.repeat(121) }], ['texto numero', { texto: 12345 }],
  ['fin pasado', { fin: dias(-1) }], ['fin a 92 dias', { fin: dias(92) }], ['fin texto', { fin: '2030-01-01' }],
  ['creado falso', { creado: new Date(0) }], ['campo extra', { extra: true }],
]) test(`rechaza ${nombre}`, () => assertFails(crear(db(), oferta(extra))));
test('precio 1 y 10.000.000 centimos valen; el limite exacto de 91 dias vale y un poco mas no', async () => {
  await assertSucceeds(crear(db(), oferta({ precioCent: 1 })));
  await assertSucceeds(crear(db(), oferta({ precioCent: 10000000 }), 'lugares/bar/ofertas/' + 'p'.repeat(20)));
  await assertSucceeds(crear(db(), oferta({ fin: dias(91) }), 'lugares/bar/ofertas/' + 'q'.repeat(20)));
  await assertFails(crear(db(), oferta({ fin: dias(91 + 1 / 12) }), 'lugares/bar/ofertas/' + 'r'.repeat(20)));
});
test('texto de 5 y de 120 caracteres valen; fin a 90 dias vale', async () => {
  await assertSucceeds(crear(db(), oferta({ texto: 'abcde' })));
  await assertSucceeds(crear(db(), oferta({ texto: 'x'.repeat(120), fin: dias(90) }), 'lugares/bar/ofertas/' + 'y'.repeat(20)));
});
test('rechaza un documento sin alguna clave', async () => { const d = oferta(); delete d.fin; await assertFails(crear(db(), d)); });
test('rechaza un id que no son 20 minusculas o digitos', async () => {
  await assertFails(crear(db(), oferta(), 'lugares/bar/ofertas/corto'));
  await assertFails(crear(db(), oferta(), 'lugares/bar/ofertas/' + 'A'.repeat(20)));
});
test('inmutable: ni el dueno la modifica; solo la borra el dueno verificado', async () => {
  await assertSucceeds(crear(db()));
  await assertFails(db().doc(RUTA).update({ texto: 'otra cosa distinta' }));
  await assertFails(db().doc(RUTA).set(oferta()));
  await assertFails(db('B').doc(RUTA).delete()); await assertFails(db('C').doc(RUTA).delete()); await assertFails(anon().doc(RUTA).delete());
  await assertSucceeds(db().doc(RUTA).delete());
});
test('un segundo aviso oferta_caducada del mismo usuario, oferta y dia se rechaza', async () => {
  await admin('usuarios/C', { tipo: 'cliente', aportes: 0 });
  const c = db('C'); const dia = new Date().toISOString().slice(0, 10).replace(/-/g, '');
  const aviso = { lugarId: 'bar', conceptoId: 'oferta-' + ID, tipo: 'oferta_caducada', peso: 1, creado: ts() };
  const lote = (idPublico) => { const b = c.batch();
    b.set(c.doc('lugares/bar/avisos/' + idPublico), aviso);
    b.set(c.doc(`usuarios/C/avisos/bar_oferta-${ID}_${dia}`), { ...aviso, avisoId: idPublico }); return b.commit(); };
  await assertSucceeds(lote('AAAAAAAAAAAAAAAAAAAA'));
  await assertFails(lote('BBBBBBBBBBBBBBBBBBBB'));
});
test('un aviso oferta_caducada con concepto oferta-<id> lo admiten las reglas de avisos', async () => {
  await admin('usuarios/C', { tipo: 'cliente', aportes: 0 });
  const ahora = ts();
  const aviso = { lugarId: 'bar', conceptoId: 'oferta-' + ID, tipo: 'oferta_caducada', peso: 1, creado: ahora };
  const dia = new Date().toISOString().slice(0, 10).replace(/-/g, '');
  const c = db('C'); const lote = c.batch();
  lote.set(c.doc('lugares/bar/avisos/' + 'AAAAAAAAAAAAAAAAAAAA'), aviso);
  lote.set(c.doc(`usuarios/C/avisos/bar_oferta-${ID}_${dia}`), { ...aviso, avisoId: 'AAAAAAAAAAAAAAAAAAAA' });
  await assertSucceeds(lote.commit());
});
