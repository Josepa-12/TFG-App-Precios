using System;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Pregunta de llegada (historia 4.3, FR23 y FR29), pura: cuándo una visita espera respuesta, cuándo pasa a pendiente
    /// y cuándo caduca. Las horas en UTC; «ahora» lo da quien llama.
    /// </summary>
    public static class ReglaPreguntas
    {
        public static readonly TimeSpan Espera = TimeSpan.FromMinutes(ParametrosNegocio.PreguntaMinutosEspera);
        public static readonly TimeSpan Caducidad = TimeSpan.FromHours(ParametrosNegocio.VisitaHorasCaducidad);

        /// <summary>Cuándo sale la notificación de una visita creada en ese momento.</summary>
        public static DateTime Aviso(DateTime creado) => creado.ToUniversalTime() + Espera;

        /// <summary>Aún se puede contestar: sin aporte, nueva o pendiente y con menos de 7 días desde que se creó.</summary>
        public static bool Abierta(Visita v, DateTime ahora) =>
            v != null && !v.AporteHecho && v.Creado.HasValue
            && (v.Estado == EstadoVisita.Nueva || v.Estado == EstadoVisita.Pendiente)
            && ahora.ToUniversalTime() < v.Creado.Value + Caducidad;

        /// <summary>Nueva con la hora de espera ya pasada (y sin caducar): hay que guardarla como pendiente.</summary>
        public static bool PasaAPendiente(Visita v, DateTime ahora) =>
            Abierta(v, ahora) && v.Estado == EstadoVisita.Nueva && ahora.ToUniversalTime() >= Aviso(v.Creado.Value);

        /// <summary>Está en la lista de pendientes: pendiente, o nueva pasada la hora de espera; sin caducar ni aporte.</summary>
        public static bool EsPendiente(Visita v, DateTime ahora) =>
            Abierta(v, ahora) && (v.Estado == EstadoVisita.Pendiente || ahora.ToUniversalTime() >= Aviso(v.Creado.Value));
    }
}
