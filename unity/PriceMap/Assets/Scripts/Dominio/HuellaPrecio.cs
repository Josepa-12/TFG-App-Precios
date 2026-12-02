using System;
using System.Collections.Generic;
using System.Globalization;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Huella del precio de un lugar (historia 7.3): texto estable con los precios mostrados de todos sus conceptos y
    /// variantes (id + forma + céntimos), sin origen, frescura ni «en revisión». Dos huellas iguales = el precio no cambió.
    /// «Sin precio» es la huella vacía. Pura: con el mismo lugar y la misma hora, siempre la misma.
    /// </summary>
    public static class HuellaPrecio
    {
        /// <summary>Tamaño máximo de una huella guardada (lo comprueban también las reglas de Firestore).</summary>
        public const int Maximo = 2000;

        /// <summary>
        /// La huella del lugar tal como lo ve la ficha (pasar el lugar ya rehecho con los aportes). Un lugar sin precio, un
        /// lugar público o null dan la huella vacía. Si no cupiera en <see cref="Maximo"/>, se resume con un hash.
        /// </summary>
        public static string De(Lugar lugar, DateTime ahora)
        {
            if (lugar == null || lugar.Publico) return "";
            var partes = new List<string>();
            foreach (var c in lugar.Conceptos)
            {
                if (c == null) continue;
                Anadir(partes, c.Id, null, c.Fuentes, ahora);
                foreach (var v in c.Variantes)
                    if (v != null) Anadir(partes, c.Id, v.Id ?? "", v.Fuentes, ahora);
            }
            if (partes.Count == 0) return "";
            partes.Sort(StringComparer.Ordinal);
            var texto = string.Join(";", partes);
            return texto.Length <= Maximo ? texto : "h:" + Hash(texto);
        }

        static void Anadir(List<string> partes, string concepto, string variante, FuentesPrecio fuentes, DateTime ahora)
        {
            if (fuentes == null) return;
            var precio = CalculadoraPrecio.Calcular(fuentes, ahora);
            if (!precio.TienePrecio) return;
            var valor = precio.Valor.Value;
            var clave = variante == null ? concepto : concepto + "/" + variante;
            partes.Add(clave + "=" + (char)('0' + (int)valor.Forma) + ":"
                + valor.MinCent.ToString(CultureInfo.InvariantCulture)
                + (valor.Forma == FormaPrecio.Rango ? "-" + (valor.MaxCent?.ToString(CultureInfo.InvariantCulture) ?? "") : ""));
        }

        // FNV-1a de 64 bits, estable entre ejecuciones (no string.GetHashCode)
        static string Hash(string texto)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                foreach (char c in texto) { h ^= c; h *= 1099511628211UL; }
                return h.ToString("x16", CultureInfo.InvariantCulture);
            }
        }
    }
}
