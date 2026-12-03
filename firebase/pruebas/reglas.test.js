// Pruebas de firestore.rules con el emulador (npm test). Nunca usan el proyecto real.
'use strict';

const { test, before, beforeEach, after } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const {
  initializeTestEnvironment,
  assertFails,
  assertSucceeds,
} = require('@firebase/rules-unit-testing');
const firebase = require('firebase/compat/app').default;
require('firebase/compat/firestore');

// Hora del servidor al escribir (la que deben llevar «creado»).
const horaServidor = () => firebase.firestore.FieldValue.serverTimestamp();

const PROYECTO = 'demo-pricemap';

// Rutas desconocidas bajo usuarios/<uid>: ya no hay comodín que las abra.
const SUBCOLECCIONES = ['ajustes', 'ajustes/x/notas'];
const OTRAS_COLECCIONES = ['cualquiera', 'lugares'];

let entorno;

// Base de datos vista por cada sesión.
const de = (uid) => entorno.authenticatedContext(uid).firestore();
const sinSesion = () => entorno.unauthenticatedContext().firestore();

before(async () => {
  const emulador = process.env.FIRESTORE_EMULATOR_HOST;
  if (!emulador) throw new Error('Falta el emulador de Firestore: ejecuta las pruebas con «npm test».');
  const { hostname, port } = new URL(`http://${emulador}`);

  entorno = await initializeTestEnvironment({
    projectId: PROYECTO,
    firestore: {
      host: hostname,
      port: Number(port),
      rules: readFileSync(join(__dirname, '..', 'firestore.rules'), 'utf8'),
    },
  });
});

// Documentos de partida, con «x» en cada colección. Los «nuevo» de las pruebas no existen.
beforeEach(async () => {
  await entorno.clearFirestore();
  await entorno.withSecurityRulesDisabled(async (contexto) => {
    const db = contexto.firestore();
    // A es cliente y B, negocio (historia 3.4)
    await db.doc('usuarios/A').set({ nombre: 'A', tipo: 'cliente', creado: new Date(), monedas: 0, xp: 0 });
    await db.doc('usuarios/B').set({ nombre: 'B', tipo: 'negocio', creado: new Date() });
    for (const uid of ['A', 'B']) {
      for (const sub of SUBCOLECCIONES) await db.doc(`usuarios/${uid}/${sub}/x`).set({ tipo: 'lugar', lugarId: 'x', creado: horaServidor() });
    }
    for (const col of OTRAS_COLECCIONES) {
      await db.doc(`${col}/x`).set({ dato: 1 });
      await db.doc(`${col}/x/aportes/y`).set({ dato: 1 });
      await db.doc(`${col}/x/usuarios/A`).set({ dato: 1 });
    }
  });
});

after(async () => {
  if (entorno) await entorno.cleanup();
});

// Ninguna operación sobre un documento que existe, ni listar su colección, ni crear otro al lado.
async function todoDenegado(db, ruta) {
  const coleccion = ruta.slice(0, ruta.lastIndexOf('/'));
  await assertFails(db.doc(ruta).get());
  await assertFails(db.collection(coleccion).get());
  await assertFails(db.doc(`${coleccion}/nuevo`).set({ nombre: 'Intruso' }));
  await assertFails(db.doc(ruta).set({ nombre: 'Intruso' }));
  await assertFails(db.doc(ruta).set({ nombre: 'Intruso' }, { merge: true }));
  await assertFails(db.doc(ruta).update({ nombre: 'Intruso' }));
  await assertFails(db.doc(ruta).delete());
}

// --- El documento del usuario ---

test('leer lo propio: permitido', async () => {
  await assertSucceeds(de('A').doc('usuarios/A').get());
});

test('escribir lo propio: permitido', async () => {
  await assertSucceeds(de('A').doc('usuarios/A').set({ nombre: 'Ana' }, { merge: true }));
  await assertSucceeds(de('A').doc('usuarios/A').update({ nombre: 'Ana María' }));
});

