using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PriceMap.Dominio
{
    public enum EstadoGasto { Calculado, SinPrecio, Huerfana }

    /// <summary>
    /// Lo que cuesta un concepto en una parada (historia 9.2): el importe unitario del precio mostrado y por cuánto se
    /// multiplica (las personas o 1 si se cobra una vez por el grupo). Céntimos exactos; el máximo nulo es un rango abierto.
    /// </summary>
    public sealed class LineaGasto
    {
        public string ConceptoId { get; }
        public string Nombre { get; }
        /// <summary>Se cobra una vez para todo el grupo (pista, aparcamiento…).</summary>
        public bool PorGrupo { get; }
        public int Multiplicador { get; }
        public int UnitarioMinCent { get; }
        public int? UnitarioMaxCent { get; }
        /// <summary>El precio es «desde»: lo real puede ser mayor.</summary>
        public bool Desde { get; }
        public int MinCent { get; }
        public int? MaxCent { get; }

        public LineaGasto(string conceptoId, string nombre, bool porGrupo, int multiplicador, int unitarioMinCent, int? unitarioMaxCent, bool desde)
        {
            ConceptoId = conceptoId; Nombre = nombre ?? ""; PorGrupo = porGrupo; Multiplicador = multiplicador;
            UnitarioMinCent = unitarioMinCent; UnitarioMaxCent = unitarioMaxCent; Desde = desde;
            MinCent = CalculadoraPlan.Limitar((long)unitarioMinCent * multiplicador);
            MaxCent = unitarioMaxCent.HasValue ? CalculadoraPlan.Limitar((long)unitarioMaxCent.Value * multiplicador) : (int?)null;
        }

        /// <summary>Hay un máximo conocido distinto del mínimo.</summary>
        public bool EsRango => MaxCent.HasValue && MaxCent.Value != MinCent;
        public bool EsAbierto => !MaxCent.HasValue;
    }

    /// <summary>Gasto de una parada: la suma de sus líneas, o «sin precio» (punto, sin precios, «a consultar») o huérfana.</summary>
    public sealed class GastoParada
    {
        static readonly IReadOnlyList<LineaGasto> Ninguna = Array.Empty<LineaGasto>();

        public EstadoGasto Estado { get; }
        public IReadOnlyList<LineaGasto> Lineas { get; }
        public int MinCent { get; }
        /// <summary>Máximo de la parada; nulo = abierto («o más»).</summary>
        public int? MaxCent { get; }
        public bool Desde { get; }

        public GastoParada(EstadoGasto estado, IReadOnlyList<LineaGasto> lineas = null)
        {
            Estado = estado;
            Lineas = estado == EstadoGasto.Calculado && lineas != null ? lineas : Ninguna;
            long min = 0, max = 0; bool abierto = false;
            foreach (var l in Lineas)
            {
                min += l.MinCent;
                if (l.MaxCent.HasValue) max += l.MaxCent.Value; else abierto = true;
                Desde |= l.Desde;
            }
            MinCent = CalculadoraPlan.Limitar(min);
            MaxCent = abierto ? (int?)null : CalculadoraPlan.Limitar(max);
        }

        public static GastoParada SinPrecio => new GastoParada(EstadoGasto.SinPrecio);
        public static GastoParada Huerfana => new GastoParada(EstadoGasto.Huerfana);

        public bool TienePrecio => Estado == EstadoGasto.Calculado && Lineas.Count > 0;
        /// <summary>Alguna línea se multiplica por las personas.</summary>
        public bool PorPersona => Lineas.Any(l => !l.PorGrupo);
        /// <summary>Todas las líneas se cobran una vez para el grupo.</summary>
        public bool PorGrupo => Lineas.Count > 0 && Lineas.All(l => l.PorGrupo);
        public bool EsAbierto => TienePrecio && !MaxCent.HasValue;
    }

    /// <summary>Total del plan tal como se enseña y se guarda para el modo sin conexión (solo local).</summary>
    public readonly struct TotalPlan : IEquatable<TotalPlan>
    {
        public int MinCent { get; }
        /// <summary>Nulo = abierto («o más»).</summary>
        public int? MaxCent { get; }
        public bool Desde { get; }
        public int SinPrecio { get; }
        public int Personas { get; }

        public TotalPlan(int minCent, int? maxCent, bool desde, int sinPrecio, int personas)
        {
            MinCent = minCent; MaxCent = maxCent; Desde = desde; SinPrecio = sinPrecio; Personas = personas;
        }

        public bool Equals(TotalPlan o) => MinCent == o.MinCent && MaxCent == o.MaxCent && Desde == o.Desde && SinPrecio == o.SinPrecio && Personas == o.Personas;
        public override bool Equals(object obj) => obj is TotalPlan o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(MinCent, MaxCent, Desde, SinPrecio, Personas);

        /// <summary>«min;max;desde;sinPrecio;personas» (max vacío si es abierto).</summary>
        public string ACadena() => string.Join(";", MinCent.ToString(CultureInfo.InvariantCulture),
            MaxCent?.ToString(CultureInfo.InvariantCulture) ?? "", Desde ? "1" : "0",
            SinPrecio.ToString(CultureInfo.InvariantCulture), Personas.ToString(CultureInfo.InvariantCulture));

        /// <summary>Lee lo que escribió <see cref="ACadena"/>; null si no se entiende.</summary>
        public static TotalPlan? DeCadena(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return null;
            var p = texto.Split(';');
            if (p.Length != 5) return null;
            var c = CultureInfo.InvariantCulture;
            if (!int.TryParse(p[0], NumberStyles.None, c, out var min) || !int.TryParse(p[3], NumberStyles.None, c, out var sin)
                || !int.TryParse(p[4], NumberStyles.None, c, out var personas) || (p[2] != "0" && p[2] != "1")) return null;
            int? max = null;
            if (p[1].Length > 0) { if (!int.TryParse(p[1], NumberStyles.None, c, out var m)) return null; max = m; }
            return new TotalPlan(min, max, p[2] == "1", sin, personas);
        }
    }

    /// <summary>Gasto estimado del plan (historia 9.2): una entrada por parada, en el orden del plan.</summary>
    public sealed class GastoPlan
    {
        public static readonly GastoPlan Vacio = new GastoPlan(1, Array.Empty<GastoParada>());

        public int Personas { get; }
        public IReadOnlyList<GastoParada> Paradas { get; }
        public int MinCent { get; }
        /// <summary>Máximo del total; nulo = abierto («o más»).</summary>
        public int? MaxCent { get; }
        /// <summary>Alguna parada con precio «desde»: el total es un mínimo.</summary>
        public bool Desde { get; }
        /// <summary>Paradas que no suman por no tener precio (las huérfanas no cuentan).</summary>
        public int SinPrecio { get; }
        public int ConPrecio { get; }

        public GastoPlan(int personas, IReadOnlyList<GastoParada> paradas)
        {
            Personas = personas;
            Paradas = paradas ?? Array.Empty<GastoParada>();
            long min = 0, max = 0; bool abierto = false;
            foreach (var p in Paradas)
            {
                if (p.Estado == EstadoGasto.SinPrecio) SinPrecio++;
                if (!p.TienePrecio) continue;
                ConPrecio++;
                min += p.MinCent;
                if (p.MaxCent.HasValue) max += p.MaxCent.Value; else abierto = true;
                Desde |= p.Desde;
            }
            MinCent = CalculadoraPlan.Limitar(min);
            MaxCent = abierto ? (int?)null : CalculadoraPlan.Limitar(max);
        }

        public bool HayPrecio => ConPrecio > 0;
        public bool EsAbierto => HayPrecio && !MaxCent.HasValue;
        public TotalPlan Total => new TotalPlan(MinCent, MaxCent, Desde, SinPrecio, Personas);
    }
}
