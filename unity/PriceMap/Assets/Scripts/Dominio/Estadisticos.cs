using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Estadísticos del precio de los clientes (historia 4.10), en céntimos enteros. Percentiles con interpolación lineal
    /// («R-7»: posición (n − 1)·p) y redondeo al céntimo, el medio céntimo hacia arriba. Todo con enteros: sin errores
    /// de coma flotante.
    /// </summary>
    public static class Estadisticos
    {
        /// <summary>Percentil <paramref name="porcentaje"/> (0–100) de unos importes positivos.</summary>
        public static int Percentil(IReadOnlyList<int> valores, int porcentaje)
        {
            if (valores == null || valores.Count == 0) throw new ArgumentException("Hace falta al menos un valor.", nameof(valores));
            if (porcentaje < 0 || porcentaje > 100) throw new ArgumentOutOfRangeException(nameof(porcentaje));

            var orden = new int[valores.Count];
            for (int i = 0; i < orden.Length; i++) orden[i] = valores[i];
            Array.Sort(orden);

            // Posición (n − 1)·p en centésimas: parte entera y resto
            long posicion = (long)(orden.Length - 1) * porcentaje;
            int abajo = (int)(posicion / 100);
            long resto = posicion % 100;
            if (resto == 0) return orden[abajo];

            // Valor en centésimas de céntimo; redondeo con el medio hacia arriba (sirve también con negativos)
            long centesimas = (long)orden[abajo] * 100 + resto * ((long)orden[abajo + 1] - orden[abajo]);
            long n = centesimas + 50, q = n / 100;
            if (n % 100 != 0 && n < 0) q--; // división hacia abajo
            return (int)q;
        }

        /// <summary>Mediana: el central; con un número par, la media de los dos centrales (el medio céntimo hacia arriba).</summary>
        public static int Mediana(IReadOnlyList<int> valores) => Percentil(valores, 50);
    }
}
