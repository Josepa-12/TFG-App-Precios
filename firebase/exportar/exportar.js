import { readFile, mkdir, writeFile } from 'node:fs/promises';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { calcularMetricas, filtrarEventos, limitesFechas, nombres } from './metricas.js';

function argumentos(entrada) {
  const opciones = {};
  for (let indice = 0; indice < entrada.length; indice += 2) {
    const nombre = entrada[indice];
    if (!['--clave', '--salida', '--desde', '--hasta'].includes(nombre) ||
        !entrada[indice + 1] || entrada[indice + 1].startsWith('--') || nombre.slice(2) in opciones)
      throw new Error('Uso: node exportar.js [--clave ruta.json] --salida carpeta [--desde AAAA-MM-DD] [--hasta AAAA-MM-DD]');
    opciones[nombre.slice(2)] = entrada[indice + 1];
  }
  if (!opciones.clave && !process.env.FIRESTORE_EMULATOR_HOST)
    throw new Error('Falta --clave <ruta.json> o FIRESTORE_EMULATOR_HOST para usar el emulador.');
  if (!opciones.salida) throw new Error('Falta --salida <carpeta>.');
  limitesFechas(opciones);
  return opciones;
}

function csv(filas) {
  return '\uFEFF' + filas.map(fila => fila.map(valor =>
    `"${String(valor ?? '').replaceAll('"', '""')}"`).join(';')).join('\r\n') + '\r\n';
}

const porcentaje = valor => valor === 'n/d' ? valor : `${(valor * 100).toFixed(2)} %`;

export async function exportar(entrada) {
  const opciones = argumentos(entrada);
  const { initializeApp, cert, deleteApp } = await import('firebase-admin/app');
  const { getFirestore, FieldPath } = await import('firebase-admin/firestore');
  const aplicacion = initializeApp(process.env.FIRESTORE_EMULATOR_HOST
    ? { projectId: process.env.GCLOUD_PROJECT || 'demo-pricemap' }
    : { credential: cert(JSON.parse(await readFile(opciones.clave, 'utf8'))) });
  try {
    const base = getFirestore(aplicacion);
    // Los límites de ruta se aplican en el servidor: nunca se descargan eventos de usuarios/.
    const instantanea = await base.collectionGroup('eventos').orderBy(FieldPath.documentId())
      .startAt(base.doc('evaluacion/!')).endBefore(base.doc('evaluacion0/!')).get();
    const eventos = filtrarEventos(instantanea.docs.flatMap(documento => {
      const partes = documento.ref.path.split('/');
      if (partes.length !== 4 || partes[0] !== 'evaluacion' || partes[2] !== 'eventos') return [];
      if (!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/.test(partes[1]))
        throw new Error('Identificador de participante inválido en evaluacion/.');
      const datos = documento.data();
      if (!nombres.includes(datos.nombre) || typeof datos.creado?.toDate !== 'function')
        throw new Error('Evento de evaluación con nombre o fecha inválidos.');
      return [{ participante: partes[1], fecha_iso: datos.creado.toDate().toISOString(),
        nombre: datos.nombre, plantilla: datos.plantilla, frescura: datos.frescura,
        tipoAporte: datos.tipoAporte, cosmeticoId: datos.cosmeticoId }];
    }), opciones);
    const resumen = calcularMetricas(eventos);
    const prefijos = resumen.participantes.map(fila => fila.participante.slice(0, 8));
    if (new Set(prefijos).size !== prefijos.length)
      throw new Error('Dos participantes comparten id8; no se exporta para evitar sobrescribirlos.');
    await mkdir(opciones.salida, { recursive: true });
    const columnas = ['fecha_iso', 'nombre', 'plantilla', 'frescura', 'tipoAporte', 'cosmeticoId'];
    for (const participante of resumen.participantes) {
      const filas = eventos.filter(evento => evento.participante === participante.participante);
      await writeFile(resolve(opciones.salida, `participante-${participante.participante.slice(0, 8)}.csv`),
        csv([columnas, ...filas.map(evento => columnas.map(columna => evento[columna]))]));
    }
    const cabecera = ['ambito', 'participantes', 'eventos', 'desde', 'hasta', 'SM-2', 'SM-3',
      'compradores', 'compras', 'con_frescura', 'al_dia', 'SM-4', 'confirmaciones',
      'confirmaciones_antiguas', 'SM-3b', ...nombres];
    const filaResumen = (ambito, fila, cantidad, sm3, compradores) => [ambito, cantidad,
      fila.eventos, fila.desde, fila.hasta, porcentaje(fila.sm2), porcentaje(sm3), compradores,
      fila.compras, fila.conFrescura, fila.alDia, porcentaje(fila.sm4), fila.confirmaciones,
      fila.confirmacionesAntiguas, porcentaje(fila.sm3b), ...nombres.map(nombre => fila.eventosPorTipo[nombre])];
    const filas = [filaResumen('global', resumen, resumen.numeroParticipantes, resumen.sm3, resumen.compradores),
      ...resumen.participantes.map(fila => filaResumen(fila.participante.slice(0, 8), fila, 1,
        fila.compras > 0 ? 1 : 0, fila.compras > 0 ? 1 : 0))];
    await writeFile(resolve(opciones.salida, 'resumen.csv'), csv([cabecera, ...filas]));
    await writeFile(resolve(opciones.salida, 'resumen.md'),
      `# Evaluación de PriceMap\n\nFiltro UTC inclusivo: ${opciones.desde ?? 'sin inicio'} → ${opciones.hasta ?? 'sin fin'}.\n\n` +
      'Participantes: instalaciones con eventos en el periodo. Tasas sin denominador: n/d.\n\n' +
      'SM-2: aportes / visitas. SM-3: compradores / participantes. SM-3b: confirmaciones de un precio antiguo / confirmaciones. SM-4: eventos al_dia / eventos con frescura; excluye sin_precio.\n\n' +
      `| ${cabecera.join(' | ')} |\n| ${cabecera.map(() => '---').join(' | ')} |\n` +
      filas.map(fila => `| ${fila.join(' | ')} |`).join('\n') + '\n');
    console.log(`Exportación completada: ${resumen.numeroParticipantes} participantes, ${resumen.eventos} eventos.`);
  } finally {
    await deleteApp(aplicacion);
  }
}

export async function ejecutar(entrada, escribirError = console.error) {
  try {
    await exportar(entrada);
    return 0;
  } catch (error) {
    escribirError(`Error de exportación: ${error.message}`);
    return 1;
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  process.exitCode = await ejecutar(process.argv.slice(2));
}
