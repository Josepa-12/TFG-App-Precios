using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;
namespace PriceMap.Aplicacion
{
    /// <summary>Un local dado de alta por su dueño (historia 8.2): el lugar y quién lo dio de alta.</summary>
    public sealed class LugarAlta
    {
        public Lugar Lugar { get; }
        public string Dueno { get; }
        public LugarAlta(Lugar lugar, string dueno) { Lugar = lugar ?? throw new ArgumentNullException(nameof(lugar)); Dueno = dueno; }
    }

    /// <summary>Puerto de los locales dados de alta (8.2): escribir el lote y escuchar los que hay.</summary>
    public interface IAltas
    {
        /// <summary>Un lote: el lugar, su propiedad pendiente, el espejo del dueño y el contador de altas. Termina al confirmar el servidor.</summary>
        Task<Resultado<bool>> Crear(string uid, LugarAlta alta, string correo);
        /// <summary>Avisa con todos los locales dados de alta (también los aún por enviar) y con cada cambio, hasta Dispose.</summary>
        IDisposable Escuchar(Action<Resultado<IReadOnlyList<LugarAlta>>> alCambiar);
    }
}
