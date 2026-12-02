export const nombres = ['visita_verificada', 'pregunta_respondida', 'pregunta_aplazada',
  'aporte_creado', 'confirmacion', 'compra_tienda'];

export function limitesFechas({ desde, hasta } = {}) {
  function convertir(valor) {
    if (valor === undefined) return undefined;
    const fecha = new Date(`${valor}T00:00:00.000Z`);
    if (!/^\d{4}-\d{2}-\d{2}$/.test(valor) || !Number.isFinite(fecha.getTime()) ||
        fecha.toISOString().slice(0, 10) !== valor) throw new Error('Fecha inválida: use AAAA-MM-DD.');
    return fecha.getTime();
  }
  const inicio = convertir(desde);
  const ultimoDia = convertir(hasta);
  if (inicio !== undefined && ultimoDia !== undefined && inicio > ultimoDia)
    throw new Error('--desde no puede ser posterior a --hasta.');
  return { inicio, fin: ultimoDia === undefined ? undefined : ultimoDia + 86400000 };
}

// Entrada normalizada: participante, fecha_iso y los campos públicos del evento.
export function filtrarEventos(eventos, opciones = {}) {
  const { inicio, fin } = limitesFechas(opciones);
  return eventos.filter(evento => {
    const instante = Date.parse(evento.fecha_iso);
    if (!Number.isFinite(instante)) throw new Error('Evento sin fecha válida.');
    return (inicio === undefined || instante >= inicio) && (fin === undefined || instante < fin);
  }).sort((a, b) => Date.parse(a.fecha_iso) - Date.parse(b.fecha_iso));
}

const dividir = (numerador, denominador) => denominador ? numerador / denominador : 'n/d';

function resumir(eventos) {
  const eventosPorTipo = Object.fromEntries(nombres.map(nombre =>
    [nombre, eventos.filter(evento => evento.nombre === nombre).length]));
  const conFrescura = eventos.filter(evento =>
    ['confirmacion', 'aporte_creado'].includes(evento.nombre) &&
    ['al_dia', 'podria_haber_cambiado', 'antiguo'].includes(evento.frescura));
  const alDia = conFrescura.filter(evento => evento.frescura === 'al_dia').length;
  const confirmacionesAntiguas = eventos.filter(evento =>
    evento.nombre === 'confirmacion' && evento.frescura === 'antiguo').length;
  return { eventos: eventos.length, eventosPorTipo,
    desde: eventos[0]?.fecha_iso ?? 'n/d', hasta: eventos.at(-1)?.fecha_iso ?? 'n/d',
    sm2: dividir(eventosPorTipo.aporte_creado, eventosPorTipo.visita_verificada),
    compras: eventosPorTipo.compra_tienda, conFrescura: conFrescura.length, alDia,
    sm4: dividir(alDia, conFrescura.length),
    confirmaciones: eventosPorTipo.confirmacion, confirmacionesAntiguas,
    sm3b: dividir(confirmacionesAntiguas, eventosPorTipo.confirmacion) };
}

export function calcularMetricas(eventos, opciones = {}) {
  const filtrados = filtrarEventos(eventos, opciones);
  const identificadores = [...new Set(filtrados.map(evento => evento.participante))].sort();
  const participantes = identificadores.map(participante => ({ participante,
    ...resumir(filtrados.filter(evento => evento.participante === participante)) }));
  const compradores = participantes.filter(participante => participante.compras > 0).length;
  return { ...resumir(filtrados), numeroParticipantes: participantes.length, compradores,
    sm3: dividir(compradores, participantes.length), participantes };
}
