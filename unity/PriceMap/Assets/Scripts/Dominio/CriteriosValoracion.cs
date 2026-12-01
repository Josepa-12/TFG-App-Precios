using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    public static class CriteriosValoracion
    {
        public static IReadOnlyList<string> De(Plantilla plantilla)
        {
            switch (plantilla)
            {
                case Plantilla.Hosteleria: return new[] { "calidad", "servicio", "ambiente" };
                case Plantilla.Ocio: return new[] { "instalaciones", "atencion", "calidad-precio" };
                default: return Array.Empty<string>();
            }
        }
    }
}
