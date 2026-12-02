namespace PriceMap.Dominio
{
    /// <summary>
    /// Peso de un aviso (historia 7.1): Nueva 1, Fiable 1,5, Experta 2, según los aportes de precio del cliente.
    /// Las reglas de Firestore repiten los umbrales (una prueba vigila que coincidan con <see cref="ParametrosNegocio"/>).
    /// </summary>
    public static class ReglaPeso
    {
        public static double De(long aportes) => ReglaReputacion.De(aportes).Peso();

        /// <summary>Solo valen los tres pesos de <see cref="ParametrosNegocio"/>.</summary>
        public static bool Valido(double peso) =>
            peso == ParametrosNegocio.ReputacionPesoNueva || peso == ParametrosNegocio.ReputacionPesoFiable ||
            peso == ParametrosNegocio.ReputacionPesoExperta;
    }
}
