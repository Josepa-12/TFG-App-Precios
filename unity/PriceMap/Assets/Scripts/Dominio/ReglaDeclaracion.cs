using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Qué está mal en un concepto declarado (historia 8.3). «Importe» es el importe del precio fijo o «desde» y el mínimo de
    /// un rango; «Máximo», el máximo del rango. Los errores se ponen junto a su campo, todos a la vez.
    /// </summary>
    public enum ErrorDeclaracion
    {
        NombreCorto, NombreLargo, NombreRepetido, UnidadLarga,
        ImporteCero, ImporteAlto, MaximoCero, MaximoAlto, RangoInvertido,
        HorasIguales, SinDias, SinTipoCliente, TipoClienteLargo, DemasiadasVariantes,
    }

    /// <summary>Un error y la variante a la que se refiere (-1: el concepto).</summary>
    public readonly struct FalloDeclaracion : IEquatable<FalloDeclaracion>
    {
        public ErrorDeclaracion Error { get; }
        public int Variante { get; }
        public FalloDeclaracion(ErrorDeclaracion error, int variante = -1) { Error = error; Variante = variante; }
        public bool Equals(FalloDeclaracion o) => Error == o.Error && Variante == o.Variante;
        public override bool Equals(object obj) => obj is FalloDeclaracion o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(Error, Variante);
        public override string ToString() => Variante < 0 ? Error.ToString() : Error + "@" + Variante;
    }

    /// <summary>
    /// Reglas puras de las declaraciones del negocio (historia 8.3, FR45, FR60, NFR-6): validación, id del concepto (slug del
    /// nombre, AD-11), id de las variantes y paso a precio. Las reglas de Firestore repiten estos límites.
    /// </summary>
    public static class ReglaDeclaracion
    {
        public const int MinutosDia = 24 * 60;

        /// <summary>Nombre para el id: minúsculas, sin tildes, solo [a-z0-9] y «-», como mucho 60 caracteres. Vacío si no hay letras.</summary>
        public static string Slug(string texto, int maximo = 60)
        {
            if (string.IsNullOrEmpty(texto)) return "";
            var sb = new StringBuilder();
            bool separar = false;
            foreach (var c in texto.Normalize(NormalizationForm.FormD))
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == UnicodeCategory.NonSpacingMark || cat == UnicodeCategory.SpacingCombiningMark || cat == UnicodeCategory.EnclosingMark) continue;
                char m = char.ToLowerInvariant(c);
                if ((m >= 'a' && m <= 'z') || (m >= '0' && m <= '9'))
                {
                    if (separar && sb.Length > 0) sb.Append('-');
                    separar = false;
                    sb.Append(m);
                }
                else separar = true;
            }
            var slug = sb.ToString();
            if (slug.Length > maximo) slug = slug.Substring(0, maximo).TrimEnd('-');
            return slug;
        }

        /// <summary>El id de un concepto declarado nuevo: el slug de su nombre.</summary>
        public static string IdConcepto(string nombre) => Slug((nombre ?? "").Trim());

        /// <summary>
        /// El id (sufijo de «concepto@variante») de una variante: «horario», «dias» o «cliente-jubilados», con «-2», «-3»… si el
        /// concepto ya tiene otra con el mismo.
        /// </summary>
        public static string IdVariante(ConceptoDeclarado concepto, VarianteDeclarada variante)
        {
            string baseId = variante.Tipo == TipoCondicion.Horario ? "horario"
                : variante.Tipo == TipoCondicion.Dia ? "dias"
                : "cliente-" + Slug(variante.TipoCliente, ParametrosNegocio.DeclaracionClienteMaximo);
            baseId = baseId.TrimEnd('-');
            string id = baseId;
            for (int n = 2; concepto.Variantes.Any(o => !ReferenceEquals(o, variante) && o.Id == id); n++) id = baseId + "-" + n.ToString(CultureInfo.InvariantCulture);
            return id;
        }

        /// <summary>Pone el id del concepto (si falta) y el de sus variantes (las que no lo tienen). Hay que llamarlo con el concepto válido.</summary>
        public static void PonerIds(ConceptoDeclarado concepto)
        {
            concepto.Nombre = (concepto.Nombre ?? "").Trim();
            if (string.IsNullOrEmpty(concepto.Id)) concepto.Id = IdConcepto(concepto.Nombre);
            foreach (var v in concepto.Variantes) if (string.IsNullOrEmpty(v.Id)) v.Id = IdVariante(concepto, v);
        }

        /// <summary>
        /// Todo lo que está mal, a la vez (vacío si vale). <paramref name="otrosIds"/> son los ids de los demás conceptos del
        /// local: un concepto nuevo no puede repetir el nombre (el id) de otro. Los espacios de los extremos no cuentan.
        /// </summary>
        public static IReadOnlyList<FalloDeclaracion> Validar(ConceptoDeclarado c, IEnumerable<string> otrosIds = null, bool nombreEditable = true)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            var fallos = new List<FalloDeclaracion>();
            string nombre = (c.Nombre ?? "").Trim();
            string id = string.IsNullOrEmpty(c.Id) ? IdConcepto(nombre) : c.Id;
            // Nombre, área y unidad de un concepto de la web vienen dados y no se editan: solo se validan los que escribe el usuario
            if (nombreEditable)
            {
                if (nombre.Length > ParametrosNegocio.DeclaracionNombreMaximo) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.NombreLargo));
                else if (nombre.Length < ParametrosNegocio.DeclaracionNombreMinimo || id.Length == 0) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.NombreCorto));
                else if (string.IsNullOrEmpty(c.Id) && otrosIds != null && otrosIds.Contains(id)) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.NombreRepetido));
                if ((c.Unidad ?? "").Trim().Length > ParametrosNegocio.DeclaracionUnidadMaxima) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.UnidadLarga));
            }
            ValidarPrecio(c.Forma, c.ImporteCent, c.MaxCent, -1, fallos);
            if (c.Variantes.Count > ParametrosNegocio.DeclaracionVariantesMaximo) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.DemasiadasVariantes));
            for (int i = 0; i < c.Variantes.Count; i++) ValidarVariante(c.Variantes[i], i, fallos);
            return fallos;
        }

        /// <summary>Lo que está mal en una variante sola (su índice en los fallos es 0).</summary>
        public static IReadOnlyList<FalloDeclaracion> ValidarVariante(VarianteDeclarada variante)
        {
            if (variante == null) throw new ArgumentNullException(nameof(variante));
            var fallos = new List<FalloDeclaracion>();
            ValidarVariante(variante, 0, fallos);
            return fallos;
        }

        static void ValidarVariante(VarianteDeclarada v, int i, List<FalloDeclaracion> fallos)
        {
            switch (v.Tipo)
            {
                case TipoCondicion.Horario:
                    // Una franja puede cruzar la medianoche (22→02): solo son un error las dos horas iguales o fuera del día
                    if (v.DesdeMinutos == v.HastaMinutos || v.DesdeMinutos < 0 || v.DesdeMinutos >= MinutosDia || v.HastaMinutos < 0 || v.HastaMinutos >= MinutosDia)
                        fallos.Add(new FalloDeclaracion(ErrorDeclaracion.HorasIguales, i));
                    break;
                case TipoCondicion.Dia:
                    if (v.Dias == null || v.Dias.Count == 0) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.SinDias, i));
                    break;
                default:
                    string cliente = (v.TipoCliente ?? "").Trim();
                    if (cliente.Length == 0 || Slug(cliente).Length == 0) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.SinTipoCliente, i));
                    else if (cliente.Length > ParametrosNegocio.DeclaracionClienteMaximo) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.TipoClienteLargo, i));
                    break;
            }
            ValidarPrecio(v.Forma, v.ImporteCent, v.MaxCent, i, fallos);
        }

        static void ValidarPrecio(FormaDeclarada forma, int importe, int max, int variante, List<FalloDeclaracion> fallos)
        {
            if (forma == FormaDeclarada.Consultar) return;
            if (importe <= 0) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.ImporteCero, variante));
            else if (importe > ParametrosNegocio.AporteMaximoCent) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.ImporteAlto, variante));
            if (forma != FormaDeclarada.Rango) return;
            if (max <= 0) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.MaximoCero, variante));
            else if (max > ParametrosNegocio.AporteMaximoCent) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.MaximoAlto, variante));
            else if (importe > 0 && max <= importe) fallos.Add(new FalloDeclaracion(ErrorDeclaracion.RangoInvertido, variante));
        }

        /// <summary>El precio de la forma y los importes, o null si es «a consultar».</summary>
        public static ValorPrecio? Valor(FormaDeclarada forma, int importeCent, int maxCent)
        {
            switch (forma)
            {
                case FormaDeclarada.Fijo: return ValorPrecio.Fijo(importeCent);
                case FormaDeclarada.Desde: return ValorPrecio.Desde(importeCent);
                case FormaDeclarada.Rango: return ValorPrecio.Rango(importeCent, maxCent);
                default: return null;
            }
        }

        /// <summary>La declaración (con su fecha) de la forma y los importes; «a consultar» si no hay importe.</summary>
        public static Declaracion ADeclaracion(FormaDeclarada forma, int importeCent, int maxCent, DateTime fecha)
        {
            var valor = Valor(forma, importeCent, maxCent);
            return valor.HasValue ? new Declaracion(valor.Value, fecha) : Declaracion.AConsultar(fecha);
        }

        /// <summary>La condición de la variante; lanza si no vale (hay que validar antes).</summary>
        public static CondicionVariante Condicion(VarianteDeclarada v)
        {
            switch (v.Tipo)
            {
                case TipoCondicion.Horario: return CondicionVariante.Horario(TimeSpan.FromMinutes(v.DesdeMinutos), TimeSpan.FromMinutes(v.HastaMinutos));
                case TipoCondicion.Dia: return CondicionVariante.EnDias(v.Dias.ToArray());
                default: return CondicionVariante.DeCliente(v.TipoCliente.Trim());
            }
        }

        /// <summary>Nombre en el documento de cada forma («fijo», «desde», «rango», «consultar»).</summary>
        public static string Clave(FormaDeclarada f) => f == FormaDeclarada.Fijo ? "fijo" : f == FormaDeclarada.Desde ? "desde" : f == FormaDeclarada.Rango ? "rango" : "consultar";
        public static FormaDeclarada? DeClave(string clave) =>
            clave == "fijo" ? FormaDeclarada.Fijo : clave == "desde" ? FormaDeclarada.Desde : clave == "rango" ? FormaDeclarada.Rango : clave == "consultar" ? FormaDeclarada.Consultar : (FormaDeclarada?)null;
    }
}
