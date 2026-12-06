using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
namespace PriceMap.Dominio
{
    public static class ReglaSitio
    {
        // El veto prevalece cuando hay tres no y superan a los sí, también en sitios inicialmente confirmados.
        public static EstadoSitio Estado(bool confirmado, long si, long no) =>
            no >= ParametrosNegocio.SitiosNoOcultar && no > si ? EstadoSitio.Oculto :
            confirmado || si >= ParametrosNegocio.SitiosSiConfirmar ? EstadoSitio.Confirmado : EstadoSitio.SinConfirmar;
        public static IReadOnlyList<ErrorAlta> Validar(string nombre, string tipo, Coordenada posicion, string direccion) =>
            ReglaAlta.Validar(nombre, tipo, posicion, direccion);
        public static IReadOnlyList<Lugar> Parecidos(string nombre, Coordenada posicion, IEnumerable<Lugar> lugares)
        {
            var n = Normalizar(nombre);
            if (n.Length == 0 || lugares == null) return Array.Empty<Lugar>();
            return lugares.Where(l => l != null && posicion.DistanciaMetros(l.Posicion) < ParametrosNegocio.SitiosDistanciaDuplicado)
                .Where(l => Similar(n, Normalizar(l.Nombre))).ToArray();
        }
        static string Normalizar(string texto) => new string((texto ?? "").Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        static bool Similar(string a, string b)
        {
            if (b.Length == 0) return false;
            // Un nombre corto («Bar») está dentro de muchos otros: solo cuenta si es igual
            if (Math.Min(a.Length, b.Length) < 4) return a == b;
            if (a.Contains(b) || b.Contains(a)) return true;
            // La distancia de edición solo se fía con nombres de 5 letras o más
            if (Math.Min(a.Length, b.Length) < 5) return false;
            if (Math.Abs(a.Length - b.Length) > ParametrosNegocio.SitiosDistanciaNombre) return false;
            var fila = Enumerable.Range(0, b.Length + 1).ToArray();
            for (int i = 1; i <= a.Length; i++)
            {
                int diagonal = fila[0]; fila[0] = i;
                for (int j = 1; j <= b.Length; j++)
                { int previo = fila[j]; fila[j] = Math.Min(Math.Min(fila[j] + 1, fila[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1)); diagonal = previo; }
            }
            return fila[b.Length] <= ParametrosNegocio.SitiosDistanciaNombre;
        }
    }
}
