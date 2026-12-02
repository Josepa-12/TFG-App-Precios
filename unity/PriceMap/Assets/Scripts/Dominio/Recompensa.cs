using System;

namespace PriceMap.Dominio
{
    /// <summary>Lo que gana un envío (historia 4.11): monedas, XP y si fue el primer precio de verdad (pionero).</summary>
    public sealed class Recompensa
    {
        public static readonly Recompensa Nada = new Recompensa(0, 0);

        public int Monedas { get; }
        public int Xp { get; }
        public bool Pionero { get; }

        public Recompensa(int monedas, int xp, bool pionero = false)
        {
            if (monedas < 0 || xp < 0) throw new ArgumentException("Recompensa no válida.");
            Monedas = monedas; Xp = xp; Pionero = pionero;
        }

        /// <summary>Las dos juntas (la del precio y la de la valoración); pionero si lo fue alguna.</summary>
        public Recompensa Mas(Recompensa otra) => otra == null ? this
            : new Recompensa(Monedas + otra.Monedas, Xp + otra.Xp, Pionero || otra.Pionero);

        public bool EsNada => Monedas == 0 && Xp == 0;

        public override string ToString() => $"+{Monedas} monedas, +{Xp} XP" + (Pionero ? ", pionero" : "");
    }
}
