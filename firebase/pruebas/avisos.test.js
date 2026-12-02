'use strict';
const { test, before, beforeEach, after } = require('node:test');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default; require('firebase/compat/firestore');

// Historia 7.1: avisos de precio anónimos (público + copia privada en un lote, peso deducido de los aportes).
let env, now, hoy; const id = 'Avi12345678901234567';
const db = (uid = 'A') => env.authenticatedContext(uid).firestore();
const ts = () => firebase.firestore.FieldValue.serverTimestamp();
const aviso = (extra = {}) => ({ lugarId: 'bar', conceptoId: 'cafe', tipo: 'precio_cambiado', peso: 1, creado: ts(), ...extra });
const copiaId = (d) => `${d.lugarId}_${d.conceptoId}_${hoy}`;
function lote({ datos = aviso(), publico = datos, privado = { ...datos, avisoId: id }, uid = 'A', idPublico = id, idCopia = copiaId(datos), d = db(uid) } = {}) {
  const b = d.batch();
  b.set(d.doc(`lugares/${publico.lugarId}/avisos/${idPublico}`), publico);
  b.set(d.doc(`usuarios/${uid}/avisos/${idCopia}`), privado);
  return b.commit();
}
const usuario = (uid, datos) => env.withSecurityRulesDisabled(c => c.firestore().doc(`usuarios/${uid}`).set({ creado: new Date(now), ...datos }));

