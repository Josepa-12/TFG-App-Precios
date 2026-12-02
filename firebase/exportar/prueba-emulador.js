import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { mkdtemp, readdir, readFile, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve, dirname, basename } from 'node:path';
import { initializeApp, deleteApp } from 'firebase-admin/app';
import { getFirestore, Timestamp } from 'firebase-admin/firestore';
import { exportar } from './exportar.js';

assert.ok(process.env.FIRESTORE_EMULATOR_HOST, 'Debe estar definido FIRESTORE_EMULATOR_HOST.');

const temporal = resolve(tmpdir());
const salida = await mkdtemp(join(temporal, 'pricemap-exportar-'));
let aplicacion;
try {
  aplicacion = initializeApp({ projectId: process.env.GCLOUD_PROJECT || 'demo-pricemap' }, 'prueba-emulador');
  const base = getFirestore(aplicacion);
  const a = randomUUID();
  let b;
  do { b = randomUUID(); } while (a.slice(0, 8) === b.slice(0, 8));
  const fecha = '2026-12-02T12:00:00.000Z';
  const creado = Timestamp.fromDate(new Date(fecha));
  const lote = base.batch();
  const sembrar = (participante, nombre, campos = {}) => lote.set(
    base.collection('evaluacion').doc(participante).collection('eventos').doc(),
    { nombre, creado, ...campos });
  for (let i = 0; i < 4; i++) sembrar(a, 'visita_verificada');
  for (const frescura of ['al_dia', 'al_dia', 'antiguo']) sembrar(a, 'aporte_creado', { frescura });
  for (let i = 0; i < 2; i++) sembrar(b, 'visita_verificada');
  sembrar(b, 'compra_tienda', { cosmeticoId: 'sombrero_prueba' });
  const privado = 'MARCADOR_PRIVADO_USUARIOS';
  lote.set(base.doc('usuarios/x'), { nombre: privado, creado });
  // También ejercita la exclusión de eventos con el mismo nombre de colección.
  lote.set(base.collection('usuarios/x/eventos').doc(), {
    nombre: 'aporte_creado', creado, frescura: 'al_dia', plantilla: privado,
  });
  await lote.commit();

  await exportar(['--salida', salida]);

  const archivoA = `participante-${a.slice(0, 8)}.csv`;
  const archivoB = `participante-${b.slice(0, 8)}.csv`;
  const archivos = await readdir(salida);
  assert.deepEqual(archivos.sort(), [archivoA, archivoB, 'resumen.csv', 'resumen.md'].sort());
  const textos = Object.fromEntries(await Promise.all(archivos.map(async archivo =>
    [archivo, await readFile(join(salida, archivo), 'utf8')])));
  // El exportador entrecomilla todos los campos; estos datos no contienen saltos de línea.
  const leerCsv = texto => {
    const filas = texto.replace(/^\uFEFF/, '').trimEnd().split('\r\n')
      .map(linea => linea.slice(1, -1).split('";"').map(campo => campo.replaceAll('""', '"')));
    return filas.slice(1).map(fila => Object.fromEntries(filas[0].map((columna, i) => [columna, fila[i]])));
  };
  const resumen = leerCsv(textos['resumen.csv']);
  assert.equal(resumen.length, 3);
  const global = resumen.find(fila => fila.ambito === 'global');
  for (const [columna, esperado] of Object.entries({ participantes: '2', eventos: '10',
    visita_verificada: '6', aporte_creado: '3', compra_tienda: '1',
    'SM-2': '50.00 %', 'SM-3': '50.00 %', 'SM-4': '66.67 %', 'SM-3b': 'n/d', confirmaciones: '0',
    compradores: '1', compras: '1', con_frescura: '3', al_dia: '2', desde: fecha, hasta: fecha })) {
    assert.equal(global[columna], esperado, `Global: ${columna}`);
  }
  const filaA = resumen.find(fila => fila.ambito === a.slice(0, 8));
  const filaB = resumen.find(fila => fila.ambito === b.slice(0, 8));
  assert.equal(filaA['SM-2'], '75.00 %');
  assert.equal(filaB['SM-2'], '0.00 %');
  assert.equal(filaA['SM-3'], '0.00 %');
  assert.equal(filaB['SM-3'], '100.00 %');
  assert.equal(filaB['SM-4'], 'n/d');
  const eventosA = leerCsv(textos[archivoA]);
  const eventosB = leerCsv(textos[archivoB]);
  assert.equal(eventosA.length, 7);
  assert.equal(eventosB.length, 3);
  assert.deepEqual(eventosA.filter(e => e.nombre === 'aporte_creado').map(e => e.frescura).sort(),
    ['al_dia', 'al_dia', 'antiguo']);
  assert.equal(eventosB.find(e => e.nombre === 'compra_tienda').cosmeticoId, 'sombrero_prueba');
  assert.ok([...eventosA, ...eventosB].every(e => e.fecha_iso === fecha));
  for (const fila of resumen) {
    assert.ok(textos['resumen.md'].includes(`| ${Object.values(fila).join(' | ')} |`));
  }
  for (const texto of Object.values(textos)) {
    assert.ok(!texto.includes(privado), 'Se han exportado datos privados.');
    assert.ok(!texto.includes('usuarios/'), 'Se ha exportado una ruta de usuarios.');
  }
  console.log('Prueba del emulador superada: métricas, CSV, Markdown y exclusión de usuarios.');
} finally {
  try {
    if (aplicacion) await deleteApp(aplicacion);
  } finally {
    assert.equal(dirname(resolve(salida)), temporal);
    assert.ok(basename(salida).startsWith('pricemap-exportar-'));
    await rm(salida, { recursive: true, force: true });
  }
}
