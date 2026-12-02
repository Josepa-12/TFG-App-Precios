using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PriceMap.Dominio
{
    /// <summary>
    /// Aviso anónimo de que un precio está mal (historia 7.1; AD-17): lugar, concepto (o «*» si el negocio ha cerrado),
    /// motivo y peso. Sin autor y sin texto libre. La hora real la pone el servidor; <see cref="Creado"/> solo sirve para el
    /// día (UTC) de la copia privada, que impide avisar dos veces del mismo concepto el mismo día.
    /// </summary>
    public sealed class Aviso
    {
        /// <summary>Concepto de un aviso «El negocio ha cerrado».</summary>
        public const string TodoElNegocio = "*";

        /// <summary>Id del documento público (20 alfanuméricos al azar; no dice nada del usuario).</summary>
        public string Id { get; }
        public string LugarId { get; }
        public string ConceptoId { get; }
        public TipoAviso Tipo { get; }
        public double Peso { get; }
        public DateTime Creado { get; }
        /// <summary>Día UTC (AAAAMMDD).</summary>
        public string Fecha { get; }
        /// <summary>Id de la copia privada: lugar_concepto_AAAAMMDD (un aviso por usuario, concepto y día).</summary>
        public string CopiaId => LugarId + "_" + ConceptoId + "_" + Fecha;
        public bool EsDelNegocio => ConceptoId == TodoElNegocio;

        /// <exception cref="ArgumentException">Ids mal formados, «*» con otro motivo que «cerrado» (o al revés) o peso que no es uno de los tres.</exception>
        public Aviso(string lugarId, string conceptoId, TipoAviso tipo, double peso, DateTime creado, string id = null)
        {
            id ??= Guid.NewGuid().ToString("N").Substring(0, 20);
            if (!Regex.IsMatch(id, @"\A[A-Za-z0-9]{20}\z") ||
                !Regex.IsMatch(lugarId ?? "", @"\A[a-z0-9-]{1,60}\z") ||
                !Regex.IsMatch(conceptoId ?? "", @"\A([a-z0-9-]{1,60}(@[a-z0-9-]{1,60})?|\*)\z") ||
                !Enum.IsDefined(typeof(TipoAviso), tipo) ||
                (conceptoId == TodoElNegocio) != (tipo == TipoAviso.Cerrado) || !ReglaPeso.Valido(peso))
                throw new ArgumentException("Aviso no válido.");
            Id = id; LugarId = lugarId; ConceptoId = conceptoId; Tipo = tipo; Peso = peso;
            Creado = creado.ToUniversalTime();
            Fecha = Creado.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }
    }
}
