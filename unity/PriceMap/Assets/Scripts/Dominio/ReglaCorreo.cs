using System;
using System.Linq;
namespace PriceMap.Dominio
{
    public static class ReglaCorreo
    {
        static string Normalizar(string correo) => string.Concat((correo ?? "").Where(c => !char.IsWhiteSpace(c))).ToLowerInvariant();
        public static bool Coincide(string cuenta, string contacto) =>
            !string.IsNullOrWhiteSpace(cuenta) && !string.IsNullOrWhiteSpace(contacto) && Normalizar(cuenta) == Normalizar(contacto);
        public static string Enmascarar(string correo)
        {
            var normal = Normalizar(correo);
            int arroba = normal.IndexOf('@');
            return arroba > 0 ? normal.Substring(0, 1) + "***" + normal.Substring(arroba) : "";
        }
    }
}
