// Historia 4.1: cada lote se comprueba contra el emulador, nunca contra producción.
'use strict';
const { test, before, beforeEach, after } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default;
require('firebase/compat/firestore');
const horaServidor = () => firebase.firestore.FieldValue.serverTimestamp();
const ID = 'Abc12345678901234567';
const OTRO = 'Def12345678901234567';
const LUGAR = 'clinica-areas';
const dia = fecha => fecha.toISOString().slice(0, 10).replaceAll('-', '');
let entorno, ahora, visitaId;
const de = (uid = 'A') => uid === null ? entorno.unauthenticatedContext().firestore() : entorno.authenticatedContext(uid).firestore();
const visita = (cambio = {}) => ({ lugarId: LUGAR, creado: horaServidor(), aporteHecho: false, estado: 'nueva', ...cambio });
const aporte = (cambio = {}) => ({ lugarId: LUGAR, conceptoId: 'consulta', forma: 'fijo', importeCent: 5000, creado: horaServidor(), ...cambio });
const rutaVisita = (uid = 'A', id = visitaId) => `usuarios/${uid}/visitas/${id}`;
const publica = (id = ID, lugar = LUGAR) => `lugares/${lugar}/aportes/${id}`;
const privada = (id = ID, uid = 'A') => `usuarios/${uid}/aportes/${id}`;

