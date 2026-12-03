'use strict';
const { test, before, beforeEach, after } = require('node:test');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { initializeTestEnvironment, assertFails, assertSucceeds } = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default; require('firebase/compat/firestore');

// Historia 8.3: declaraciones del negocio en lugares/<id>/declaraciones/<conceptoId>.
let env;
const db = (uid = 'A') => env.authenticatedContext(uid).firestore();
const anon = () => env.unauthenticatedContext().firestore();
const ts = () => firebase.firestore.FieldValue.serverTimestamp();
const admin = (ruta, datos) => env.withSecurityRulesDisabled(c => datos === null ? c.firestore().doc(ruta).delete() : c.firestore().doc(ruta).set(datos));
const RUTA = 'lugares/bar/declaraciones/corte-de-pelo';
const nulos = { importeCent: null, minCent: null, maxCent: null };
const doc = (extra = {}) => ({ area: '', nombre: 'Corte de pelo', unidad: 'corte', forma: 'fijo', importeCent: 1200, minCent: null, maxCent: null,
  consultar: false, variantes: [], actualizado: ts(), ...extra });
const horario = (extra = {}) => ({ id: 'horario', condicion: { tipo: 'horario', desde: 1200, hasta: 1440 - 1, dias: [], tipoCliente: '' },
  forma: 'fijo', importeCent: 2400, minCent: null, maxCent: null, ...extra });
const condicion = (c) => ({ tipo: 'horario', desde: 1200, hasta: 120, dias: [], tipoCliente: '', ...c });
const escribir = (d, datos = doc(), ruta = RUTA) => d.doc(ruta).set(datos, { merge: true });

