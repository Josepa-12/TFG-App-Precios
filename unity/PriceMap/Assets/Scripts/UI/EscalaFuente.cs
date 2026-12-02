using System;
using System.Collections.Generic;
using UnityEngine.Accessibility;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Convierte los tamaños de letra de los tokens (dp) en sp: los multiplica por la escala de fuente
    /// del sistema (AccessibilitySettings.fontScale). Con la fuente al 200 % los contenedores crecen
    /// o el texto pasa a varias líneas; nada tiene alto fijo.
    /// </summary>
    public static class EscalaFuente
    {
        static readonly Dictionary<TextElement, float> tamanoBase = new Dictionary<TextElement, float>();

        /// <summary>
        /// Solo para la captura de PC (CapturaPruebas, en otro ensamblado: por eso es pública), que prueba la fuente al
        /// 130 %. La app nunca la pone: null, y manda AccessibilitySettings.fontScale.
        /// </summary>
        public static Func<float> Forzada { get; set; }

        /// <summary>Escala de fuente que se aplica: la forzada o la del sistema (AccessibilitySettings.fontScale).</summary>
        public static float Sistema => Forzada != null ? Forzada() : AccessibilitySettings.fontScale;

        /// <summary>
        /// Texto que no crece con la fuente del sistema: solo el número de la insignia de nivel del avatar (historia 4.11,
        /// parte 3), que va en un círculo de tamaño fijo encima de la foto; el nivel también se lee, a tamaño de sistema, en
        /// el perfil y en TalkBack.
        /// </summary>
        public const string ClaseFija = "escala-fija";

        public static void Aplicar(VisualElement raiz, float escala)
        {
            if (escala <= 0f) escala = 1f;
            raiz.Query<TextElement>().ForEach(t =>
            {
                if (t.ClassListContains(ClaseFija)) return;
                if (!tamanoBase.TryGetValue(t, out float baseDp))
                {
                    baseDp = t.resolvedStyle.fontSize;
                    if (baseDp <= 0f) return; // aún sin estilo resuelto: se aplicará en la siguiente pasada
                    tamanoBase[t] = baseDp;
                }
                t.style.fontSize = baseDp * escala;
            });
        }

        /// <summary>Olvida los tamaños guardados (al destruir la pantalla).</summary>
        public static void Olvidar(VisualElement raiz) => raiz.Query<TextElement>().ForEach(t => tamanoBase.Remove(t));
    }
}