before(async () => { const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`); env = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: { host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8') } }); });
beforeEach(async () => { now = Date.now(); hoy = new Date(now).toISOString().slice(0, 10).replaceAll('-', ''); await env.clearFirestore(); await usuario('A', { tipo: 'cliente', aportes: 0 }); });
after(async () => env.cleanup());

test('aviso válido de un cliente Nueva (peso 1): permitido', async () => assertSucceeds(lote()));
test('cliente sin campo aportes (peso 1): permitido', async () => { await usuario('A', { tipo: 'cliente' }); await assertSucceeds(lote()); });
test('Fiable con 5 aportes, peso 1.5: permitido', async () => { await usuario('A', { tipo: 'cliente', aportes: 5 }); await assertSucceeds(lote({ datos: aviso({ peso: 1.5 }) })); });
test('Fiable con 19 aportes, peso 1.5: permitido', async () => { await usuario('A', { tipo: 'cliente', aportes: 19 }); await assertSucceeds(lote({ datos: aviso({ peso: 1.5 }) })); });
test('Experta con 20 aportes, peso 2: permitido', async () => { await usuario('A', { tipo: 'cliente', aportes: 20 }); await assertSucceeds(lote({ datos: aviso({ peso: 2 }) })); });
test('Nueva con peso 2: denegado', async () => assertFails(lote({ datos: aviso({ peso: 2 }) })));
test('Nueva con peso 1.5: denegado', async () => assertFails(lote({ datos: aviso({ peso: 1.5 }) })));
test('Fiable con peso 1: denegado', async () => { await usuario('A', { tipo: 'cliente', aportes: 5 }); await assertFails(lote()); });
test('Fiable con peso 2: denegado', async () => { await usuario('A', { tipo: 'cliente', aportes: 19 }); await assertFails(lote({ datos: aviso({ peso: 2 }) })); });
test('Experta con peso 1.5: denegado', async () => { await usuario('A', { tipo: 'cliente', aportes: 20 }); await assertFails(lote({ datos: aviso({ peso: 1.5 }) })); });
test('peso de texto: denegado', async () => assertFails(lote({ datos: aviso({ peso: '1' }) })));
test('negocio cerrado: concepto *: permitido', async () => assertSucceeds(lote({ datos: aviso({ tipo: 'cerrado', conceptoId: '*' }) })));
test('cerrado con un concepto: denegado', async () => assertFails(lote({ datos: aviso({ tipo: 'cerrado' }) })));
test('concepto * con otro motivo: denegado', async () => assertFails(lote({ datos: aviso({ conceptoId: '*' }) })));
test('no se ofrece con variante: permitido', async () => assertSucceeds(lote({ datos: aviso({ tipo: 'no_se_ofrece', conceptoId: 'sesion@con-bono' }) })));
test('oferta caducada: permitido', async () => assertSucceeds(lote({ datos: aviso({ tipo: 'oferta_caducada' }) })));
test('motivo desconocido: denegado', async () => assertFails(lote({ datos: aviso({ tipo: 'otro' }) })));
test('concepto mal formado: denegado', async () => assertFails(lote({ datos: aviso({ conceptoId: 'Cafe Solo' }) })));
test('campo uid (autor): denegado', async () => assertFails(lote({ datos: aviso(), publico: aviso({ uid: 'A' }) })));
test('campo autor en la copia privada: denegado', async () => assertFails(lote({ privado: { ...aviso(), avisoId: id, uid: 'A' } })));
test('texto libre: denegado', async () => assertFails(lote({ publico: aviso({ texto: 'mentira' }) })));
test('sin creado: denegado', async () => { const { creado, ...sin } = aviso(); await assertFails(lote({ datos: sin, publico: sin, privado: { ...sin, avisoId: id } })); });
test('creado distinto de la hora del servidor: denegado', async () => assertFails(lote({ datos: aviso({ creado: new Date(now - 86400000) }) })));
test('lugar distinto en la ruta pública: denegado', async () => {
  const d = db(), b = d.batch();
  b.set(d.doc(`lugares/otro/avisos/${id}`), aviso());
  b.set(d.doc(`usuarios/A/avisos/${copiaId(aviso())}`), { ...aviso(), avisoId: id });
  await assertFails(b.commit());
});
test('id público que no son 20 alfanuméricos: denegado', async () => assertFails(lote({ idPublico: 'corto', privado: { ...aviso(), avisoId: 'corto' } })));
test('avisoId de la copia distinto del público: denegado', async () => assertFails(lote({ privado: { ...aviso(), avisoId: 'Otr12345678901234567' } })));
test('copia privada sin avisoId: denegada', async () => assertFails(lote({ privado: aviso() })));
test('id de la copia que no es lugar_concepto_día de hoy: denegado', async () => assertFails(lote({ idCopia: `bar_cafe_20200101` })));
test('copia de otro concepto en el id: denegado', async () => assertFails(lote({ idCopia: `bar_te_${hoy}` })));
test('usuario negocio: denegado', async () => { await usuario('A', { tipo: 'negocio' }); await assertFails(lote()); });
test('usuario sin documento: denegado', async () => { await env.withSecurityRulesDisabled(c => c.firestore().doc('usuarios/A').delete()); await assertFails(lote()); });
test('sin sesión: denegado', async () => {
  const d = env.unauthenticatedContext().firestore(), b = d.batch();
  b.set(d.doc(`lugares/bar/avisos/${id}`), aviso());
  await assertFails(b.commit());
});
test('otro usuario escribe la copia de A: denegado', async () => {
  await usuario('B', { tipo: 'cliente', aportes: 0 });
  await assertFails(lote({ uid: 'A', d: db('B') }));
});
test('solo el documento público: denegado', async () => assertFails(db().doc(`lugares/bar/avisos/${id}`).set(aviso())));
test('solo la copia privada: denegada', async () => assertFails(db().doc(`usuarios/A/avisos/${copiaId(aviso())}`).set({ ...aviso(), avisoId: id })));
test('segundo aviso del mismo concepto el mismo día: denegado', async () => {
  await assertSucceeds(lote());
  await assertFails(lote({ idPublico: 'Otr12345678901234567', privado: { ...aviso(), avisoId: 'Otr12345678901234567' } }));
});
test('el mismo concepto con otro motivo el mismo día: denegado (misma copia)', async () => {
  await assertSucceeds(lote());
  await assertFails(lote({ datos: aviso({ tipo: 'no_se_ofrece' }), idPublico: 'Otr12345678901234567', privado: { ...aviso({ tipo: 'no_se_ofrece' }), avisoId: 'Otr12345678901234567' } }));
});
test('otro concepto el mismo día: permitido', async () => {
  await assertSucceeds(lote());
  await assertSucceeds(lote({ datos: aviso({ conceptoId: 'te' }), idPublico: 'Otr12345678901234567', privado: { ...aviso({ conceptoId: 'te' }), avisoId: 'Otr12345678901234567' } }));
});
test('el mismo concepto otro día (copia vieja): permitido', async () => {
  await env.withSecurityRulesDisabled(c => c.firestore().doc('usuarios/A/avisos/bar_cafe_20200101').set({ ...aviso(), creado: new Date(now - 86400000), avisoId: 'Vie12345678901234567' }));
  await assertSucceeds(lote());
});
test('otro usuario avisa del mismo concepto el mismo día: permitido', async () => {
  await usuario('B', { tipo: 'cliente', aportes: 0 });
  await assertSucceeds(lote());
  await assertSucceeds(lote({ uid: 'B', idPublico: 'Otr12345678901234567', privado: { ...aviso(), avisoId: 'Otr12345678901234567' } }));
});
test('reutilizar un documento público existente: denegado', async () => {
  await env.withSecurityRulesDisabled(c => c.firestore().doc(`lugares/bar/avisos/${id}`).set(aviso()));
  await assertFails(lote());
});
test('modificar el público: denegado', async () => {
  await assertSucceeds(lote());
  await assertFails(db().doc(`lugares/bar/avisos/${id}`).update({ peso: 2 }));
});
test('modificar la copia privada: denegado', async () => {
  await assertSucceeds(lote());
  await assertFails(db().doc(`usuarios/A/avisos/${copiaId(aviso())}`).update({ tipo: 'cerrado' }));
});
test('borrar el público: denegado', async () => {
  await assertSucceeds(lote());
  await assertFails(db().doc(`lugares/bar/avisos/${id}`).delete());
});
test('leer el público: permitido, también sin sesión', async () => {
  await assertSucceeds(lote());
  await assertSucceeds(env.unauthenticatedContext().firestore().doc(`lugares/bar/avisos/${id}`).get());
});
test('leer la copia de otro: denegado; la propia, permitida', async () => {
  await assertSucceeds(lote());
  await assertSucceeds(db().doc(`usuarios/A/avisos/${copiaId(aviso())}`).get());
  await assertFails(db('B').doc(`usuarios/A/avisos/${copiaId(aviso())}`).get());
});
test('borrar la copia privada requiere haber borrado el usuario', async () => {
  await assertSucceeds(lote());
  await assertFails(db().doc(`usuarios/A/avisos/${copiaId(aviso())}`).delete());
  await assertSucceeds(db().doc('usuarios/A').delete());
  await assertSucceeds(db().doc(`usuarios/A/avisos/${copiaId(aviso())}`).delete());
});
