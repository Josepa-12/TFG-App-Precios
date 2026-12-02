import { test as prueba } from 'node:test';
import assert from 'node:assert/strict';
import { calcularMetricas, filtrarEventos } from './metricas.js';
import { ejecutar } from './exportar.js';

const evento = (participante, nombre, campos = {}) => ({ participante, nombre,
  fecha_iso: '2026-12-02T12:00:00.000Z', ...campos });
const repetir = (cantidad, participante, nombre, campos) =>
  Array.from({ length: cantidad }, () => evento(participante, nombre, campos));

prueba('Matriz: dos participantes, SM-2 global 50 %, A 75 % y B 0 %', () => {
  const resultado = calcularMetricas([...repetir(4, 'A', 'visita_verificada'),
    ...repetir(3, 'A', 'aporte_creado'), ...repetir(2, 'B', 'visita_verificada')]);
  assert.equal(resultado.sm2, 0.5);
  assert.deepEqual(resultado.participantes.map(fila => fila.sm2), [0.75, 0]);
  assert.equal(resultado.numeroParticipantes, 2);
});

prueba('Matriz: tienda, A compra una vez y B ninguna, SM-3 50 %', () => {
  const resultado = calcularMetricas([evento('A', 'compra_tienda'), evento('B', 'pregunta_aplazada')]);
  assert.equal(resultado.sm3, 0.5);
  assert.deepEqual(resultado.participantes.map(fila => fila.compras), [1, 0]);
});

prueba('Matriz: seis confirmaciones al día de ocho, SM-4 75 %', () => {
  assert.equal(calcularMetricas([...repetir(6, 'A', 'confirmacion', { frescura: 'al_dia' }),
    ...repetir(2, 'A', 'confirmacion', { frescura: 'antiguo' })]).sm4, 0.75);
});

prueba('Matriz: participante solo con compras, SM-2 n/d', () => {
  const resultado = calcularMetricas([evento('A', 'compra_tienda')]);
  assert.equal(resultado.sm2, 'n/d');
  assert.equal(resultado.participantes[0].sm2, 'n/d');
});

prueba('Matriz: --desde incluye desde medianoche UTC', () => {
  const eventos = [evento('A', 'visita_verificada', { fecha_iso: '2026-12-01T23:59:59.999Z' }),
    evento('B', 'compra_tienda', { fecha_iso: '2026-12-02T00:00:00.000Z' })];
  const resultado = calcularMetricas(eventos, { desde: '2026-12-02' });
  assert.equal(resultado.eventos, 1);
  assert.equal(resultado.participantes[0].participante, 'B');
});

prueba('Matriz: sin clave ni emulador, mensaje claro y salida 1', async () => {
  const anterior = process.env.FIRESTORE_EMULATOR_HOST;
  delete process.env.FIRESTORE_EMULATOR_HOST;
  try {
    const mensajes = [];
    const codigo = await ejecutar(['--salida', 'sin-crear'], mensaje => mensajes.push(mensaje));
    assert.equal(codigo, 1);
    assert.match(mensajes.join('\n'), /Falta --clave.*FIRESTORE_EMULATOR_HOST/);
  } finally {
    if (anterior !== undefined) process.env.FIRESTORE_EMULATOR_HOST = anterior;
  }
});

prueba('Rango de fechas inclusivo, orden y participantes limitados al periodo', () => {
  const eventos = ['2026-12-03T00:00:00.000Z', '2026-12-02T23:59:59.999Z',
    '2026-12-01T00:00:00.000Z', '2026-11-30T23:59:59.999Z']
    .map((fecha_iso, indice) => evento(String(indice), 'visita_verificada', { fecha_iso }));
  const resultado = calcularMetricas(eventos, { desde: '2026-12-01', hasta: '2026-12-02' });
  assert.equal(resultado.numeroParticipantes, 2);
  assert.equal(resultado.desde, '2026-12-01T00:00:00.000Z');
  assert.equal(resultado.hasta, '2026-12-02T23:59:59.999Z');
});

prueba('Participante con aporte sin visitas conserva SM-2 n/d', () => {
  assert.equal(calcularMetricas([evento('A', 'aporte_creado')]).participantes[0].sm2, 'n/d');
});

prueba('SM-4 incluye aportes, excluye sin_precio y no deduplica confirmaciones', () => {
  const resultado = calcularMetricas([evento('A', 'confirmacion', { frescura: 'al_dia' }),
    evento('A', 'aporte_creado', { frescura: 'al_dia' }),
    evento('A', 'aporte_creado', { frescura: 'podria_haber_cambiado' }),
    evento('A', 'aporte_creado', { frescura: 'sin_precio' })]);
  assert.equal(resultado.sm4, 2 / 3);
  assert.equal(resultado.conFrescura, 3);
});

prueba('SM-3b: dos de cuatro confirmaciones son de un precio antiguo, 50 %, global y por participante', () => {
  const resultado = calcularMetricas([
    ...repetir(2, 'A', 'confirmacion', { frescura: 'antiguo' }),
    ...repetir(1, 'A', 'confirmacion', { frescura: 'al_dia' }),
    evento('B', 'confirmacion', { frescura: 'podria_haber_cambiado' }),
    evento('B', 'aporte_creado', { frescura: 'antiguo' })]);
  assert.equal(resultado.sm3b, 0.5);
  assert.equal(resultado.confirmaciones, 4);
  assert.equal(resultado.confirmacionesAntiguas, 2);
  assert.deepEqual(resultado.participantes.map(fila => fila.sm3b), [2 / 3, 0]);
});

prueba('SM-3b: sin confirmaciones es n/d y respeta el filtro de fechas', () => {
  assert.equal(calcularMetricas([evento('A', 'aporte_creado', { frescura: 'antiguo' })]).sm3b, 'n/d');
  const resultado = calcularMetricas([
    evento('A', 'confirmacion', { frescura: 'antiguo', fecha_iso: '2026-12-01T10:00:00.000Z' }),
    evento('A', 'confirmacion', { frescura: 'al_dia', fecha_iso: '2026-12-02T10:00:00.000Z' })],
  { desde: '2026-12-02' });
  assert.equal(resultado.sm3b, 0);
  assert.equal(resultado.confirmaciones, 1);
});

prueba('Sin eventos, tasas n/d y contadores cero', () => {
  const resultado = calcularMetricas([]);
  assert.deepEqual([resultado.sm2, resultado.sm3, resultado.sm3b, resultado.sm4], ['n/d', 'n/d', 'n/d', 'n/d']);
  assert.equal(resultado.numeroParticipantes, 0);
  assert.ok(Object.values(resultado.eventosPorTipo).every(cantidad => cantidad === 0));
});

prueba('Rechaza fechas inexistentes y rangos invertidos', () => {
  assert.throws(() => filtrarEventos([], { desde: '2026-02-30' }), /Fecha inválida/);
  assert.throws(() => filtrarEventos([], { desde: '2026-12-03', hasta: '2026-12-02' }), /posterior/);
});
