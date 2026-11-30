using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>Tramo de gasto por persona en hostelería, en céntimos; sin textos (la pantalla los pone).
    /// Las reglas de Firestore aceptan exactamente estos cinco pares.</summary>
    public sealed class TramoGasto
    {
        public const string ConceptoGasto = "gasto-persona";
        public int MinCent { get; }
        /// <summary>Nulo en el último tramo («Más de 50 €»).</summary>
        public int? MaxCent { get; }
        TramoGasto(int min, int? max) { MinCent = min; MaxCent = max; }

        public static IReadOnlyList<TramoGasto> Todos { get; } = new[]
        {
            new TramoGasto(0, 1000), new TramoGasto(1000, 2000), new TramoGasto(2000, 3000),
            new TramoGasto(3000, 5000), new TramoGasto(5000, null),
        };

        public static bool Existe(int min, int? max)
        {
            foreach (var t in Todos) if (t.MinCent == min && t.MaxCent == max) return true;
            return false;
        }
    }
}
