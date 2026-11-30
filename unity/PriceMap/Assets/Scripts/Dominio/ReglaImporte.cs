using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PriceMap.Dominio
{
    public enum MotivoImporte { NoValido, Cero, Alto }

    public readonly struct LecturaImporte
    {
        public int? ImporteCent { get; }
        public MotivoImporte? Motivo { get; }
        public bool Ok => ImporteCent.HasValue;
        internal LecturaImporte(int cent) { ImporteCent = cent; Motivo = null; }
        internal LecturaImporte(MotivoImporte motivo) { ImporteCent = null; Motivo = motivo; }
    }

    public static class ReglaImporte
    {
        public static LecturaImporte Leer(string texto)
        {
            texto = (texto ?? "").Trim().Trim('\u20ac').Trim();
            if (!Regex.IsMatch(texto, @"\A[+-]?([0-9]+([.,][0-9]{0,2})?|[.,][0-9]{1,2})\z"))
                return new LecturaImporte(MotivoImporte.NoValido);
            if (!decimal.TryParse(texto.Replace(',', '.'), NumberStyles.AllowLeadingSign |
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var euros))
                return new LecturaImporte(texto.StartsWith("-") ? MotivoImporte.Cero : MotivoImporte.Alto);
            if (euros <= 0) return new LecturaImporte(MotivoImporte.Cero);
            if (euros > ParametrosNegocio.AporteMaximoCent / 100m) return new LecturaImporte(MotivoImporte.Alto);
            return new LecturaImporte((int)(euros * 100));
        }

        public static int RedondearEuro(int cent) =>
            (int)Math.Min(ParametrosNegocio.AporteMaximoCent, Math.Max(100L, ((long)cent + 50) / 100 * 100));
    }
}
