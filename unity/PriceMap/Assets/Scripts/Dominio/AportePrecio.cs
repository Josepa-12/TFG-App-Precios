using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Lo que pagó un cliente según su aporte público (historia 4.10): fijo (un importe) o tramo de gasto por persona
    /// (mínimo y máximo; máximo nulo = abierto, «Más de 50 €»). Sin autor. Solo entra en el cálculo (AD-3).
    /// </summary>
    public sealed class AportePrecio
    {
        /// <summary>Concepto, o variante con la forma <c>concepto@variante</c>.</summary>
        public string ConceptoId { get; }
        /// <summary>True si es un tramo; false si es un importe fijo.</summary>
        public bool EsTramo { get; }
        /// <summary>Importe del aporte fijo (0 en un tramo).</summary>
        public int ImporteCent { get; }
        /// <summary>Mínimo del tramo (0 en un aporte fijo).</summary>
        public int MinCent { get; }
        /// <summary>Máximo del tramo (null = abierto; también null en un aporte fijo).</summary>
        public int? MaxCent { get; }
        /// <summary>Fecha del servidor (UTC) en que se creó.</summary>
        public DateTime Creado { get; }

        AportePrecio(string conceptoId, bool esTramo, int importeCent, int minCent, int? maxCent, DateTime creado)
        {
            ConceptoId = conceptoId;
            EsTramo = esTramo;
            ImporteCent = importeCent;
            MinCent = minCent;
            MaxCent = maxCent;
            Creado = creado;
        }

        public static AportePrecio Fijo(string conceptoId, int importeCent, DateTime creado) =>
            new AportePrecio(conceptoId, false, importeCent, 0, null, creado);

        public static AportePrecio Tramo(string conceptoId, int minCent, int? maxCent, DateTime creado) =>
            new AportePrecio(conceptoId, true, 0, minCent, maxCent, creado);

        /// <summary>
        /// Con concepto, importes positivos y hasta el tope (<see cref="ParametrosNegocio.AporteMaximoCent"/>) y, en un
        /// tramo cerrado, mínimo ≤ máximo (lo que no cumple, no cuenta). El mínimo de un tramo puede ser 0 («Menos de 10 €»).
        /// </summary>
        public bool EsValido => !string.IsNullOrWhiteSpace(ConceptoId) && (EsTramo
            ? MinCent >= 0 && MinCent <= ParametrosNegocio.AporteMaximoCent
              && (MaxCent == null || (MaxCent >= MinCent && EnTope(MaxCent.Value)))
            : EnTope(ImporteCent));

        static bool EnTope(int cent) => cent > 0 && cent <= ParametrosNegocio.AporteMaximoCent;

        /// <summary>
        /// Los aportes de exactamente ese concepto o variante: los del concepto no cuentan para la variante ni al revés.
        /// </summary>
        public static IReadOnlyList<AportePrecio> De(IEnumerable<AportePrecio> aportes, string conceptoId)
        {
            var lista = new List<AportePrecio>();
            if (aportes == null) return lista;
            foreach (var a in aportes)
                if (a != null && string.Equals(a.ConceptoId, conceptoId, StringComparison.Ordinal)) lista.Add(a);
            return lista;
        }
    }
}
