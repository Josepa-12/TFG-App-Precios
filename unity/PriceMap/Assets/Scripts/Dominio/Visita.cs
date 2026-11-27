using System;
using System.Globalization;

namespace PriceMap.Dominio
{
    /// <summary>Estado de una visita (historias 4.1 y 4.3): los cuatro que aceptan las reglas.</summary>
    public enum EstadoVisita { Nueva, Pendiente, Respondida, Descartada }

    public sealed class Visita
    {
        public string LugarId { get; }
        public string Fecha { get; }
        public string Id => LugarId + "_" + Fecha;
        /// <summary>Cuándo se creó (UTC); al crearla, «ahora» del móvil; leída, la hora del servidor. Null si falta.</summary>
        public DateTime? Creado { get; }
        public EstadoVisita Estado { get; }
        public bool AporteHecho { get; }
        public string AporteId { get; }

        public Visita(string lugarId, DateTime ahora, EstadoVisita estado = EstadoVisita.Nueva)
        {
            LugarId = lugarId;
            var utc = ahora.ToUniversalTime();
            Fecha = utc.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            Creado = utc;
            Estado = estado;
        }

        /// <summary>Una visita leída del servidor: la fecha sale del id del documento (puede ser la de ayer, 4.1).</summary>
        public Visita(string lugarId, string fecha, DateTime? creado, EstadoVisita estado, bool aporteHecho, string aporteId = null)
        {
            LugarId = lugarId; Fecha = fecha; Creado = creado?.ToUniversalTime(); Estado = estado; AporteHecho = aporteHecho; AporteId = aporteId;
        }

        /// <summary>Texto del estado tal como se guarda («nueva», «pendiente»…).</summary>
        public static string Texto(EstadoVisita estado) => estado switch
        {
            EstadoVisita.Pendiente => "pendiente",
            EstadoVisita.Respondida => "respondida",
            EstadoVisita.Descartada => "descartada",
            _ => "nueva",
        };

        /// <summary>El estado guardado; false si no es uno de los cuatro.</summary>
        public static bool Leer(string texto, out EstadoVisita estado)
        {
            switch (texto)
            {
                case "nueva": estado = EstadoVisita.Nueva; return true;
                case "pendiente": estado = EstadoVisita.Pendiente; return true;
                case "respondida": estado = EstadoVisita.Respondida; return true;
                case "descartada": estado = EstadoVisita.Descartada; return true;
                default: estado = EstadoVisita.Nueva; return false;
            }
        }
    }
}
