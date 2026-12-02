using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PriceMap.Dominio;
using UnityEditor;
using UnityEngine;

namespace PriceMap.EditorTools
{
    /// <summary>Proyección de las constantes a USS; no cambia la resolución de estilos en ejecución.</summary>
    public static class GenerarTokensCosmeticos
    {
        const string Ruta = "Assets/UI/Estilos/Tokens.uss";

        [MenuItem("PriceMap/Actualizar tokens de cosméticos")]
        public static void Actualizar()
        {
            var antes = File.ReadAllText(Ruta);
            var despues = Aplicar(antes);
            if (antes == despues) return;
            File.WriteAllText(Ruta, despues, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(Ruta);
        }

        /// <summary>Solo sustituye los valores compartidos; exige las declaraciones previstas.</summary>
        public static string Aplicar(string uss)
        {
            void Poner(string nombre, params string[] valores)
            {
                var patron = new Regex(@"(?m)(^[ \t]*" + Regex.Escape(nombre) + @":[ \t]*)[^;\r\n]+;");
                if (patron.Matches(uss).Count != valores.Length)
                    throw new InvalidOperationException("Declaraciones inesperadas de " + nombre);
                int i = 0;
                uss = patron.Replace(uss, m => m.Groups[1].Value + valores[i++] + ";");
            }

            Poner("--color-ruta", ConstantesCosmeticos.RutaClara, ConstantesCosmeticos.RutaOscura);
            Poner("--color-ruta-borde", ConstantesCosmeticos.RutaClaraBorde, ConstantesCosmeticos.RutaOscuraBorde);
            Poner("--color-cosmetico-dorado", ConstantesCosmeticos.Dorado);
            Poner("--color-cosmetico-dorado-borde", ConstantesCosmeticos.DoradoBorde);
            Poner("--color-cosmetico-neon", ConstantesCosmeticos.Neon);
            Poner("--color-cosmetico-neon-brillo", Rgba(ConstantesCosmeticos.Neon, ConstantesCosmeticos.OpacidadBrillo));
            Poner("--color-cosmetico-dorado-cono", Rgba(ConstantesCosmeticos.Dorado, ConstantesCosmeticos.OpacidadCono));
            Poner("--color-cosmetico-neon-cono", Rgba(ConstantesCosmeticos.Neon, ConstantesCosmeticos.OpacidadCono));
            return uss;
        }

        static string Rgba(string hex, float opacidad)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            Color32 c = color;
            return $"rgba({c.r}, {c.g}, {c.b}, {opacidad.ToString(CultureInfo.InvariantCulture)})";
        }
    }
}
