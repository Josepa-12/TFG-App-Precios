using System;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Reputación por el número de aportes de precio (historia 5.4): menos de 5, Nueva; de 5 a 19, Fiable; 20 o más, Experta.
    /// Solo cuentan los aportes de precio (no las valoraciones). Umbrales en <see cref="ParametrosNegocio"/>.
    /// </summary>
    public static class ReglaReputacion
    {
        /// <summary>Un número negativo (no debería haberlo) cuenta como 0.</summary>
        public static Reputacion De(long aportes)
        {
            if (aportes >= ParametrosNegocio.ReputacionExpertaAportes) return Reputacion.Experta;
            if (aportes >= ParametrosNegocio.ReputacionFiableAportes) return Reputacion.Fiable;
            return Reputacion.Nueva;
        }

        /// <summary>La siguiente reputación, o null si ya es la más alta.</summary>
        public static Reputacion? Siguiente(Reputacion reputacion)
        {
            switch (reputacion)
            {
                case Reputacion.Nueva: return Reputacion.Fiable;
                case Reputacion.Fiable: return Reputacion.Experta;
                case Reputacion.Experta: return null;
                default: throw new ArgumentOutOfRangeException(nameof(reputacion));
            }
        }

        /// <summary>Aportes que hacen falta para tener esa reputación.</summary>
        public static int Umbral(Reputacion reputacion)
        {
            switch (reputacion)
            {
                case Reputacion.Nueva: return 0;
                case Reputacion.Fiable: return ParametrosNegocio.ReputacionFiableAportes;
                case Reputacion.Experta: return ParametrosNegocio.ReputacionExpertaAportes;
                default: throw new ArgumentOutOfRangeException(nameof(reputacion));
            }
        }

        /// <summary>Aportes que faltan para la siguiente reputación; 0 si ya es Experta.</summary>
        public static long Faltan(long aportes)
        {
            var siguiente = Siguiente(De(aportes));
            return siguiente == null ? 0 : Umbral(siguiente.Value) - Math.Max(0, aportes);
        }

        /// <summary>Reputación a la que se llega con ese aporte, o null si el aporte no cruza ningún umbral.</summary>
        public static Reputacion? Asciende(long aportesAntes, long aportesDespues)
        {
            var antes = De(aportesAntes); var despues = De(aportesDespues);
            return despues > antes ? despues : (Reputacion?)null;
        }
    }
}
