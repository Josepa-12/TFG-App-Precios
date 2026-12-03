'use strict';
const { test, before, beforeEach, after } = require('node:test');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default; require('firebase/compat/firestore');

// Historia 9.1: plan de tarde en usuarios/<uid>.plan, solo de un cliente, con la forma exacta y sin bucles.
let env, now;
const db = (uid = 'A') => env.authenticatedContext(uid).firestore();
const ruta = (uid = 'A') => `usuarios/${uid}`;
const usuario = (uid, datos) => env.withSecurityRulesDisabled(c => c.firestore().doc(`usuarios/${uid}`).set({ creado: new Date(now), ...datos }));
const lugar = (id = 'bar-pepe', conceptos = []) => ({ lugarId: id, conceptos });
const punto = (extra = {}) => ({ id: 'aB3dE6gH9jK2mN5pQ8sT', nombre: 'Plaza', lat: 36.78, lon: -6.35, direccion: 'Calle Ancha 1', ...extra });
const plan = (paradas = [lugar()], personas = 2) => ({ personas, paradas });
const guardar = (p, uid = 'A') => db(uid).doc(ruta(uid)).set({ plan: p }, { merge: true });
const varias = n => Array.from({ length: n }, (_, i) => lugar(`bar-${i}`));

before(async () => { const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`); env = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: { host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8') } }); });
beforeEach(async () => { now = Date.now(); await env.clearFirestore(); await usuario('A', { tipo: 'cliente', monedas: 0, xp: 0, aportes: 0 }); await usuario('N', { tipo: 'negocio' }); });
after(async () => env.cleanup());

test('plan con un lugar: permitido', async () => assertSucceeds(guardar(plan())));
test('plan vacío (personas 1, sin paradas): permitido', async () => assertSucceeds(guardar(plan([], 1))));
test('lugar con conceptos: permitido', async () => assertSucceeds(guardar(plan([lugar('bar-pepe', ['menu', 'cafe@grande'])]))));
test('punto con dirección: permitido', async () => assertSucceeds(guardar(plan([punto()]))));
test('punto sin dirección: permitido', async () => { const { direccion, ...sin } = punto(); await assertSucceeds(guardar(plan([sin]))); });
test('lugares y puntos mezclados: permitido', async () => assertSucceeds(guardar(plan([lugar(), punto(), lugar('otro')]))));
test('ocho paradas: permitido', async () => assertSucceeds(guardar(plan(varias(8)))));
test('nueve paradas: denegado', async () => assertFails(guardar(plan(varias(9)))));
test('personas 1 y 20: permitido', async () => { await assertSucceeds(guardar(plan([], 1))); await assertSucceeds(guardar(plan([], 20))); });
test('personas 0: denegado', async () => assertFails(guardar(plan([], 0))));
test('personas 21: denegado', async () => assertFails(guardar(plan([], 21))));
test('personas decimal: denegado', async () => assertFails(guardar(plan([], 2.5))));
test('personas texto: denegado', async () => assertFails(guardar(plan([], '2'))));
test('sin personas: denegado', async () => assertFails(guardar({ paradas: [] })));
test('sin paradas: denegado', async () => assertFails(guardar({ personas: 2 })));
test('clave de más en el plan: denegado', async () => assertFails(guardar({ ...plan(), extra: 1 })));
test('plan que no es un mapa: denegado', async () => assertFails(guardar('plan')));
test('paradas que no es lista: denegado', async () => assertFails(guardar({ personas: 1, paradas: {} })));
test('parada que no es mapa (en la octava posición): denegado', async () => assertFails(guardar(plan([...varias(7), 'x']))));
test('parada mala en la última posición: denegado', async () => assertFails(guardar(plan([...varias(7), { lugarId: 'a' }]))));
test('lugar sin conceptos: denegado', async () => assertFails(guardar(plan([{ lugarId: 'bar' }]))));
test('lugar con id con mayúsculas: denegado', async () => assertFails(guardar(plan([lugar('Bar')]))));
test('lugar con clave de más: denegado', async () => assertFails(guardar(plan([{ ...lugar(), nombre: 'x' }]))));
test('diez conceptos: permitido', async () => assertSucceeds(guardar(plan([lugar('bar', Array.from({ length: 10 }, (_, i) => `c${i}`))]))));
test('once conceptos: denegado', async () => assertFails(guardar(plan([lugar('bar', Array.from({ length: 11 }, (_, i) => `c${i}`))]))));
test('concepto que no es texto: denegado', async () => assertFails(guardar(plan([lugar('bar', [5])]))));
test('concepto vacío: denegado', async () => assertFails(guardar(plan([lugar('bar', [''])]))));
test('concepto de 81 letras: denegado', async () => assertFails(guardar(plan([lugar('bar', ['c'.repeat(81)])]))));
test('punto con id de 19: denegado', async () => assertFails(guardar(plan([punto({ id: 'aB3dE6gH9jK2mN5pQ8s' })]))));
test('punto con id con guion: denegado', async () => assertFails(guardar(plan([punto({ id: 'aB3dE6gH9jK2mN5pQ8s-' })]))));
test('punto con nombre vacío: denegado', async () => assertFails(guardar(plan([punto({ nombre: '' })]))));
test('punto con nombre de 40: permitido', async () => assertSucceeds(guardar(plan([punto({ nombre: 'n'.repeat(40) })]))));
test('punto con nombre de 41: denegado', async () => assertFails(guardar(plan([punto({ nombre: 'n'.repeat(41) })]))));
test('punto con latitud fuera: denegado', async () => assertFails(guardar(plan([punto({ lat: 91 })]))));
test('punto con longitud fuera: denegado', async () => assertFails(guardar(plan([punto({ lon: -181 })]))));
test('punto con latitud texto: denegado', async () => assertFails(guardar(plan([punto({ lat: '36' })]))));
test('punto con dirección de 201: denegado', async () => assertFails(guardar(plan([punto({ direccion: 'd'.repeat(201) })]))));
test('punto con clave de más: denegado', async () => assertFails(guardar(plan([punto({ conceptos: [] })]))));
test('punto sin latitud: denegado', async () => { const { lat, ...sin } = punto(); await assertFails(guardar(plan([sin]))); });

test('un negocio no puede guardar plan', async () => assertFails(guardar(plan(), 'N')));
test('sin documento de usuario: denegado', async () => { await env.withSecurityRulesDisabled(c => c.firestore().doc('usuarios/A').delete()); await assertFails(guardar(plan())); });
test('sin sesión: denegado', async () => assertFails(env.unauthenticatedContext().firestore().doc(ruta()).set({ plan: plan() }, { merge: true })));
test('plan en el documento de otro: denegado', async () => { await usuario('B', { tipo: 'cliente' }); await assertFails(db('B').doc(ruta('A')).set({ plan: plan() }, { merge: true })); });
test('cambiar el plan junto con las monedas: denegado', async () => assertFails(db().doc(ruta()).set({ plan: plan(), monedas: 500 }, { merge: true })));
test('crear el documento con plan: denegado', async () => {
  await assertFails(db('C').doc(ruta('C')).set({ tipo: 'cliente', creado: firebase.firestore.FieldValue.serverTimestamp(), monedas: 0, xp: 0, aportes: 0, plan: plan() }));
});
test('crear el documento de un negocio con plan: denegado', async () => {
  await assertFails(db('M').doc(ruta('M')).set({ tipo: 'negocio', creado: firebase.firestore.FieldValue.serverTimestamp(), plan: plan() }));
});
test('actualizar otro campo del usuario con un plan ya guardado: permitido', async () => {
  await env.withSecurityRulesDisabled(c => c.firestore().doc(ruta()).set({ plan: plan() }, { merge: true }));
  await assertSucceeds(db().doc(ruta()).set({ ajustes: { tema: 'oscuro' } }, { merge: true }));
});
test('el dueño lee su plan', async () => { await guardar(plan()); await assertSucceeds(db().doc(ruta()).get()); });
