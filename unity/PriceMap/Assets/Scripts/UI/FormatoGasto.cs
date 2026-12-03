using System;
using System.Collections.Generic;
using System.Globalization;
using PriceMap.Dominio;

namespace PriceMap.UI
{
    /// <summary>
    /// Textos del gasto estimado del plan (historia 9.2, es-ES): total («Entre 92 y 132 €», «45 €», «120 € o más», «desde 100 €»),
    /// avisos, coste de cada parada («40–80 €» con «×4», «20 €» con «por grupo»), desglose de una línea y lo que lee TalkBack.
    /// El Dominio da céntimos; aquí solo se formatean. Los textos van por Localization.
    /// </summary>
    public static class FormatoGasto
    {
        static string Entero(int n) => n.ToString(CultureInfo.InvariantCulture);

        /// <summary>Importe de una parada o línea: «40–80 €», «32 €», «desde 60 €» o «100 € o más».</summary>
        public static string Importe(int minCent, int? maxCent, bool desde, Func<string, string> textos = null)
        {
            textos ??= Textos.T;
            if (desde) return Textos.Formatear(textos(ClavesTexto.PlanGastoDesde), FormatoPrecio.Euros(minCent));
            if (!maxCent.HasValue) return Textos.Formatear(textos(ClavesTexto.PlanGastoOMas), FormatoPrecio.Euros(minCent));
            if (maxCent.Value == minCent) return FormatoPrecio.Euros(minCent);
            return Textos.Formatear(textos(ClavesTexto.FichaPrecioRango), FormatoPrecio.Numero(minCent), FormatoPrecio.Euros(maxCent.Value));
        }

        /// <summary>Total del plan: rango con «Entre», un importe, «120 € o más» o «desde 100 €» si solo hay «desde» y un importe.</summary>
        public static string Total(TotalPlan t, Func<string, string> textos = null)
        {
            textos ??= Textos.T;
            if (!t.MaxCent.HasValue) return Textos.Formatear(textos(ClavesTexto.PlanGastoOMas), FormatoPrecio.Euros(t.MinCent));
            if (t.MaxCent.Value == t.MinCent)
                return t.Desde ? Textos.Formatear(textos(ClavesTexto.PlanGastoDesde), FormatoPrecio.Euros(t.MinCent)) : FormatoPrecio.Euros(t.MinCent);
            return Textos.Formatear(textos(ClavesTexto.PlanGastoEntre), FormatoPrecio.Numero(t.MinCent), FormatoPrecio.Euros(t.MaxCent.Value));
        }

        /// <summary>«para 4 personas» (o «para 1 persona»).</summary>
        public static string Para(int personas, Func<string, string> textos = null)
        {
            textos ??= Textos.T;
            return personas == 1 ? textos(ClavesTexto.PlanGastoParaUna) : Textos.Formatear(textos(ClavesTexto.PlanGastoPara), Entero(personas));
        }

        /// <summary>Avisos de debajo del total: paradas sin precio, precios «desde» y «más de». Vacío si no hace falta ninguno.</summary>
        public static List<string> Avisos(TotalPlan t, Func<string, string> textos = null)
        {
            textos ??= Textos.T;
            var l = new List<string>();
            if (t.SinPrecio == 1) l.Add(textos(ClavesTexto.PlanAvisoSinPrecio));
            else if (t.SinPrecio > 1) l.Add(Textos.Formatear(textos(ClavesTexto.PlanAvisoSinPrecioVarias), Entero(t.SinPrecio)));
            if (t.Desde) l.Add(textos(ClavesTexto.PlanAvisoDesde));
            if (!t.MaxCent.HasValue) l.Add(textos(ClavesTexto.PlanAvisoMas));
            return l;
        }

