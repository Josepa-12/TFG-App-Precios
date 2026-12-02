using UnityEngine;

namespace PriceMap.Adaptadores.Sonidos
{
    /// <summary>Fabrica los tres sonidos con notas simples (ondas senoidales con parciales y envolvente), sin ficheros de audio.</summary>
    public static class SintesisSonidos
    {
        public const int Frecuencia = 44100;
        const float Global = 0.3f, Subida = 0.008f;

        public readonly struct Parcial
        {
            public readonly float Multiplo, Ganancia;
            public Parcial(float multiplo, float ganancia) { Multiplo = multiplo; Ganancia = ganancia; }
        }

        public readonly struct Nota
        {
            public readonly float Frecuencia, Inicio, Duracion, Ganancia; public readonly Parcial[] Parciales;
            public Nota(float frecuencia, float inicio, float duracion, float ganancia, params Parcial[] parciales)
            { Frecuencia = frecuencia; Inicio = inicio; Duracion = duracion; Ganancia = ganancia; Parciales = parciales; }
        }

        static readonly Parcial Octava = new Parcial(2, .12f);

        public static readonly Nota[] NotasLlegada = {
            new Nota(392f, 0f, .28f, .55f, Octava), new Nota(523.25f, .15f, .28f, .55f, Octava), new Nota(659.25f, .30f, .34f, .55f, Octava) };
        public static readonly Nota[] NotasPregunta = {
            new Nota(523.25f, 0f, .22f, .5f, Octava), new Nota(698.46f, .13f, .32f, .5f, Octava, new Parcial(2.76f, .08f)) };
        public static readonly Nota[] NotasMonedas = {
            new Nota(1046.5f, 0f, .7f, .28f, new Parcial(2.76f, .15f), Octava), new Nota(1318.5f, .02f, .65f, .28f, new Parcial(2.76f, .15f), Octava),
            new Nota(1568f, .04f, .6f, .28f, new Parcial(2.76f, .15f), Octava), new Nota(2093f, .06f, .55f, .30f, new Parcial(2.76f, .15f), Octava) };

        /// <summary>Silencio tras la última nota de las monedas (el clip dura 0,76 s).</summary>
        public const float ColaMonedas = .06f;

        public static AudioClip Llegada() => Clip("sonido-llegada", NotasLlegada);
        public static AudioClip Pregunta() => Clip("sonido-pregunta", NotasPregunta);
        public static AudioClip Monedas() => Clip("sonido-monedas", NotasMonedas, ColaMonedas);

        /// <summary>Muestras mono, en [-1, 1], de la suma de las notas; dura hasta que acaba la última.</summary>
        public static float[] Muestras(Nota[] notas, float cola = 0f)
        {
            float fin = 0; foreach (var n in notas) fin = Mathf.Max(fin, n.Inicio + n.Duracion + cola);
            var muestras = new float[Mathf.CeilToInt(fin * Frecuencia)];
            foreach (var nota in notas)
            {
                AñadirOnda(muestras, nota, 1f, 1f, nota.Duracion);
                foreach (var p in nota.Parciales) AñadirOnda(muestras, nota, p.Multiplo, p.Ganancia, nota.Duracion * .7f);
            }
            for (int i = 0; i < muestras.Length; i++) muestras[i] = Mathf.Clamp(muestras[i] * Global, -1f, 1f);
            return muestras;
        }

        // Subida de 8 ms y bajada exponencial hasta casi 0 en `largo` segundos
        static void AñadirOnda(float[] muestras, Nota nota, float multiplo, float relativa, float largo)
        {
            int desde = Mathf.Max(0, Mathf.RoundToInt(nota.Inicio * Frecuencia));
            for (int i = desde; i < muestras.Length; i++)
            {
                float t = i / (float)Frecuencia - nota.Inicio;
                if (t >= largo) break;
                float subida = Mathf.Min(1f, t / Subida);
                float bajada = Mathf.Exp(-9f * t / largo);
                muestras[i] += nota.Ganancia * relativa * subida * bajada * Mathf.Sin(2f * Mathf.PI * nota.Frecuencia * multiplo * t);
            }
        }

        static AudioClip Clip(string nombre, Nota[] notas, float cola = 0f)
        {
            var muestras = Muestras(notas, cola);
            var clip = AudioClip.Create(nombre, muestras.Length, 1, Frecuencia, false);
            clip.SetData(muestras, 0);
            return clip;
        }
    }
}
