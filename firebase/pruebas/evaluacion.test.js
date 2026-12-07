'use strict';
const { test, before, beforeEach, after } = require('node:test');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default; require('firebase/compat/firestore');
let entorno;
const id = 'a7e49102-1bc3-4f20-8fa9-025713ac9971';
const ruta = `evaluacion/${id}/eventos`;
const datos = nombre => ({ nombre, creado: firebase.firestore.FieldValue.serverTimestamp(),
  ...(nombre === 'compra_tienda' ? { cosmeticoId: 'posicion/dorada' } : { plantilla: 'servicio_local' }),
  ...(['aporte_creado', 'confirmacion'].includes(nombre) ? { frescura: 'antiguo' } : {}),
  ...(nombre === 'aporte_creado' ? { tipoAporte: 'confirmacion' } : {}) });
const base = () => entorno.unauthenticatedContext().firestore();
before(async () => {
  const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`);
  entorno = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: {
    host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8') } });
});
beforeEach(async () => entorno.clearFirestore());
after(async () => entorno.cleanup());
const nombres = ['visita_verificada', 'pregunta_respondida', 'pregunta_aplazada', 'aporte_creado', 'confirmacion', 'compra_tienda'];
for (const cosmeticoId of ['posicion/dorada', 'posicion/neon', 'posicion/coche', 'ruta/discontinua', 'ruta/dorada'])
  test(`compra_tienda: admite ${cosmeticoId}`, async () =>
    assertSucceeds(base().collection(ruta).add({ ...datos('compra_tienda'), cosmeticoId })));
for (const nombre of nombres) {
  test(`${nombre}: crear sin sesión`, async () => assertSucceeds(base().collection(ruta).add(datos(nombre))));
  for (const campo of ['uid', 'lugarId', 'latitud', 'longitud', 'coordenadas', 'otro'])
    test(`${nombre}: rechaza ${campo}`, async () => assertFails(base().collection(ruta).add({ ...datos(nombre), [campo]: 'privado' })));
  for (const campo of Object.keys(datos(nombre)))
    test(`${nombre}: exige ${campo}`, async () => { const d = datos(nombre); delete d[campo]; await assertFails(base().collection(ruta).add(d)); });
}
test('nombre ajeno a la lista', async () => assertFails(base().collection(ruta).add(datos('otro'))));
test('hora del cliente', async () => assertFails(base().collection(ruta).add({ ...datos('confirmacion'), creado: new Date(0) })));
for (const [campo, valor] of [['plantilla', 'bar-identificable'], ['frescura', 'otra'], ['tipoAporte', 'otro']])
  test(`valor inválido de ${campo}`, async () => assertFails(base().collection(ruta).add({ ...datos('aporte_creado'), [campo]: valor })));
test('cosmético desconocido', async () => assertFails(base().collection(ruta).add({ ...datos('compra_tienda'), cosmeticoId: 'uid' })));
test('campo de otro evento', async () => assertFails(base().collection(ruta).add({ ...datos('visita_verificada'), frescura: 'antiguo' })));
test('sin precio previo', async () => assertSucceeds(base().collection(ruta).add({ ...datos('aporte_creado'), frescura: 'sin_precio', tipoAporte: 'pionero' })));
test('id no aleatorio', async () => assertFails(base().doc('evaluacion/usuario/eventos/evento').set(datos('visita_verificada'))));
for (const sesion of [false, true]) {
  test(`sin lectura, actualización ni borrado; sesión ${sesion}`, async () => {
    const db = sesion ? entorno.authenticatedContext('persona').firestore() : base();
    const ref = db.collection(ruta).doc();
    await assertSucceeds(ref.set(datos('visita_verificada')));
    await assertFails(ref.get()); await assertFails(db.collection(ruta).get());
    await assertFails(db.doc(`evaluacion/${id}`).get());
    await assertFails(ref.update({ plantilla: 'ocio' }));
    await assertFails(ref.set(datos('visita_verificada'))); await assertFails(ref.delete());
  });
}
