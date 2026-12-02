using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>Lo que se puede hacer con un cosmético en la tienda (historia 5.1).</summary>
    public enum AccionCosmetico
    {
        /// <summary>Es el que lleva puesto.</summary>
        Equipado,
        /// <summary>Es suyo (o gratis) y no lo lleva puesto.</summary>
        Equipar,
        /// <summary>No es suyo y le alcanzan las monedas.</summary>
        Comprar,
        /// <summary>No es suyo y no le alcanzan: faltan <see cref="EstadoCosmetico.Faltan"/> monedas.</summary>
        Faltan,
    }

    /// <summary>Estado de un cosmético para el cliente: la acción y, con Faltan, cuántas monedas le faltan.</summary>
    public readonly struct EstadoCosmetico : IEquatable<EstadoCosmetico>
    {
        public AccionCosmetico Accion { get; }
        /// <summary>Monedas que faltan para comprarlo (0 salvo con Faltan).</summary>
        public long Faltan { get; }

        public EstadoCosmetico(AccionCosmetico accion, long faltan = 0) { Accion = accion; Faltan = faltan; }

        public bool Equals(EstadoCosmetico otro) => Accion == otro.Accion && Faltan == otro.Faltan;
        public override bool Equals(object obj) => obj is EstadoCosmetico e && Equals(e);
        public override int GetHashCode() => ((int)Accion * 397) ^ Faltan.GetHashCode();
        public override string ToString() => Accion == AccionCosmetico.Faltan ? $"Faltan {Faltan}" : Accion.ToString();
    }

    /// <summary>Regla pura de la tienda (historia 5.1).</summary>
    public static class ReglaTienda
    {
        /// <summary>
        /// Estado de un cosmético según el saldo, lo comprado (ids) y lo equipado por tipo (sin nada equipado de un tipo,
        /// o con algo que no es suyo, lleva la clásica).
        /// </summary>
        public static EstadoCosmetico Estado(Cosmetico cosmetico, long monedas, ICollection<string> compras,
            IReadOnlyDictionary<TipoCosmetico, string> equipados)
        {
            if (cosmetico == null) throw new ArgumentNullException(nameof(cosmetico));
            if (Equipado(cosmetico.Tipo, compras, equipados) == cosmetico.Id) return new EstadoCosmetico(AccionCosmetico.Equipado);
            if (EsSuyo(cosmetico, compras)) return new EstadoCosmetico(AccionCosmetico.Equipar);
            monedas = Math.Max(0, monedas);
            return monedas >= cosmetico.Precio
                ? new EstadoCosmetico(AccionCosmetico.Comprar)
                : new EstadoCosmetico(AccionCosmetico.Faltan, cosmetico.Precio - monedas);
        }

        /// <summary>Gratis o comprado.</summary>
        public static bool EsSuyo(Cosmetico cosmetico, ICollection<string> compras) =>
            cosmetico != null && (cosmetico.Gratis || (compras != null && compras.Contains(cosmetico.Id)));

        /// <summary>Id equipado de ese tipo: el guardado si es de ese tipo y es suyo; si no, la clásica.</summary>
        public static string Equipado(TipoCosmetico tipo, ICollection<string> compras, IReadOnlyDictionary<TipoCosmetico, string> equipados)
        {
            if (equipados != null && equipados.TryGetValue(tipo, out var id))
            {
                var c = CatalogoCosmeticos.De(id);
                if (c != null && c.Tipo == tipo && EsSuyo(c, compras)) return c.Id;
            }
            return CatalogoCosmeticos.Clasica(tipo).Id;
        }
    }
}
