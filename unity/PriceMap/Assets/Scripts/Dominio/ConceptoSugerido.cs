using System;
using System.Text.RegularExpressions;

namespace PriceMap.Dominio
{
    /// <summary>Concepto que se propone a quien da el primer precio de un sitio sin precios (historia 4.7).</summary>
    public sealed class ConceptoSugerido
    {
        public string Id { get; }
        public string Nombre { get; }
        public string Unidad { get; }

        public ConceptoSugerido(string id, string nombre, string unidad)
        {
            // Mismo patrón que las reglas de Firestore para conceptoId
            if (!Regex.IsMatch(id ?? "", @"\A[a-z0-9-]{1,60}\z") || string.IsNullOrWhiteSpace(nombre) || string.IsNullOrWhiteSpace(unidad))
                throw new ArgumentException("Concepto sugerido no válido.");
            Id = id; Nombre = nombre; Unidad = unidad;
        }
    }
}