test('crear lo propio por primera vez como cliente: permitido', async () => {
  const db = de('nuevo');
  await assertSucceeds(db.doc('usuarios/nuevo').set({ tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 0 }, { merge: true }));
  await assertSucceeds(db.doc('usuarios/nuevo/favoritos/x').set({ tipo: 'lugar', lugarId: 'x', creado: horaServidor() }));
});

test('crear lo propio por primera vez como negocio: permitido', async () => {
  await assertSucceeds(de('nuevo').doc('usuarios/nuevo').set({ tipo: 'negocio', creado: horaServidor() }, { merge: true }));
});

test('crear lo propio como cliente sin monedas ni XP: permitido', async () => {
  await assertSucceeds(de('nuevo').doc('usuarios/nuevo').set({ tipo: 'cliente', creado: horaServidor() }));
});

// Resquicio aceptado (LEEME.md): borrar lo propio y crearlo con el otro tipo, perdiendo monedas y XP
test('borrar lo propio y volver a crearlo con el otro tipo: permitido', async () => {
  await assertSucceeds(de('A').doc('usuarios/A').delete());
  await assertSucceeds(de('A').doc('usuarios/A').set({ tipo: 'negocio', creado: horaServidor() }));
});

test('subcolección antes que el documento: permitido', async () => {
  await assertSucceeds(de('nuevo').doc('usuarios/nuevo/favoritos/x').set({ tipo: 'lugar', lugarId: 'x', creado: horaServidor() }));
});

// Al crear, cada uno de estos datos: denegado
const CREACIONES_MALAS = {
  'sin tipo': () => ({ nombre: 'Nuevo', creado: horaServidor() }),
  'con un tipo que no existe': () => ({ tipo: 'mixta', creado: horaServidor() }),
  'sin «creado»': () => ({ tipo: 'negocio' }),
  'con «creado» que no es la hora del servidor': () => ({ tipo: 'negocio', creado: new Date(2020, 0, 1) }),
  'cliente con monedas': () => ({ tipo: 'cliente', creado: horaServidor(), monedas: 500, xp: 0 }),
  'cliente con XP': () => ({ tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 10 }),
  'negocio con monedas': () => ({ tipo: 'negocio', creado: horaServidor(), monedas: 500 }),
  'negocio con monedas a cero': () => ({ tipo: 'negocio', creado: horaServidor(), monedas: 0 }),
  'negocio con XP': () => ({ tipo: 'negocio', creado: horaServidor(), xp: 0 }),
};
for (const [caso, datos] of Object.entries(CREACIONES_MALAS)) {
  test(`crear lo propio ${caso}: denegado`, async () => {
    await assertFails(de('nuevo').doc('usuarios/nuevo').set(datos()));
    await assertFails(de('nuevo').doc('usuarios/nuevo').set(datos(), { merge: true }));
  });
}

test('crear el de otro usuario (B siendo A): denegado', async () => {
  await entorno.withSecurityRulesDisabled((contexto) => contexto.firestore().doc('usuarios/B').delete());
  await assertFails(de('A').doc('usuarios/B').set({ tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 0 }));
  await assertFails(sinSesion().doc('usuarios/B').set({ tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 0 }));
});

// Al actualizar, cambiar cualquiera de estos campos: denegado (A es cliente; B, negocio)
const CAMBIOS_MALOS = {
  'el tipo': { A: { tipo: 'negocio' }, B: { tipo: 'cliente' } },
  'las monedas': { A: { monedas: 500 }, B: { monedas: 0 } },
  'la XP': { A: { xp: 10 }, B: { xp: 0 } },
  '«creado»': { A: { creado: new Date(2020, 0, 1) }, B: { creado: new Date(2020, 0, 1) } },
};
for (const [caso, porUsuario] of Object.entries(CAMBIOS_MALOS)) {
  test(`cambiar ${caso} de lo propio: denegado`, async () => {
    for (const [uid, cambio] of Object.entries(porUsuario)) {
      await assertFails(de(uid).doc(`usuarios/${uid}`).update(cambio));
      await assertFails(de(uid).doc(`usuarios/${uid}`).set(cambio, { merge: true }));
    }
  });
}

