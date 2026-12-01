'use strict';
const { test, before, beforeEach, after } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default; require('firebase/compat/firestore');
let env, now, visitId; const id = 'Val12345678901234567';
const db = () => env.authenticatedContext('A').firestore();
const visit = () => ({ lugarId: 'bar', creado: new Date(now - 60000), aporteHecho: true, estado: 'respondida', aporteId: 'Apo12345678901234567' });
const rating = (extra = {}) => ({ lugarId: 'bar', criterios: { calidad: 4 }, creado: firebase.firestore.FieldValue.serverTimestamp(), ...extra });
before(async () => { const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`); env = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: { host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8') } }); });
beforeEach(async () => { now = Date.now(); visitId = `bar_${new Date(now).toISOString().slice(0,10).replaceAll('-', '')}`; await env.clearFirestore(); await env.withSecurityRulesDisabled(c => c.firestore().doc('usuarios/A').set({ tipo: 'cliente', creado: new Date(now) })); await env.withSecurityRulesDisabled(c => c.firestore().doc(`usuarios/A/visitas/${visitId}`).set(visit())); });
after(async () => env.cleanup());
function lote(datos = rating(), uid = 'A', idValor = id, d = db()) { const b = d.batch(); b.set(d.doc(`lugares/${datos.lugarId}/valoraciones/${idValor}`), datos); b.set(d.doc(`usuarios/${uid}/valoraciones/${idValor}`), { ...datos, visitaId: visitId }); b.update(d.doc(`usuarios/${uid}/visitas/${visitId}`), { valoracionId: idValor }); return b.commit(); }
test('valoración válida enlazada a visita aportada: permitida', async () => assertSucceeds(lote()));
test('valor fuera de 1..5: denegada', async () => assertFails(lote(rating({ criterios: { calidad: 6 } }))));
test('valor cero: denegada', async () => assertFails(lote(rating({ criterios: { calidad: 0 } }))));
test('cuatro criterios: denegada', async () => assertFails(lote(rating({ criterios: { calidad: 1, servicio: 2, ambiente: 3, atencion: 4 } }))));
test('segunda valoración de la visita: denegada', async () => { await assertSucceeds(lote()); await assertFails(lote(rating(), 'A', 'Otr12345678901234567')); });
test('valoración sin aporte: denegada', async () => { await env.withSecurityRulesDisabled(c => c.firestore().doc(`usuarios/A/visitas/${visitId}`).set({ ...visit(), aporteHecho: false })); await assertFails(lote()); });
test('visita creada hace 8 días: denegada', async () => { await env.withSecurityRulesDisabled(c => c.firestore().doc(`usuarios/A/visitas/${visitId}`).set({ ...visit(), creado: new Date(now - 8 * 86400000) })); await assertFails(lote()); });
test('documento público con autor: denegado', async () => { const d = db(), b = d.batch(); const datos = rating({ autor: 'A' }); b.set(d.doc(`lugares/bar/valoraciones/${id}`), datos); b.set(d.doc(`usuarios/A/valoraciones/${id}`), { ...datos, visitaId: visitId }); b.update(d.doc(`usuarios/A/visitas/${visitId}`), { valoracionId: id }); await assertFails(b.commit()); });

test('otro lugar con visita de bar: denegada', async () => assertFails(lote(rating({ lugarId: 'otro' }))));
test('usuario negocio: denegada', async () => {
  await env.withSecurityRulesDisabled(c => c.firestore().doc('usuarios/A').update({ tipo: 'negocio' }));
  await assertFails(lote());
});
test('otro usuario escribe las rutas de A: denegada', async () => {
  await env.withSecurityRulesDisabled(c => c.firestore().doc('usuarios/B').set({ tipo: 'cliente', creado: new Date(now) }));
  await assertFails(lote(rating(), 'A', id, env.authenticatedContext('B').firestore()));
});
test('solo documento publico: denegado', async () => assertFails(db().doc(`lugares/bar/valoraciones/${id}`).set(rating())));
test('solo copia privada: denegada', async () => assertFails(db().doc(`usuarios/A/valoraciones/${id}`).set({ ...rating(), visitaId: visitId })));
test('solo actualizar visita: denegado', async () => assertFails(db().doc(`usuarios/A/visitas/${visitId}`).update({ valoracionId: id })));
test('visita con valoracionId previo: denegada', async () => {
  await env.withSecurityRulesDisabled(c => c.firestore().doc(`usuarios/A/visitas/${visitId}`).update({ valoracionId: 'Otr12345678901234567' }));
  await assertFails(lote());
});
test('valor decimal: denegada', async () => assertFails(lote(rating({ criterios: { calidad: 4.5 } }))));
test('clave fuera de lista: denegada', async () => assertFails(lote(rating({ criterios: { desconocido: 4 } }))));
test('borrar copia privada requiere haber borrado el usuario', async () => {
  await assertSucceeds(lote());
  await assertFails(db().doc(`usuarios/A/valoraciones/${id}`).delete());
  await assertSucceeds(db().doc('usuarios/A').delete());
  await assertSucceeds(db().doc(`usuarios/A/valoraciones/${id}`).delete());
});
