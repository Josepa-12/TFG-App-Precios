using System.Collections.Generic;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>Puerto del catálogo de conceptos sugeridos para el primer precio (historia 4.7).</summary>
    public interface ICatalogoConceptos
    {
        /// <summary>
        /// Los sugeridos del tipo del lugar; si el tipo no está, el grupo por defecto de su plantilla.
        /// Hostelería: lista vacía (va por tramos). Nunca lanza.
        /// </summary>
        IReadOnlyList<ConceptoSugerido> Sugeridos(string tipo, Plantilla plantilla);
    }
}