test('quitar el tipo de lo propio: denegado', async () => {
  await assertFails(de('A').doc('usuarios/A').update({ tipo: firebase.firestore.FieldValue.delete() }));
  await assertFails(de('A').doc('usuarios/A').set({ nombre: 'Ana' }));
});

test('volver a poner el mismo tipo: permitido (no cambia)', async () => {
  await assertSucceeds(de('A').doc('usuarios/A').set({ tipo: 'cliente', nombre: 'Ana' }, { merge: true }));
});

test('borrar lo propio: permitido', async () => {
  await assertSucceeds(de('A').doc('usuarios/A').delete());
});

test('leer, escribir y borrar lo ajeno: denegado', async () => {
  await todoDenegado(de('A'), 'usuarios/B');
});

test('sin sesión, leer, escribir y borrar: denegado', async () => {
  await todoDenegado(sinSesion(), 'usuarios/A');
});

test('listar usuarios: denegado', async () => {
  await assertFails(de('A').collection('usuarios').get());
  await assertFails(sinSesion().collection('usuarios').get());
});

test('lote con lo propio y lo ajeno: denegado entero', async () => {
  const db = de('A');
  const lote = db.batch();
  lote.set(db.doc('usuarios/A'), { nombre: 'Cambiado' }, { merge: true });
  lote.set(db.doc('usuarios/B/favoritos/x'), { nombre: 'Cambiado' });
  await assertFails(lote.commit());

  await entorno.withSecurityRulesDisabled(async (contexto) => {
    const guardado = await contexto.firestore().doc('usuarios/A').get();
    assert.equal(guardado.data().nombre, 'A');
  });
});

// --- Los ajustes en la nube (historia 3.6, parte 3) ---

test('guardar ajustes válidos, de uno en uno o todos: permitido', async () => {
  const db = de('A');
  await assertSucceeds(db.doc('usuarios/A').set({ ajustes: { tema: 'oscuro' } }, { merge: true }));
  await assertSucceeds(db.doc('usuarios/A').set({ ajustes: { voz: 'nada' } }, { merge: true }));
  await assertSucceeds(db.doc('usuarios/A').update({ 'ajustes.viajeModo': 'pie' }));
  await assertSucceeds(de('B').doc('usuarios/B').set({
    ajustes: { tema: 'sistema', voz: 'importante', viajeModo: 'coche', animacionesReducir: 'si' },
  }, { merge: true }));
  await entorno.withSecurityRulesDisabled(async (contexto) => {
    const guardado = await contexto.firestore().doc('usuarios/A').get();
    assert.deepEqual(guardado.data().ajustes, { tema: 'oscuro', voz: 'nada', viajeModo: 'pie' });
  });
});

test('crear lo propio con ajustes válidos: permitido', async () => {
  await assertSucceeds(de('nuevo').doc('usuarios/nuevo').set({
    tipo: 'negocio', creado: horaServidor(), ajustes: { tema: 'claro', animacionesReducir: 'no' },
  }));
});

// Lo que hace la app al devolver el documento si el borrado de la cuenta falla
test('crear lo propio como cliente con los cuatro ajustes: permitido', async () => {
  await assertSucceeds(de('nuevo').doc('usuarios/nuevo').set({
    tipo: 'cliente', creado: horaServidor(), monedas: 0, xp: 0,
    ajustes: { tema: 'oscuro', voz: 'nada', viajeModo: 'pie', animacionesReducir: 'sistema' },
  }));
});

test('ajustes de otro usuario o sin sesión: denegado', async () => {
  await assertFails(de('B').doc('usuarios/A').set({ ajustes: { tema: 'oscuro' } }, { merge: true }));
  await assertFails(de('B').doc('usuarios/A').update({ 'ajustes.tema': 'oscuro' }));
  await assertFails(sinSesion().doc('usuarios/A').set({ ajustes: { tema: 'oscuro' } }, { merge: true }));
  await assertFails(sinSesion().doc('usuarios/A').update({ 'ajustes.tema': 'oscuro' }));
});