        /// <summary>Coste de una parada a la derecha de su fila: importe y nota («×4», «por grupo» o vacía).</summary>
        public static (string importe, string nota) Coste(GastoParada g, Func<string, string> textos = null)
        {
            textos ??= Textos.T;
            if (g == null || !g.TienePrecio) return (textos(ClavesTexto.PlanGastoSinPrecio), "");
            string importe = Importe(g.MinCent, g.MaxCent, g.Desde, textos);
            string nota = "";
            if (g.PorPersona)
            {
                foreach (var l in g.Lineas) if (!l.PorGrupo) { nota = Textos.Formatear(textos(ClavesTexto.PlanGastoPorPersona), Entero(l.Multiplicador)); break; }
            }
            else if (g.PorGrupo) nota = textos(ClavesTexto.PlanGastoPorGrupo);
            return (importe, nota);
        }

        /// <summary>Desglose de una línea: «8 € × 4 personas · 32 €» o «20 € · una vez para el grupo».</summary>
        public static string Desglose(LineaGasto l, Func<string, string> textos = null)
        {
            textos ??= Textos.T;
            string unitario = Importe(l.UnitarioMinCent, l.UnitarioMaxCent, l.Desde, textos);
            if (l.PorGrupo) return Textos.Formatear(textos(ClavesTexto.PlanGastoDesgloseGrupo), unitario);
            string total = Importe(l.MinCent, l.MaxCent, l.Desde, textos);
            return l.Multiplicador == 1
                ? Textos.Formatear(textos(ClavesTexto.PlanGastoDesglosePersona), unitario, total)
                : Textos.Formatear(textos(ClavesTexto.PlanGastoDesglosePersonas), unitario, Entero(l.Multiplicador), total);
        }

        // Lo que lee TalkBack: «40 a 80 euros», «32 euros», «desde 60 euros», «100 euros o más» (los euros vienen de FormatoPrecio.Hablado)
        static string Dicho(int minCent, int? maxCent, bool desde, Func<string, string> textos)
        {
            if (desde) return Textos.Formatear(textos(ClavesTexto.PlanGastoHabladoDesde), FormatoPrecio.Hablado(minCent));
            if (!maxCent.HasValue) return Textos.Formatear(textos(ClavesTexto.PlanGastoHabladoOMas), FormatoPrecio.Hablado(minCent));
            if (maxCent.Value == minCent) return FormatoPrecio.Hablado(minCent);
            return Textos.Formatear(textos(ClavesTexto.PlanGastoHabladoRango), FormatoPrecio.Numero(minCent), FormatoPrecio.Hablado(maxCent.Value));
        }

        /// <summary>Coste de una parada para TalkBack («40 a 80 euros», «20 euros, por grupo», «sin precio»).</summary>
        public static string Hablado(GastoParada g, Func<string, string> textos = null)
        {
            textos ??= Textos.T;
            if (g == null || !g.TienePrecio) return textos(ClavesTexto.PlanGastoHabladoSin);
            string dicho = Dicho(g.MinCent, g.MaxCent, g.Desde, textos);
            return g.PorGrupo ? Textos.Formatear(textos(ClavesTexto.PlanGastoHabladoGrupo), dicho) : dicho;
        }

        /// <summary>Total para TalkBack: «Gasto estimado entre 60 y 100 euros, para 4 personas».</summary>
        public static string TotalHablado(TotalPlan t, Func<string, string> textos = null)
        {
            textos ??= Textos.T;
            string dicho;
            if (t.MaxCent.HasValue && t.MaxCent.Value != t.MinCent)
                dicho = Textos.Formatear(textos(ClavesTexto.PlanGastoHabladoEntre), FormatoPrecio.Numero(t.MinCent), FormatoPrecio.Hablado(t.MaxCent.Value));
            else dicho = Dicho(t.MinCent, t.MaxCent, t.Desde && t.MaxCent.HasValue, textos);
            return t.Personas == 1
                ? Textos.Formatear(textos(ClavesTexto.PlanGastoAnuncioUna), dicho)
                : Textos.Formatear(textos(ClavesTexto.PlanGastoAnuncio), dicho, Entero(t.Personas));
        }
    }
}
