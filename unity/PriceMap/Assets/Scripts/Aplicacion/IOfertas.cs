using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Puerto de las ofertas del negocio (historia 8.4): <c>lugares/&lt;id&gt;/ofertas/&lt;id&gt;</c>. Leer es público; crear y
    /// borrar solo lo permite el dueño verificado (reglas de Firestore). Una oferta no se modifica: se borra y se publica otra.
    /// </summary>
    public interface IOfertas
    {
        /// <summary>
        /// Avisa con las ofertas del lugar (las ilegibles no llegan) y con cada cambio, en el hilo principal, hasta Dispose.
        /// Tras un fallo ya no avisa más. Puede avisar antes de devolver.
        /// </summary>
        IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<Oferta>>> alCambiar);

        /// <summary>Crea la oferta; <c>creado</c> lo pone el servidor. Termina al confirmarlo este.</summary>
        Task<Resultado<bool>> Publicar(string lugarId, Oferta oferta);

        /// <summary>Borra la oferta.</summary>
        Task<Resultado<bool>> Borrar(string lugarId, string ofertaId);
    }
}
