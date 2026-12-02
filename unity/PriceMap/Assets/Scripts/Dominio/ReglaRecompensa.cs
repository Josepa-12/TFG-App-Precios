using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Monedas y XP de cada envío (historia 4.11; tabla en <see cref="ParametrosNegocio"/>). Pura: la aplicación le pasa
    /// la frescura del precio mostrado, los aportes públicos que ve y la fila «Gasto por persona» del lugar.
    /// </summary>
    public static class ReglaRecompensa
    {
        /// <summary>Confirmar el precio mostrado (también «otro precio» igual al mostrado), con el extra por su frescura.</summary>
        public static Recompensa Confirmar(EstadoFrescura? frescura)
        {
            int extra = frescura == EstadoFrescura.Antiguo ? ParametrosNegocio.RecompensaExtraAntiguoMonedas
                : frescura == EstadoFrescura.PodriaHaberCambiado ? ParametrosNegocio.RecompensaExtraPodriaMonedas : 0;
            return new Recompensa(ParametrosNegocio.RecompensaConfirmarMonedas + extra, ParametrosNegocio.RecompensaConfirmarXp);
        }

        public static Recompensa Distinto() =>
            new Recompensa(ParametrosNegocio.RecompensaDistintoMonedas, ParametrosNegocio.RecompensaDistintoXp);

        public static Recompensa Pionero() =>
            new Recompensa(ParametrosNegocio.RecompensaPioneroMonedas, ParametrosNegocio.RecompensaPioneroXp, pionero: true);

        public static Recompensa Valorar() =>
            new Recompensa(ParametrosNegocio.RecompensaValorarMonedas, ParametrosNegocio.RecompensaValorarXp);

        /// <summary>Pionero de verdad: no se ve ningún aporte público de ese concepto (id exacto) en el lugar.</summary>
        public static bool EsPionero(IEnumerable<AportePrecio> publicos, string conceptoId) =>
            AportePrecio.De(publicos, conceptoId).Count == 0;

        /// <summary>Primer precio de un sugerido: pionero si nadie lo ha dado aún; si ya hay, cuenta como distinto.</summary>
        public static Recompensa DePionero(IEnumerable<AportePrecio> publicos, string conceptoId) =>
            EsPionero(publicos, conceptoId) ? Pionero() : Distinto();

        /// <summary>Tramo de hostelería: «confirmar» si se solapa con la fila «Gasto por persona»; sin fila o sin solape, distinto.</summary>
        public static Recompensa DeTramo(TramoGasto tramo, ValorPrecio? filaGasto) =>
            tramo != null && filaGasto is ValorPrecio fila && Solapa(tramo, fila) ? Confirmar(null) : Distinto();

        /// <summary>
        /// El tramo [mín, máx) y el precio de la fila comparten algo más que un borde. Un fijo es un punto; un «desde», abierto
        /// por arriba; un rango, de su mínimo a su máximo (abierto si no lo tiene).
        /// </summary>
        public static bool Solapa(TramoGasto tramo, ValorPrecio fila)
        {
            long tMin = tramo.MinCent, tMax = tramo.MaxCent ?? long.MaxValue;
            long fMin = fila.MinCent;
            long fMax = fila.Forma == FormaPrecio.Fijo ? fMin
                : fila.Forma == FormaPrecio.Desde ? long.MaxValue : fila.MaxCent ?? long.MaxValue;
            if (fMin == fMax) return tMin <= fMin && fMin < tMax; // un punto, dentro del tramo
            return System.Math.Max(tMin, fMin) < System.Math.Min(tMax, fMax);
        }
    }
}