// Cada uno de estos ajustes: denegado, al crear y al actualizar
const AJUSTES_MALOS = {
  'con una clave que no existe': { tema: 'oscuro', idioma: 'en' },
  'con un tema fuera de la lista': { tema: 'rosa' },
  'con una voz fuera de la lista': { voz: 'alta' },
  'con un modo de viaje fuera de la lista': { viajeModo: 'bici' },
  'con «reducir animaciones» fuera de la lista': { animacionesReducir: true },
  'que no son un mapa': 'oscuro',
  'que son una lista': ['oscuro'],
};
for (const [caso, ajustes] of Object.entries(AJUSTES_MALOS)) {
  test(`ajustes ${caso}: denegado`, async () => {
    await assertFails(de('A').doc('usuarios/A').set({ ajustes }, { merge: true }));
    await assertFails(de('A').doc('usuarios/A').update({ ajustes }));
    await assertFails(de('nuevo').doc('usuarios/nuevo').set({ tipo: 'negocio', creado: horaServidor(), ajustes }));
  });
}

test('ajustes con una clave mala junto a los buenos guardados: denegado', async () => {
  await assertSucceeds(de('A').doc('usuarios/A').set({ ajustes: { tema: 'oscuro' } }, { merge: true }));
  await assertFails(de('A').doc('usuarios/A').set({ ajustes: { color: 'rojo' } }, { merge: true }));
  await assertFails(de('A').doc('usuarios/A').update({ 'ajustes.voz': 'muda' }));
});

// --- Sus subcolecciones ---

for (const sub of SUBCOLECCIONES) {
  test(`${sub}, lo propio: denegado`, async () => {
    await todoDenegado(de('A'), `usuarios/A/${sub}/x`);
    for (const nombre of ['favoritos', 'visitas', 'aportes'])
      await todoDenegado(de('A'), `usuarios/A/${nombre}/x/notas/y`);
  });

  test(`${sub}, lo ajeno: denegado`, async () => {
    await todoDenegado(de('A'), `usuarios/B/${sub}/x`);
  });

  test(`${sub}, sin sesión: denegado`, async () => {
    await todoDenegado(sinSesion(), `usuarios/A/${sub}/x`);
  });

  test(`${sub}, buscar en los de todos (grupo de colecciones): denegado`, async () => {
    const nombre = sub.split('/').pop();
    await assertFails(de('A').collectionGroup(nombre).get());
    await assertFails(sinSesion().collectionGroup(nombre).get());
  });
}

// --- Lo demás ---

for (const col of OTRAS_COLECCIONES) {
  test(`otra colección (${col}): denegado`, async () => {
    for (const [db, anonimo] of [[de('A'), false], [sinSesion(), true]]) {
      // lugares/<id> se abre en la 8.2a (lectura con sesión, alta solo con lote): aquí solo se comprueba que no se escribe
      if (col == 'lugares') {
        await (anonimo ? assertFails : assertSucceeds)(db.doc(`${col}/x`).get()); // con sesión se lee; sin ella, no
        if (anonimo) await assertFails(db.collection(col).get());
        await assertFails(db.doc(`${col}/x`).set({ nombre: 'Intruso' }));
        await assertFails(db.doc(`${col}/x`).delete());
      } else await todoDenegado(db, `${col}/x`);
      if (col == 'lugares') {
        const ref = db.doc(`${col}/x/aportes/y`);
        await assertSucceeds(ref.get());
        await assertSucceeds(ref.parent.get());
        await assertFails(ref.set({ dato: 2 }));
        await assertFails(ref.update({ dato: 2 }));
        await assertFails(ref.delete());
        await assertFails(db.doc(`${col}/x/aportes/Abc12345678901234567`).set({ dato: 2 }));
      } else await todoDenegado(db, `${col}/x/aportes/y`);
      await todoDenegado(db, `${col}/x/usuarios/A`);
      await assertFails(db.doc(`${col}/A`).set({ dato: 2 }));
    }
  });
}

