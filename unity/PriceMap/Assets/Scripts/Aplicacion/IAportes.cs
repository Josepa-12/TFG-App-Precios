using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;
namespace PriceMap.Aplicacion
{
    public interface IAportes
    {
        Task<Resultado<bool>> Crear(string uid, Visita visita, Aporte aporte);
        Task<Resultado<bool>> Valorar(string uid, Visita visita, Valoracion valoracion);
        /// <summary>
        /// 4.11: como <see cref="Crear(string, Visita, Aporte)"/>, y en el mismo lote suma la recompensa a «usuarios/&lt;uid&gt;»
        /// (solo cuenta si el servidor acepta el lote). Por defecto, sin recompensa.
        /// </summary>
        Task<Resultado<bool>> Crear(string uid, Visita visita, Aporte aporte, Recompensa recompensa) => Crear(uid, visita, aporte);
        /// <summary>4.11: como <see cref="Valorar(string, Visita, Valoracion)"/>, con la recompensa en el mismo lote.</summary>
        Task<Resultado<bool>> Valorar(string uid, Visita visita, Valoracion valoracion, Recompensa recompensa) =>
            Valorar(uid, visita, valoracion);
        /// <summary>
        /// 4.9b: escucha las copias privadas de los aportes del usuario, con cuáles siguen por enviar, hasta Dispose; tras un
        /// fallo deja de avisar. Por defecto no escucha nada (null).
        /// </summary>
        IDisposable EscucharPendientes(string uid, Action<Resultado<IReadOnlyList<CopiaAporte>>> alCambiar) => null;
    }

    /// <summary>4.9b: copia privada de un aporte. Aporte es null si no se puede rehacer.</summary>
    public sealed class CopiaAporte
    {
        public string Id { get; }
        public Aporte Aporte { get; }
        /// <summary>El servidor aún no la ha confirmado (sigue en la cola de Firestore).</summary>
        public bool PorEnviar { get; }
        /// <summary>6.1: cuándo se creó (UTC, hora del servidor); null si aún no la ha puesto el servidor (en cola) o falta.</summary>
        public DateTime? Creado { get; }
        public CopiaAporte(string id, Aporte aporte, bool porEnviar, DateTime? creado = null)
        { Id = id; Aporte = aporte; PorEnviar = porEnviar; Creado = creado?.ToUniversalTime(); }
    }
}
