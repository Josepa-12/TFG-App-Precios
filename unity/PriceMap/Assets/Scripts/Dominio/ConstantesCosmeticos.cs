namespace PriceMap.Dominio
{
    /// <summary>
    /// Fuente de los colores y trazos compartidos por el mapa y las vistas previas.
    /// Sin dependencia de Unity. Los tokens USS se actualizan con PriceMap/Actualizar tokens de cosméticos.
    /// </summary>
    public static class ConstantesCosmeticos
    {
        public const string Dorado = "#E3B23C", DoradoBorde = "#A87A12", Neon = "#22D3EE";
        public const float OpacidadBrillo = 0.25f, OpacidadCono = 0.28f;
        // La discontinua conserva los colores de la ruta clásica en cada tema.
        public const string RutaClara = "#2F5BEA", RutaClaraBorde = "#1E3FB0";
        public const string RutaOscura = "#4C7DFF", RutaOscuraBorde = "#2F5BEA";
        public const float TrazoRuta = 1.17f, HuecoRuta = 0.83f, RellenoRuta = 0.78f;
    }
}
