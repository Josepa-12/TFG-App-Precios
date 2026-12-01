using System;
using System.Collections.Generic;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Puerto de los aportes públicos de un lugar (historia 4.10, parte 2): <c>lugares/&lt;id&gt;/aportes</c>, sin autor. Solo
    /// lee: nunca escribe nada (AD-3). La lectura es pública: no hace falta usuario ni sesión.
    /// </summary>
    public interface IAportesPublicos
    {
        /// <summary>
        /// Avisa con los aportes del lugar (los documentos ilegibles no llegan) y con cada cambio, en el hilo principal,
        /// hasta Dispose. Tras un fallo ya no avisa más. Puede avisar antes de devolver.
        /// </summary>
        IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<AportePrecio>>> alCambiar);
    }
}
