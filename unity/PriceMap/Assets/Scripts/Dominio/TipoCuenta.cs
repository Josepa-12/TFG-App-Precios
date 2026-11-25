namespace PriceMap.Dominio
{
    /// <summary>
    /// Cómo usa PriceMap una cuenta (historia 3.4, FR39): cliente (aporta precios, monedas y XP) o negocio (sin monedas ni
    /// aportes como cliente). Se elige una vez y no cambia.
    /// </summary>
    public enum TipoCuenta
    {
        Cliente,
        Negocio,
    }

    /// <summary>El texto con el que se guarda el tipo («cliente»/«negocio») y su lectura.</summary>
    public static class TiposCuenta
    {
        public const string TextoCliente = "cliente";
        public const string TextoNegocio = "negocio";

        public static string Texto(TipoCuenta tipo)
        {
            switch (tipo)
            {
                case TipoCuenta.Cliente: return TextoCliente;
                case TipoCuenta.Negocio: return TextoNegocio;
                default: throw new System.ArgumentOutOfRangeException(nameof(tipo));
            }
        }

        /// <summary>Lee el texto guardado; lo que no es exactamente «cliente» o «negocio» no se entiende (false).</summary>
        public static bool Leer(string texto, out TipoCuenta tipo)
        {
            switch (texto)
            {
                case TextoCliente: tipo = TipoCuenta.Cliente; return true;
                case TextoNegocio: tipo = TipoCuenta.Negocio; return true;
                default: tipo = default; return false;
            }
        }
    }
}
