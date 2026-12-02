using System;

namespace PriceMap.Dominio
{
    /// <summary>Nivel de un cliente por su XP (historia 4.11): nivel = 1 + xp / 150, progreso = xp % 150 de 150.</summary>
    public readonly struct Nivel
    {
        public long Numero { get; }
        public int Progreso { get; }
        public int Total => ParametrosNegocio.XpPorNivel;

        Nivel(long numero, int progreso) { Numero = numero; Progreso = progreso; }

        /// <summary>XP negativa (no debería haberla) cuenta como 0.</summary>
        public static Nivel De(long xp)
        {
            xp = Math.Max(0, xp);
            return new Nivel(1 + xp / ParametrosNegocio.XpPorNivel, (int)(xp % ParametrosNegocio.XpPorNivel));
        }

        public override string ToString() => $"Nivel {Numero} ({Progreso}/{Total})";
    }
}