before(async () => {
  if (!process.env.FIRESTORE_EMULATOR_HOST) throw new Error('Ejecuta npm test con el emulador.');
  const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`);
  entorno = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: {
    host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8'),
  } });
});
beforeEach(async () => {
  ahora = new Date(); // Una sola fecha por prueba, compartida por todos los ayudantes.
  visitaId = `${LUGAR}_${dia(ahora)}`;
  await entorno.clearFirestore();
  await entorno.withSecurityRulesDisabled(async contexto => {
    for (const uid of ['A', 'B', 'C']) await contexto.firestore().doc(`usuarios/${uid}`).set({
      tipo: uid === 'B' ? 'negocio' : 'cliente', creado: ahora,
    });
  });
});
after(async () => { if (entorno) await entorno.cleanup(); });

async function preparar(cambio = {}, uid = 'A', id = visitaId) {
  await entorno.withSecurityRulesDisabled(contexto => contexto.firestore().doc(rutaVisita(uid, id))
    .set(visita({ creado: new Date(ahora.getTime() - 60000), ...cambio })));
}
function lote({ uid = 'A', id = ID, visita: v = visitaId, datos = aporte(), lugar = LUGAR,
  publico = true, privado = true, gastar = true, cambioPrivado = {}, cambioVisita = {}, db = de(uid) } = {}) {
  const batch = db.batch();
  if (publico) batch.set(db.doc(publica(id, lugar)), datos);
  if (privado) batch.set(db.doc(privada(id, uid)), { ...datos, visitaId: v, ...cambioPrivado });
  if (gastar) batch.update(db.doc(rutaVisita(uid, v)), { aporteHecho: true, aporteId: id, ...cambioVisita });
  return batch;
}

test('crear visita de cliente con id UTC: permitido', async () => {
  await assertSucceeds(de().doc(rutaVisita()).set(visita()));
});
test('visita con id mal formado: denegada', async () => {
  await assertFails(de().doc(rutaVisita('A', `${LUGAR}_2026`)).set(visita()));
});
test('segunda visita del mismo lugar y día: denegada', async () => {
  await preparar();
  await assertFails(de().doc(rutaVisita()).set(visita()));
});
test('negocio crea visita: denegado', async () => {
  await assertFails(de('B').doc(rutaVisita('B')).set(visita()));
});
test('aporte en lote: permitido y público sin datos del autor', async () => {
  await preparar();
  await assertSucceeds(lote().commit());
  const datos = (await de(null).doc(publica()).get()).data();
  assert.deepEqual(Object.keys(datos).sort(), ['lugarId', 'conceptoId', 'forma', 'importeCent', 'creado'].sort());
  const copia = (await de().doc(privada()).get()).data();
  assert.deepEqual(copia, { ...datos, visitaId });
  assert.equal((await de().doc(rutaVisita()).get()).data().aporteId, ID);
});
test('aporte sin visita: denegado', async () => { await assertFails(lote({ gastar: false }).commit()); });
test('visita de hace 8 días: denegada', async () => {
  await preparar({ creado: new Date(ahora.getTime() - 192 * 3600000) });
  await assertFails(lote().commit());
});
test('visita de hace 6 días: aporte permitido', async () => {
  await preparar({ creado: new Date(ahora.getTime() - 144 * 3600000) });
  await assertSucceeds(lote().commit());
});
test('segundo aporte con visita gastada: denegado', async () => {
  await preparar(); await assertSucceeds(lote().commit());
  await assertFails(lote({ id: OTRO }).commit());
});
test('campo uid en aporte público: denegado', async () => {
  await preparar(); await assertFails(lote({ datos: aporte({ uid: 'A' }) }).commit());
});
test('importe cero: denegado', async () => {
  await preparar(); await assertFails(lote({ datos: aporte({ importeCent: 0 }) }).commit());
});
test('modificar aportes público y privado: denegado', async () => {
  await preparar(); await assertSucceeds(lote().commit());
  for (const ruta of [publica(), privada()]) await assertFails(de().doc(ruta).update({ importeCent: 6000 }));
});
test('borrar aporte público: denegado incluso tras borrar usuario', async () => {
  await preparar(); await assertSucceeds(lote().commit());
  await assertFails(de().doc(publica()).delete());
  await de().doc('usuarios/A').delete();
  await assertFails(de().doc(publica()).delete());
});
test('leer y listar públicos sin sesión: permitido', async () => {
  await preparar(); await lote().commit();
  await assertSucceeds(de(null).doc(publica()).get());
  await assertSucceeds(de(null).collection(`lugares/${LUGAR}/aportes`).get());
});
test('dos parejas en un lote para una visita: denegado entero', async () => {
  await preparar(); const db = de(); const batch = lote({ db });
  batch.set(db.doc(publica(OTRO)), aporte());
  batch.set(db.doc(privada(OTRO)), { ...aporte(), visitaId });
  await assertFails(batch.commit());
  assert.equal((await db.doc(publica()).get()).exists, false);
  assert.equal((await db.doc(rutaVisita()).get()).data().aporteHecho, false);
});
test('gastar visita sin copia privada: denegado', async () => {
  await preparar(); await assertFails(de().doc(rutaVisita()).update({ aporteHecho: true, aporteId: ID }));
});
test('dos visitas y una pareja: no gastar otra visita con la misma copia', async () => {
  await preparar();
  const otraVisita = `otro_${dia(new Date(ahora.getTime() - 192 * 3600000))}`;
  await preparar({ lugarId: 'otro', creado: new Date(ahora.getTime() - 192 * 3600000) }, 'A', otraVisita);
  const db = de(), batch = lote({ db });
  batch.update(db.doc(rutaVisita('A', otraVisita)), { aporteHecho: true, aporteId: ID });
  await assertFails(batch.commit());
  for (const id of [visitaId, otraVisita])
    assert.equal((await db.doc(rutaVisita('A', id)).get()).data().aporteHecho, false);
  assert.equal((await db.doc(publica()).get()).exists, false);
});
for (const id of ['', 'otra/visita']) test(`copia privada con visitaId ${JSON.stringify(id)}: denegada`, async () => {
  await preparar();
  await assertFails(lote({ cambioPrivado: { visitaId: id } }).commit());
});
test('cliente C crea o actualiza visita de A: denegado', async () => {
  await assertFails(de('C').doc(rutaVisita()).set(visita()));
  await preparar(); await assertFails(de('C').doc(rutaVisita()).update({ estado: 'pendiente' }));
});
for (const coleccion of ['visitas', 'aportes']) {
  for (const existeUsuario of [true, false]) test(`borrar ${coleccion} con usuario ${existeUsuario ? 'presente: denegado' : 'borrado: permitido'}`, async () => {
    await preparar(); await lote().commit();
    if (!existeUsuario) await de().doc('usuarios/A').delete();
    const ref = de().doc(coleccion === 'visitas' ? rutaVisita() : privada());
    await (existeUsuario ? assertFails(ref.delete()) : assertSucceeds(ref.delete()));
  });
}
test('copia privada sin público: denegada', async () => {
  await preparar(); await assertFails(lote({ publico: false }).commit());
});
test('borrar usuario, visita y copia privada en un mismo lote: permitido', async () => {
  await preparar(); await lote().commit();
  const db = de(), batch = db.batch();
  for (const ruta of ['usuarios/A', rutaVisita(), privada()]) batch.delete(db.doc(ruta));
  await assertSucceeds(batch.commit());
  for (const ruta of ['usuarios/A', rutaVisita(), privada()]) assert.equal((await db.doc(ruta).get()).exists, false);
  assert.equal((await db.doc(publica()).get()).exists, true);
});
test('público sin copia privada: denegado', async () => {
  await preparar(); await assertFails(lote({ privado: false }).commit());
});
const tramo = (minCent, maxCent, forma = 'tramo', conceptoId = 'gasto-persona') => {
  const datos = aporte({ forma, minCent, maxCent, conceptoId }); delete datos.importeCent; return datos;
};
for (const [min, max] of [[0, 1000], [1000, 2000], [2000, 3000], [3000, 5000], [5000, null]])
  test(`tramo [${min}, ${max}]: permitido`, async () => {
    await preparar(); await assertSucceeds(lote({ datos: tramo(min, max) }).commit());
  });
test('tramo válido con otro conceptoId: denegado', async () => {
  await preparar(); await assertFails(lote({ datos: tramo(1000, 2000, 'tramo', 'consulta') }).commit());
});
test('tramo con decimales de valor entero (1000.0, 2000.0): denegado', async () => {
  await preparar();
  // El SDK manda como integerValue todo número JS entero (isSafeInteger usa Number.isInteger): mientras se
  // arma el lote, Number.isInteger devuelve false y los números salen como doubleValue. Si el truco dejara
  // de funcionar llegarían enteros válidos y la prueba fallaría, no pasaría en falso.
  const db = de(); const original = Number.isInteger; let batch;
  Number.isInteger = () => false;
  try { batch = lote({ datos: tramo(1000, 2000), db }); } finally { Number.isInteger = original; }
  await assertFails(batch.commit());
});
test('tramo con importeCent extra: denegado', async () => {
  await preparar(); await assertFails(lote({ datos: { ...tramo(1000, 2000), importeCent: 1500 } }).commit());
});
test('tramo sin clave maxCent: denegado', async () => {
  await preparar();
  const datos = tramo(5000, null); delete datos.maxCent;
  await assertFails(lote({ datos }).commit());
});
for (const [nombre, min, max, forma] of [
  ['tramo inventado', 1500, 2500], ['tramo con mínimo negativo', -1000, 1000], ['menos de 10 sin mínimo', null, 1000],
  ['más de 50 cerrado', 5000, 6000], ['tramo como texto', '1000', '2000'], ['tramo decimal', 1000, 2000.5],
  ['tramo al revés', 2000, 1000], ['forma rango', 1000, 2000, 'rango'], ['forma desde', 5000, null, 'desde'],
]) test(`${nombre}: denegado`, async () => {
  await preparar(); await assertFails(lote({ datos: tramo(min, max, forma) }).commit());
});
for (const importe of [-1, 0.5, '5000', 10000001]) test(`importe inválido ${JSON.stringify(importe)}: denegado`, async () => {
  await preparar(); await assertFails(lote({ datos: aporte({ importeCent: importe }) }).commit());
});
test('importe en el tope: permitido', async () => {
  await preparar(); await assertSucceeds(lote({ datos: aporte({ importeCent: 10000000 }) }).commit());
});
test('actualizar estado antes y después del aporte: permitido', async () => {
  await preparar(); await assertSucceeds(de().doc(rutaVisita()).update({ estado: 'pendiente' }));
  await assertSucceeds(lote({ cambioVisita: { estado: 'respondida' } }).commit());
  await assertSucceeds(de().doc(rutaVisita()).update({ estado: 'descartada' }));
});
test('aporteHecho true a false: denegado', async () => {
  await preparar(); await lote().commit();
  await assertFails(de().doc(rutaVisita()).update({ aporteHecho: false }));
});
test('leer o listar copia privada ajena o sin sesión: denegado', async () => {
  await preparar(); await lote().commit();
  for (const uid of ['C', null]) {
    await assertFails(de(uid).doc(privada()).get());
    await assertFails(de(uid).collection('usuarios/A/aportes').get());
  }
  await assertSucceeds(de().collection('usuarios/A/aportes').get());
});
test('subcolección desconocida: denegada', async () => {
  await assertFails(de().doc('usuarios/A/desconocida/x').set({ dato: 1 }));
  await assertFails(de().collection('usuarios/A/desconocida').get());
});
test('lugarId distinto de la ruta pública: denegado', async () => {
  await preparar(); await assertFails(lote({ lugar: 'otro' }).commit());
});
test('visita existente de otro lugar sin gastar: denegada', async () => {
  const otraVisita = `otro_${dia(ahora)}`;
  await preparar({ lugarId: 'otro' }, 'A', otraVisita);
  const datos = (await de().doc(rutaVisita('A', otraVisita)).get()).data();
  assert.equal(datos.lugarId, 'otro'); assert.equal(datos.aporteHecho, false);
  await assertFails(lote({ visita: otraVisita }).commit());
});
test('visita de ayer fuera de madrugada: denegada; dentro: permitida', async () => {
  const ayer = new Date(ahora.getTime() - 86400000);
  const escritura = de().doc(rutaVisita('A', `${LUGAR}_${dia(ayer)}`)).set(visita());
  await (ahora.getUTCHours() < 3 ? assertSucceeds : assertFails)(escritura);
});
test('visita de mañana y anteayer: denegada', async () => {
  for (const dias of [1, -2]) await assertFails(de().doc(rutaVisita('A', `${LUGAR}_${dia(new Date(ahora.getTime() + dias * 86400000))}`)).set(visita()));
});
test('visita: esquema, fecha, lugar y estado inválidos denegados', async () => {
  for (const cambio of [{ aporteId: ID }, { extra: true }, { creado: ahora }, { aporteHecho: true }, { estado: 'otro' }, { lugarId: 'otro' }])
    await assertFails(de().doc(rutaVisita()).set(visita(cambio)));
});
test('visita: solo estado y consumo autorizado pueden cambiar', async () => {
  await preparar();
  for (const cambio of [{ lugarId: 'otro' }, { creado: horaServidor() }, { estado: 'otro' }, { extra: true }, { aporteId: ID }, { aporteHecho: true }])
    await assertFails(de().doc(rutaVisita()).update(cambio));
  await lote().commit();
  for (const cambio of [{ aporteId: OTRO }, { aporteId: firebase.firestore.FieldValue.delete() }])
    await assertFails(de().doc(rutaVisita()).update(cambio));
});
test('aporte sin gastar visita o con vínculo distinto: denegado', async () => {
  await preparar(); await assertFails(lote({ gastar: false }).commit());
  await assertFails(lote({ cambioVisita: { aporteId: OTRO } }).commit());
});
test('pareja con valores distintos: denegada', async () => {
  await preparar();
  for (const cambioPrivado of [{ importeCent: 6000 }, { conceptoId: 'otro' }, { creado: ahora }, { uid: 'A' }])
    await assertFails(lote({ cambioPrivado }).commit());
});
test('ids de aporte de exactamente 20 alfanuméricos', async () => {
  await preparar();
  for (const id of ['corto', 'a'.repeat(19), 'a'.repeat(21), 'a'.repeat(19) + '_'])
    await assertFails(lote({ id }).commit());
});
test('aporte: identificadores, forma y campos requeridos', async () => {
  await preparar();
  for (const cambio of [{ lugarId: 'Malo' }, { conceptoId: 'consulta@variante@otra' }, { conceptoId: 'consulta@' }, { conceptoId: 'consulta@' + 'a'.repeat(61) }, { conceptoId: 'a'.repeat(61) }, { forma: 'tramo' }, { creado: ahora }, { minCent: 1 }])
    await assertFails(lote({ datos: aporte(cambio) }).commit());
  for (const campo of Object.keys(aporte())) {
    const datos = aporte(); delete datos[campo]; await assertFails(lote({ datos }).commit());
  }
});
test('negocio no aporta aunque tenga visita sembrada', async () => {
  await preparar({}, 'B'); await assertFails(lote({ uid: 'B' }).commit());
});
test('visita futura no permite aportar', async () => {
  await preparar({ creado: new Date(ahora.getTime() + 3600000) }); await assertFails(lote().commit());
});
test('no reutilizar público o copia privada preexistentes', async () => {
  await preparar();
  for (const ruta of [publica(), privada()]) {
    await entorno.withSecurityRulesDisabled(ctx => ctx.firestore().doc(ruta).set({ ...aporte(), visitaId }));
    await assertFails(lote({ publico: ruta !== publica(), privado: ruta !== privada() }).commit());
    await entorno.withSecurityRulesDisabled(ctx => ctx.firestore().doc(ruta).delete());
  }
});
test('borrado de datos ajenos sigue denegado sin documento de usuario', async () => {
  await preparar(); await lote().commit(); await de().doc('usuarios/A').delete();
  for (const uid of ['C', null]) for (const ruta of [rutaVisita(), privada()]) await assertFails(de(uid).doc(ruta).delete());
});
test('resquicio aceptado: borrar usuario y visita, recrear y volver a aportar', async () => {
  await preparar(); await lote().commit();
  await de().doc('usuarios/A').delete(); await de().doc(rutaVisita()).delete();
  await de().doc('usuarios/A').set({ tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 0 });
  await de().doc(rutaVisita()).set(visita());
  await assertSucceeds(lote({ id: OTRO }).commit());
});

for (const conceptoId of ['consulta', 'consulta@con-bono']) {
  for (const caducada of [false, true]) {
    test(`4.4 lote exacto del adaptador: ${conceptoId}, caducada=${caducada}`, async () => {
      await preparar({ creado: new Date(ahora.getTime() - (caducada ? 192 * 3600000 : 60000)) });
      const db = de(); const batch = db.batch();
      const datos = aporte({ conceptoId, importeCent: 4000 });
      batch.set(db.doc(publica()), datos, { merge: true });
      batch.set(db.doc(privada()), { ...datos, visitaId }, { merge: true });
      batch.set(db.doc(rutaVisita()), { aporteHecho: true, aporteId: ID, estado: 'respondida' }, { merge: true });
      await (caducada ? assertFails(batch.commit()) : assertSucceeds(batch.commit()));
    });
  }
}

// Historia 6.1: el tipo del aporte (confirmación, otro precio, pionero) va solo en la copia privada de un aporte fijo.
for (const tipo of ['confirmacion', 'distinto', 'pionero']) test(`copia privada con tipo ${tipo}: permitida y el público sin tipo`, async () => {
  await preparar();
  await assertSucceeds(lote({ cambioPrivado: { tipo } }).commit());
  assert.equal((await de().doc(privada()).get()).data().tipo, tipo);
  assert.equal('tipo' in (await de(null).doc(publica()).get()).data(), false);
});
test('copia privada con tipo desconocido: denegada', async () => {
  await preparar();
  await assertFails(lote({ cambioPrivado: { tipo: 'otro' } }).commit());
});
test('copia privada con tipo que no es texto: denegada', async () => {
  await preparar();
  await assertFails(lote({ cambioPrivado: { tipo: 3 } }).commit());
});
test('aporte público con tipo: denegado', async () => {
  await preparar();
  await assertFails(lote({ datos: aporte({ tipo: 'pionero' }), cambioPrivado: { tipo: 'pionero' } }).commit());
});
test('copia privada de un tramo con tipo: denegada', async () => {
  await preparar();
  const datos = aporte({ conceptoId: 'gasto-persona', forma: 'tramo', minCent: 1000, maxCent: 2000 });
  delete datos.importeCent;
  await assertFails(lote({ datos, cambioPrivado: { tipo: 'distinto' } }).commit());
  await assertSucceeds(lote({ datos }).commit());
});
