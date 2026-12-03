using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>
    /// Puerto de las declaraciones del negocio (historia 8.3): <c>lugares/&lt;id&gt;/declaraciones/&lt;conceptoId&gt;</c>, un
    /// documento por concepto. Leer es público; escribir solo lo permite el dueño verificado (reglas de Firestore).
    /// </summary>
    public interface IDeclaraciones
    {
        /// <summary>
        /// Avisa con las declaraciones del lugar (las ilegibles o que no valen no llegan) y con cada cambio, en el hilo
        /// principal, hasta Dispose. Tras un fallo ya no avisa más. Puede avisar antes de devolver.
        /// </summary>
        IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<ConceptoDeclarado>>> alCambiar);

        /// <summary>Escribe (crea o rehace) el documento del concepto; <c>actualizado</c> lo pone el servidor. Termina al confirmarlo este.</summary>
        Task<Resultado<bool>> Guardar(string lugarId, ConceptoDeclarado concepto);

        /// <summary>Borra el documento del concepto.</summary>
        Task<Resultado<bool>> Borrar(string lugarId, string conceptoId);
    }
}