before(async () => { const { hostname, port } = new URL(`http://${process.env.FIRESTORE_EMULATOR_HOST}`); env = await initializeTestEnvironment({ projectId: 'demo-pricemap', firestore: { host: hostname, port: Number(port), rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8') } }); });
beforeEach(async () => {
  await env.clearFirestore();
  await admin('usuarios/A', { tipo: 'negocio' }); await admin('usuarios/B', { tipo: 'negocio' }); await admin('usuarios/C', { tipo: 'cliente' });
  await admin('propiedad/bar', { uid: 'A', estado: 'verificada', creado: new Date(0) });
  await admin('propiedad/otro', { uid: 'B', estado: 'pendiente', creado: new Date(0) });
});
after(async () => env.cleanup());

test('dueno verificado: fijo, desde, rango y consultar', async () => {
  await assertSucceeds(escribir(db()));
  await assertSucceeds(escribir(db(), doc({ forma: 'desde', importeCent: 500 })));
  await assertSucceeds(escribir(db(), doc({ forma: 'rango', importeCent: null, minCent: 1500, maxCent: 2500 })));
  await assertSucceeds(escribir(db(), doc({ forma: 'consultar', importeCent: null, consultar: true })));
});
test('acepta el nombre corto de un concepto de la web («Té»)', async () => {
  await assertSucceeds(escribir(db(), doc({ nombre: 'Té' })));
});
test('lectura publica, tambien sin sesion', async () => {
  await assertSucceeds(escribir(db()));
  await assertSucceeds(anon().doc(RUTA).get()); await assertSucceeds(db('C').collection('lugares/bar/declaraciones').get());
});
test('sin ser el dueno verificado: otro negocio, cliente, anonimo y propiedad pendiente', async () => {
  await assertFails(escribir(db('B'))); await assertFails(escribir(db('C'))); await assertFails(escribir(anon()));
  await assertFails(escribir(db('B'), doc(), 'lugares/otro/declaraciones/corte-de-pelo'));
  await assertFails(escribir(db(), doc(), 'lugares/sinpropiedad/declaraciones/corte-de-pelo'));
});
test('un cliente que fue dueno ya no escribe; sin documento de usuario tampoco', async () => {
  await admin('usuarios/A', { tipo: 'cliente' }); await assertFails(escribir(db()));
  await admin('usuarios/A', null); await assertFails(escribir(db()));
});
for (const [nombre, extra] of [
  ['importe 0', { importeCent: 0 }], ['importe negativo', { importeCent: -5 }], ['importe decimal', { importeCent: 12.5 }], ['importe texto', { importeCent: '12' }],
  ['importe enorme', { importeCent: 10000001 }], ['sin importe', { importeCent: null }], ['fijo con minimo', { minCent: 100 }],
  ['rango invertido', { forma: 'rango', importeCent: null, minCent: 2500, maxCent: 1500 }],
  ['rango igual', { forma: 'rango', importeCent: null, minCent: 1500, maxCent: 1500 }],
  ['rango con importe', { forma: 'rango', importeCent: 100, minCent: 1500, maxCent: 2500 }],
  ['rango con minimo 0', { forma: 'rango', importeCent: null, minCent: 0, maxCent: 2500 }],
  ['consultar con importe', { forma: 'consultar', consultar: true }], ['consultar sin bandera', { forma: 'consultar', importeCent: null }],
  ['bandera sin consultar', { consultar: true }], ['forma desconocida', { forma: 'gratis' }],
  ['nombre de espacios', { nombre: '    ' }], ['nombre largo', { nombre: 'x'.repeat(61) }], ['nombre numero', { nombre: 7 }],
  ['unidad larga', { unidad: 'u'.repeat(31) }], ['area larga', { area: 'a'.repeat(61) }], ['variantes no lista', { variantes: 'x' }],
  ['actualizado falso', { actualizado: new Date(0) }], ['campo extra', { extra: true }],
]) test(`rechaza ${nombre}`, () => assertFails(escribir(db(), doc(extra))));
test('rechaza un documento sin alguna clave', async () => { const d = doc(); delete d.consultar; await assertFails(escribir(db(), d)); });
test('rechaza un id que no es un slug', async () => {
  await assertFails(escribir(db(), doc(), 'lugares/bar/declaraciones/Corte_De_Pelo'));
  await assertFails(escribir(db(), doc(), 'lugares/bar/declaraciones/' + 'a'.repeat(61)));
});
test('variantes: horario, dias y tipo de cliente validos', async () => {
  const dias = { id: 'dias', condicion: { tipo: 'dia', desde: null, hasta: null, dias: [1, 2, 3], tipoCliente: '' }, forma: 'fijo', importeCent: 900, minCent: null, maxCent: null };
  const cliente = { id: 'cliente-jubilados', condicion: { tipo: 'cliente', desde: null, hasta: null, dias: [], tipoCliente: 'Jubilados' }, forma: 'fijo', importeCent: 800, minCent: null, maxCent: null };
  await assertSucceeds(escribir(db(), doc({ variantes: [horario(), dias, cliente] })));
  await assertSucceeds(escribir(db(), doc({ variantes: [horario({ forma: 'consultar', importeCent: null })] })));
});
test('franja que cruza la medianoche: 22:00 a 02:00 vale; iguales no', async () => {
  await assertSucceeds(escribir(db(), doc({ variantes: [horario({ condicion: condicion({ desde: 1320, hasta: 120 }) })] })));
  await assertFails(escribir(db(), doc({ variantes: [horario({ condicion: condicion({ desde: 1320, hasta: 1320 }) })] })));
  await assertFails(escribir(db(), doc({ variantes: [horario({ condicion: condicion({ desde: 1440, hasta: 60 }) })] })));
  await assertFails(escribir(db(), doc({ variantes: [horario({ condicion: condicion({ desde: -1, hasta: 60 }) })] })));
});
for (const [nombre, v] of [
  ['importe 0', horario({ importeCent: 0 })], ['rango invertido', horario({ forma: 'rango', importeCent: null, minCent: 3000, maxCent: 2000 })],
  ['id mal', horario({ id: 'Con Luz' })], ['sin id', (() => { const x = horario(); delete x.id; return x; })()], ['clave extra', horario({ nombre: 'x' })],
  ['tipo desconocido', horario({ condicion: condicion({ tipo: 'luna' }) })],
  ['dia sin dias', horario({ id: 'dias', condicion: { tipo: 'dia', desde: null, hasta: null, dias: [], tipoCliente: '' } })],
  ['dia 8', horario({ id: 'dias', condicion: { tipo: 'dia', desde: null, hasta: null, dias: [8], tipoCliente: '' } })],
  ['cliente vacio', horario({ id: 'cliente', condicion: { tipo: 'cliente', desde: null, hasta: null, dias: [], tipoCliente: '  ' } })],
  ['cliente largo', horario({ id: 'cliente', condicion: { tipo: 'cliente', desde: null, hasta: null, dias: [], tipoCliente: 'c'.repeat(31) } })],
  ['no es un mapa', 'x'],
]) test(`variante rechaza ${nombre}`, () => assertFails(escribir(db(), doc({ variantes: [v] }))));
test('tope de tres variantes; la cuatro y una mala al final se rechazan', async () => {
  // El caso más caro (días con siete valores y rango) alternado con horarios: las reglas tienen un límite de 1000 expresiones
  const v = (i) => i % 2 ? { id: 'dias-' + i, condicion: { tipo: 'dia', desde: null, hasta: null, dias: [1, 2, 3, 4, 5, 6, 7], tipoCliente: '' }, forma: 'rango', importeCent: null, minCent: 100, maxCent: 200 } : horario({ id: 'horario-' + i });
  await assertSucceeds(escribir(db(), doc({ variantes: Array.from({ length: 3 }, (_, i) => v(i)) })));
  await assertFails(escribir(db(), doc({ variantes: Array.from({ length: 4 }, (_, i) => v(i)) })));
  await assertFails(escribir(db(), doc({ variantes: [...Array.from({ length: 2 }, (_, i) => v(i)), horario({ importeCent: 0 })] })));
});
test('rehacer el concepto con otra forma no deja claves viejas (todas se escriben)', async () => {
  await assertSucceeds(escribir(db(), doc({ forma: 'rango', importeCent: null, minCent: 1500, maxCent: 2500 })));
  await assertSucceeds(escribir(db(), doc({ forma: 'fijo', importeCent: 1200, minCent: null, maxCent: null })));
  // Sin poner a null minCent y maxCent, la mezcla con el documento viejo deja claves de un rango en un precio fijo
  await assertSucceeds(escribir(db(), doc({ forma: 'rango', importeCent: null, minCent: 1500, maxCent: 2500 })));
  await assertFails(db().doc(RUTA).set({ forma: 'fijo', importeCent: 1300, actualizado: ts() }, { merge: true }));
});
test('borrar: solo el dueno verificado', async () => {
  await assertSucceeds(escribir(db()));
  await assertFails(db('B').doc(RUTA).delete()); await assertFails(db('C').doc(RUTA).delete()); await assertFails(anon().doc(RUTA).delete());
  await assertSucceeds(db().doc(RUTA).delete());
});
test('propiedad pendiente: no escribe ni borra', async () => {
  await admin('propiedad/bar', { uid: 'A', estado: 'pendiente', creado: new Date(0) });
  await assertFails(escribir(db()));
  await admin(RUTA, doc({ actualizado: new Date(0) })); await assertFails(db().doc(RUTA).delete());
});
