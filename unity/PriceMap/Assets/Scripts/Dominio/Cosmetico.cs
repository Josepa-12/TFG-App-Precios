using System;
using System.Collections.Generic;
using System.Linq;

namespace PriceMap.Dominio
{
    /// <summary>A qué se aplica un cosmético de la tienda (historia 5.1): la posición o la línea de la ruta.</summary>
    public enum TipoCosmetico { Posicion, Ruta }

    /// <summary>Un cosmético de la tienda (historia 5.1; FR50). El id es «tipo/nombre» («ruta/dorada»).</summary>
    public sealed class Cosmetico
    {
        public string Id { get; }
        public TipoCosmetico Tipo { get; }
        /// <summary>Monedas que cuesta; 0 si es gratis.</summary>
        public int Precio { get; }
        /// <summary>Gratis: es de todos y va equipado por defecto (las clásicas).</summary>
        public bool Gratis => Precio == 0;

        public Cosmetico(string id, TipoCosmetico tipo, int precio)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Tipo = tipo;
            Precio = Math.Max(0, precio);
        }

        public override string ToString() => Id;
    }

    /// <summary>Catálogo fijo de la tienda (historia 5.1). Se repite en firestore.rules (compraValida).</summary>
    public static class CatalogoCosmeticos
    {
        public const string PosicionClasica = "posicion/clasica";
        public const string PosicionDorada = "posicion/dorada";
        public const string PosicionCoche = "posicion/coche";
        public const string PosicionNeon = "posicion/neon";
        public const string RutaClasica = "ruta/clasica";
        public const string RutaDiscontinua = "ruta/discontinua";
        public const string RutaDorada = "ruta/dorada";

        /// <summary>En el orden de la tienda: por tipo, la clásica primero.</summary>
        public static IReadOnlyList<Cosmetico> Todos { get; } = new[]
        {
            new Cosmetico(PosicionClasica, TipoCosmetico.Posicion, 0),
            new Cosmetico(PosicionDorada, TipoCosmetico.Posicion, ParametrosNegocio.PrecioPosicionDorada),
            new Cosmetico(PosicionNeon, TipoCosmetico.Posicion, ParametrosNegocio.PrecioPosicionNeon),
            new Cosmetico(PosicionCoche, TipoCosmetico.Posicion, ParametrosNegocio.PrecioPosicionCoche),
            new Cosmetico(RutaClasica, TipoCosmetico.Ruta, 0),
            new Cosmetico(RutaDiscontinua, TipoCosmetico.Ruta, ParametrosNegocio.PrecioRutaDiscontinua),
            new Cosmetico(RutaDorada, TipoCosmetico.Ruta, ParametrosNegocio.PrecioRutaDorada),
        };

        /// <summary>El cosmético con ese id, o null si no está en el catálogo.</summary>
        public static Cosmetico De(string id) => id == null ? null : Todos.FirstOrDefault(c => c.Id == id);

        /// <summary>Los de ese tipo, en orden.</summary>
        public static IEnumerable<Cosmetico> DeTipo(TipoCosmetico tipo) => Todos.Where(c => c.Tipo == tipo);

        /// <summary>La clásica (gratis) de ese tipo: la equipada por defecto.</summary>
        public static Cosmetico Clasica(TipoCosmetico tipo) => De(tipo == TipoCosmetico.Posicion ? PosicionClasica : RutaClasica);

        /// <summary>Clave del tipo en «equipados» («posicion» o «ruta»).</summary>
        public static string Clave(TipoCosmetico tipo) => tipo == TipoCosmetico.Posicion ? "posicion" : "ruta";
    }
}
