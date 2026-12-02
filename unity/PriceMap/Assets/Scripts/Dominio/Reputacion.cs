using System;

namespace PriceMap.Dominio
{
    /// <summary>Reputación de un cliente (historia 5.4; FR52): Nueva, Fiable o Experta. Nunca baja: sale del contador de aportes.</summary>
    public enum Reputacion
    {
        Nueva,
        Fiable,
        Experta,
    }

    public static class ReputacionExtensiones
    {
        /// <summary>Lo que pesa un aviso de esa reputación (×1, ×1,5, ×2; solo en <see cref="ParametrosNegocio"/>).</summary>
        public static double Peso(this Reputacion reputacion)
        {
            switch (reputacion)
            {
                case Reputacion.Experta: return ParametrosNegocio.ReputacionPesoExperta;
                case Reputacion.Fiable: return ParametrosNegocio.ReputacionPesoFiable;
                case Reputacion.Nueva: return ParametrosNegocio.ReputacionPesoNueva;
                default: throw new ArgumentOutOfRangeException(nameof(reputacion));
            }
        }
    }
}
