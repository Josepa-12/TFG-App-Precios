using System;

namespace PriceMap.Dominio
{
    /// <summary>Motivo de un aviso (historia 7.1). «OfertaCaducada» lo usa la 8.4.</summary>
    public enum TipoAviso
    {
        PrecioCambiado,
        NoSeOfrece,
        Cerrado,
        OfertaCaducada,
    }

    /// <summary>Texto guardado de cada <see cref="TipoAviso"/> (el que validan las reglas de Firestore).</summary>
    public static class TiposAviso
    {
        public static string Texto(TipoAviso tipo)
        {
            switch (tipo)
            {
                case TipoAviso.PrecioCambiado: return "precio_cambiado";
                case TipoAviso.NoSeOfrece: return "no_se_ofrece";
                case TipoAviso.Cerrado: return "cerrado";
                case TipoAviso.OfertaCaducada: return "oferta_caducada";
                default: throw new ArgumentOutOfRangeException(nameof(tipo));
            }
        }

        /// <summary>El tipo de ese texto, o null si no es ninguno.</summary>
        public static TipoAviso? Leer(string texto)
        {
            switch (texto)
            {
                case "precio_cambiado": return TipoAviso.PrecioCambiado;
                case "no_se_ofrece": return TipoAviso.NoSeOfrece;
                case "cerrado": return TipoAviso.Cerrado;
                case "oferta_caducada": return TipoAviso.OfertaCaducada;
                default: return null;
            }
        }
    }
}
