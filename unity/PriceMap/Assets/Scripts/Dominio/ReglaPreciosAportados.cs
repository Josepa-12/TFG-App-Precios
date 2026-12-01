using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>Un importe que ya aportaron otros clientes y cuántas veces (historia 4.10, parte 3).</summary>
    public readonly struct PrecioAportado
    {
        public int ImporteCent { get; }
        public int Veces { get; }

        public PrecioAportado(int importeCent, int veces)
        {
            ImporteCent = importeCent;
            Veces = veces;
        }
    }

    /// <summary>
    /// Pastillas del paso «otro precio» (historia 4.10, parte 3; FR25): los importes fijos más repetidos de un concepto o
    /// variante en los aportes públicos del lugar dentro de la ventana de <see cref="ParametrosNegocio.VentanaAportesDias"/>.
    /// Basta un aporte para que un importe salga. Puro: nada se guarda.
    /// </summary>
    public static class ReglaPreciosAportados
    {
        // Igual que CalculadoraPrecio: las fechas se comparan en UTC
        static DateTime Comparable(DateTime t) => t.Kind == DateTimeKind.Local ? t.ToUniversalTime() : t;

        /// <summary>
        /// Como mucho <see cref="ParametrosNegocio.PastillasMaximo"/> importes: más veces primero; a igualdad, el del
        /// aporte más reciente (una fecha futura cuenta como «ahora»); después, el importe menor. Solo aportes fijos y
        /// válidos con ese id exacto (<see cref="AportePrecio.De"/>); los tramos no cuentan.
        /// </summary>
        public static IReadOnlyList<PrecioAportado> MasRepetidos(IEnumerable<AportePrecio> aportes, string conceptoId, DateTime ahora)
        {
            var resultado = new List<PrecioAportado>();
            if (aportes == null || string.IsNullOrWhiteSpace(conceptoId)) return resultado;

            var ahoraComparable = Comparable(ahora);
            var limite = ahoraComparable.AddDays(-ParametrosNegocio.VentanaAportesDias);
            var grupos = new Dictionary<int, (int veces, DateTime reciente)>();
            foreach (var a in AportePrecio.De(aportes, conceptoId))
            {
                if (a.EsTramo || !a.EsValido) continue;
                var creado = Comparable(a.Creado);
                if (creado < limite) continue;
                if (creado > ahoraComparable) creado = ahoraComparable;
                grupos[a.ImporteCent] = grupos.TryGetValue(a.ImporteCent, out var g)
                    ? (g.veces + 1, creado > g.reciente ? creado : g.reciente)
                    : (1, creado);
            }

            var orden = new List<(int importe, int veces, DateTime reciente)>();
            foreach (var par in grupos) orden.Add((par.Key, par.Value.veces, par.Value.reciente));
            orden.Sort((x, y) =>
            {
                int c = y.veces.CompareTo(x.veces);
                if (c != 0) return c;
                c = y.reciente.CompareTo(x.reciente);
                return c != 0 ? c : x.importe.CompareTo(y.importe);
            });
            for (int i = 0; i < orden.Count && i < ParametrosNegocio.PastillasMaximo; i++)
                resultado.Add(new PrecioAportado(orden[i].importe, orden[i].veces));
            return resultado;
        }
    }
}