// Favoritos de lugares: esquema cerrado, solo el dueño, sin acceso recursivo.
test('favoritos: guardar, listar, quitar y deshacer con fecha original', async () => {
  const ref = de('A').doc('usuarios/A/favoritos/clinica');
  await assertSucceeds(ref.set({ tipo: 'lugar', lugarId: 'clinica', creado: horaServidor() }));
  const original = (await ref.get()).data();
  await assertSucceeds(de('A').collection('usuarios/A/favoritos').get());
  await assertSucceeds(ref.delete());
  await assertSucceeds(ref.set(original));
  assert.deepEqual((await ref.get()).data(), original);
});
test('favoritos: esquema incorrecto y subcolecciones denegados', async () => {
  const ref = de('A').doc('usuarios/A/favoritos/x');
  const valido = { tipo: 'lugar', lugarId: 'x', creado: horaServidor() };
  for (const datos of [{ ...valido, extra: true }, { ...valido, lugarId: 'otro' },
    { ...valido, tipo: 'punto' }, { tipo: 'lugar', lugarId: 'x' }, { ...valido, creado: 'hoy' }])
    await assertFails(ref.set(datos));
  await assertSucceeds(ref.set(valido));
  await assertFails(ref.update({ extra: true }));
  await assertFails(de('A').doc('usuarios/A/favoritos/x/notas/y').set({ nombre: 'no' }));
});
test('favoritos: ajenos y sin sesión denegados', async () => {
  for (const db of [de('B'), sinSesion()]) {
    await todoDenegado(db, 'usuarios/A/favoritos/x');
    await assertFails(db.collection('usuarios/A/favoritos').get());
    await assertFails(db.doc('usuarios/A/favoritos/x').set({ tipo: 'lugar', lugarId: 'x', creado: horaServidor() }));
  }
});

const punto = () => ({ tipo: 'punto', nombre: 'Casa de mamá', lat: 36.7, lon: -6.3, direccion: 'Calle Ancha, 10', creado: horaServidor() });
test('favoritos puntos: guardar, listar, quitar y restaurar todos los campos', async () => {
  for (const uid of ['A', 'B']) {
    const ref = de(uid).doc(`usuarios/${uid}/favoritos/punto:Abc12345678901234567`);
    await assertSucceeds(ref.set(punto()));
    const original = (await ref.get()).data();
    await assertSucceeds(de(uid).collection(`usuarios/${uid}/favoritos`).get());
    await assertSucceeds(ref.delete());
    await assertSucceeds(ref.set(original));
    assert.deepEqual((await ref.get()).data(), original);
  }
});
test('favoritos puntos: límites, tipos y esquema cerrado', async () => {
  const ref = de('A').doc('usuarios/A/favoritos/punto:Abc12345678901234567');
  for (const cambio of [{extra: true}, {nombre: ''}, {nombre: '   '}, {nombre: 'x'.repeat(41)}, {nombre: 1},
    {lat: 91}, {lat: -91}, {lat: '0'}, {lon: 181}, {lon: -181}, {lon: '0'},
    {direccion: 'x'.repeat(201)}, {direccion: 1}, {creado: 'hoy'}, {tipo: 'otro'}])
    await assertFails(ref.set({...punto(), ...cambio}));
  for (const campo of Object.keys(punto())) {
    const incompleto = punto(); delete incompleto[campo]; await assertFails(ref.set(incompleto));
  }
  for (const malo of ['sin-prefijo', 'punto:', 'punto:corto', 'punto:Abc1234567890123456_', 'punto:Abc123456789012345678'])
    await assertFails(de('A').doc(`usuarios/A/favoritos/${malo}`).set(punto()));
  await assertSucceeds(ref.set({...punto(), nombre: 'x'.repeat(40), lat: -90, lon: -180, direccion: 'x'.repeat(200)}));
  await assertSucceeds(ref.set({...punto(), nombre: 'x', lat: 90, lon: 180, direccion: ''}));
  await assertFails(ref.update({extra: true}));
});
test('favoritos puntos: ajenos, anónimos y subcolecciones denegados', async () => {
  const ruta = 'usuarios/A/favoritos/punto:Abc12345678901234567';
  await assertSucceeds(de('A').doc(ruta).set(punto()));
  for (const db of [de('B'), sinSesion()]) {
    await todoDenegado(db, ruta);
    await assertFails(db.doc(ruta).set(punto()));
  }
  await assertFails(de('A').doc(`${ruta}/notas/y`).set({texto: 'no'}));
});
