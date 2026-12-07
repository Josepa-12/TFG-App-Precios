using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Atlas compartido de 72 rumbos. No crea texturas ni sprites por fotograma.</summary>
    public sealed class ImagenCoche : Image
    {
        public const int Rumbos = 72, Columnas = 12, Filas = 6;
        static Texture2D atlas;
        public int Fotograma { get; private set; } = -1;
        public static int Indice(float angulo) => float.IsNaN(angulo) || float.IsInfinity(angulo)
            ? 0 : Mathf.FloorToInt(Mathf.Repeat(angulo + 2.5f, 360f) / 5f) % Rumbos;
        public float Rumbo
        {
            set
            {
                int i = Indice(value);
                if (i == Fotograma) return;
                Fotograma = i;
                uv = new Rect((i % Columnas) / (float)Columnas,
                    1f - (i / Columnas + 1f) / Filas, 1f / Columnas, 1f / Filas);
            }
        }
        public ImagenCoche()
        {
            pickingMode = PickingMode.Ignore;
            scaleMode = ScaleMode.ScaleToFit;
            Rumbo = 0;
        }

        /// <summary>Carga compartida diferida hasta que se va a mostrar el coche.</summary>
        public void Mostrar(bool visible)
        {
            if (visible && image == null)
            {
                if (atlas == null) atlas = Resources.Load<Texture2D>("CocheAtlas");
                image = atlas;
            }
            style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
