using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PriceMap.Aplicacion
{
    /// <summary>Un lugar vigilado (historia 7.3): «usuarios/&lt;uid&gt;/vigilados/&lt;lugarId&gt;».</summary>
    public sealed class Vigilado
    {
        public string LugarId { get; }
        /// <summary>Huella del precio la última vez que se miró (<see cref="PriceMap.Dominio.HuellaPrecio"/>); vacía = sin precio.</summary>
        public string Huella { get; }
        /// <summary>Nombre del lugar al activar el aviso (para la lista aunque el lugar ya no esté).</summary>
        public string Nombre { get; }
        /// <summary>Cuándo se activó (UTC); null mientras el servidor no ha puesto su hora.</summary>
        public DateTime? Creado { get; }

        public Vigilado(string lugarId, string huella, string nombre, DateTime? creado = null)
        {
            LugarId = lugarId; Huella = huella ?? ""; Nombre = nombre ?? ""; Creado = creado;
        }

        public Vigilado ConHuella(string huella) => new Vigilado(LugarId, huella, Nombre, Creado);
    }

    /// <summary>Lo que llega de la escucha: los vigilados legibles y todos los ids (también los mal formados, para borrarlos con la cuenta).</summary>
    public sealed class LecturaVigilados
    {
        public IReadOnlyList<Vigilado> Vigilados { get; }
        public IReadOnlyList<string> Ids { get; }
        public LecturaVigilados(IReadOnlyList<Vigilado> vigilados, IReadOnlyList<string> ids) { Vigilados = vigilados; Ids = ids; }
    }

    /// <summary>Puerto de los lugares vigilados (historia 7.3, «Avísame si cambia»).</summary>
    public interface IVigilados
    {
        /// <summary>Avisa con los vigilados del usuario y con cada cambio (también los propios, al momento), hasta Dispose.</summary>
        IDisposable Escuchar(string uid, Action<Resultado<LecturaVigilados>> alCambiar);

        /// <summary>Activa el aviso (documento nuevo; «creado» lo pone el servidor).</summary>
        Task<Resultado<bool>> Guardar(string uid, Vigilado vigilado);

        /// <summary>Pone al día solo la huella de un vigilado.</summary>
        Task<Resultado<bool>> PonerHuella(string uid, string lugarId, string huella);

        /// <summary>Desactiva el aviso.</summary>
        Task<Resultado<bool>> Quitar(string uid, string lugarId);
    }
}
