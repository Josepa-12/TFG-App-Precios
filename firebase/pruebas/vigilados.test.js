'use strict';
const { test, before, beforeEach, after } = require('node:test');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default; require('firebase/compat/firestore');

// Historia 7.3: lugares vigilados («Avísame si cambia»), solo del dueño cliente, campos exactos, huella acotada.
let env, now;
const db = (uid = 'A') => env.authenticatedContext(uid).firestore();
const ts = () => firebase.firestore.FieldValue.serverTimestamp();
const vigilado = (extra = {}) => ({ lugarId: 'bar', huella: 'cafe=0:150', nombre: 'Bar Pepe', creado: ts(), ...extra });
const ruta = (uid = 'A', id = 'bar') => `usuarios/${uid}/vigilados/${id}`;
const usuario = (uid, datos) => env.withSecurityRulesDisabled(c => c.firestore().doc(`usuarios/${uid}`).set({ creado: new Date(now), ...datos }));
const sembrar = (uid = 'A', id = 'bar', datos = vigilado({ creado: new Date(now) })) =>
  env.withSecurityRulesDisabled(c => c.firestore().doc(ruta(uid, id)).set({ ...datos, lugarId: id }));

before(async () => { const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`); env = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: { host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8') } }); });
beforeEach(async () => { now = Date.now(); await env.clearFirestore(); await usuario('A', { tipo: 'cliente', aportes: 0 }); });
after(async () => env.cleanup());

test('crear un vigilado válido: permitido', async () => assertSucceeds(db().doc(ruta()).set(vigilado())));
test('crear con huella vacía (sin precio): permitido', async () => assertSucceeds(db().doc(ruta()).set(vigilado({ huella: '' }))));
test('crear con huella de 2000 caracteres: permitido', async () => assertSucceeds(db().doc(ruta()).set(vigilado({ huella: 'a'.repeat(2000) }))));
test('crear con huella de 2001 caracteres: denegado', async () => assertFails(db().doc(ruta()).set(vigilado({ huella: 'a'.repeat(2001) }))));
test('huella que no es texto: denegado', async () => assertFails(db().doc(ruta()).set(vigilado({ huella: 5 }))));
test('nombre que no es texto: denegado', async () => assertFails(db().doc(ruta()).set(vigilado({ nombre: 5 }))));
test('nombre de más de 200: denegado', async () => assertFails(db().doc(ruta()).set(vigilado({ nombre: 'n'.repeat(201) }))));
test('lugarId distinto del id del documento: denegado', async () => assertFails(db().doc(ruta()).set(vigilado({ lugarId: 'otro' }))));
test('id con mayúsculas: denegado', async () => assertFails(db().doc(ruta('A', 'Bar')).set(vigilado({ lugarId: 'Bar' }))));
test('campo de más: denegado', async () => assertFails(db().doc(ruta()).set(vigilado({ extra: 1 }))));
test('sin huella: denegado', async () => { const { huella, ...sin } = vigilado(); await assertFails(db().doc(ruta()).set(sin)); });
test('sin nombre: denegado', async () => { const { nombre, ...sin } = vigilado(); await assertFails(db().doc(ruta()).set(sin)); });
test('sin creado: denegado', async () => { const { creado, ...sin } = vigilado(); await assertFails(db().doc(ruta()).set(sin)); });
test('creado distinto de la hora del servidor: denegado', async () => assertFails(db().doc(ruta()).set(vigilado({ creado: new Date(now - 86400000) }))));
test('usuario negocio: denegado', async () => { await usuario('A', { tipo: 'negocio' }); await assertFails(db().doc(ruta()).set(vigilado())); });
test('usuario sin documento: denegado', async () => { await env.withSecurityRulesDisabled(c => c.firestore().doc('usuarios/A').delete()); await assertFails(db().doc(ruta()).set(vigilado())); });
test('sin sesión: denegado', async () => assertFails(env.unauthenticatedContext().firestore().doc(ruta()).set(vigilado())));
test('crear en la colección de otro: denegado', async () => { await usuario('B', { tipo: 'cliente' }); await assertFails(db('B').doc(ruta('A')).set(vigilado())); });

test('el dueño lee el suyo', async () => { await sembrar(); await assertSucceeds(db().doc(ruta()).get()); });
test('el dueño lista los suyos', async () => { await sembrar(); await assertSucceeds(db().collection('usuarios/A/vigilados').get()); });
test('otro usuario no lee', async () => { await sembrar(); await usuario('B', { tipo: 'cliente' }); await assertFails(db('B').doc(ruta('A')).get()); });
test('sin sesión no lee', async () => { await sembrar(); await assertFails(env.unauthenticatedContext().firestore().doc(ruta()).get()); });

test('poner al día la huella (merge): permitido', async () => { await sembrar(); await assertSucceeds(db().doc(ruta()).set({ huella: 'cafe=0:200' }, { merge: true })); });
test('poner la huella vacía: permitido', async () => { await sembrar(); await assertSucceeds(db().doc(ruta()).set({ huella: '' }, { merge: true })); });
test('huella de 2001 al actualizar: denegado', async () => { await sembrar(); await assertFails(db().doc(ruta()).set({ huella: 'a'.repeat(2001) }, { merge: true })); });
test('cambiar el nombre al actualizar: denegado', async () => { await sembrar(); await assertFails(db().doc(ruta()).set({ huella: 'x', nombre: 'Otro' }, { merge: true })); });
test('cambiar creado al actualizar: denegado', async () => { await sembrar(); await assertFails(db().doc(ruta()).set({ creado: ts() }, { merge: true })); });
test('cambiar lugarId al actualizar: denegado', async () => { await sembrar(); await assertFails(db().doc(ruta()).set({ lugarId: 'otro' }, { merge: true })); });
test('añadir un campo al actualizar: denegado', async () => { await sembrar(); await assertFails(db().doc(ruta()).set({ extra: 1 }, { merge: true })); });
test('actualizar uno que ya no existe (se crearía solo con la huella): denegado', async () => assertFails(db().doc(ruta()).set({ huella: 'x' }, { merge: true })));
test('otro usuario no actualiza', async () => { await sembrar(); await usuario('B', { tipo: 'cliente' }); await assertFails(db('B').doc(ruta('A')).set({ huella: 'x' }, { merge: true })); });
test('negocio no actualiza', async () => { await sembrar(); await usuario('A', { tipo: 'negocio' }); await assertFails(db().doc(ruta()).set({ huella: 'x' }, { merge: true })); });

test('el dueño borra el suyo (desactivar)', async () => { await sembrar(); await assertSucceeds(db().doc(ruta()).delete()); });
test('el dueño borra el suyo aunque ya no tenga documento de usuario (borrar la cuenta)', async () => {
  await sembrar(); await env.withSecurityRulesDisabled(c => c.firestore().doc('usuarios/A').delete());
  await assertSucceeds(db().doc(ruta()).delete());
});
test('otro usuario no borra', async () => { await sembrar(); await usuario('B', { tipo: 'cliente' }); await assertFails(db('B').doc(ruta('A')).delete()); });
test('sin sesión no borra', async () => { await sembrar(); await assertFails(env.unauthenticatedContext().firestore().doc(ruta()).delete()); });
