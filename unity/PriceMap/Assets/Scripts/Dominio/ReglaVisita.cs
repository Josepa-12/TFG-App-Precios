namespace PriceMap.Dominio
{
    public static class ReglaVisita
    {
        public static bool PuedeCrear(Lugar lugar, bool clienteConSesion, double segundos, bool creada) =>
            lugar != null && !lugar.Publico && clienteConSesion && !creada
            && segundos >= 0 && segundos <= ParametrosNegocio.VisitaSegundosRestantes;
    }
}
