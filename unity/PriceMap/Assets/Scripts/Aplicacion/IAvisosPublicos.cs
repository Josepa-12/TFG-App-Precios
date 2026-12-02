using System;
using System.Collections.Generic;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Puerto de los avisos públicos de un lugar (historia 7.2): <c>lugares/&lt;id&gt;/avisos</c>, sin autor. Solo lee (AD-3).
    /// La lectura es pública: no hace falta usuario ni sesión.
    /// </summary>
    public interface IAvisosPublicos
    {
        /// <summary>
        /// Avisa con los avisos del lugar (los documentos ilegibles no llegan) y con cada cambio, en el hilo principal, hasta
        /// Dispose. Tras un fallo ya no avisa más. Puede avisar antes de devolver.
        /// </summary>
        IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<Aviso>>> alCambiar);
    }
}
