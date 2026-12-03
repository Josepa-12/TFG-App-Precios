using System;
using System.Collections.Generic;

namespace PriceMap.Dominio
{
    /// <summary>Forma de un precio declarado por el negocio (historia 8.3): fijo, «desde», rango por persona o «a consultar».</summary>
    public enum FormaDeclarada { Fijo, Desde, Rango, Consultar }

    /// <summary>
    /// Una variante declarada de un concepto (horario, días o tipo de cliente; un solo tipo por variante) con su propio precio.
    /// Las horas van en minutos desde las 0:00 (0–1439) y pueden cruzar la medianoche. Los días y el id de la variante (el
    /// sufijo de «concepto@variante») los pone <see cref="ReglaDeclaracion"/>.
    /// </summary>
    public sealed class VarianteDeclarada
    {
        public string Id = "";
        public TipoCondicion Tipo = TipoCondicion.Horario;
        public int DesdeMinutos = 20 * 60, HastaMinutos;
        public List<DayOfWeek> Dias = new List<DayOfWeek>();
        public string TipoCliente = "";
        public FormaDeclarada Forma = FormaDeclarada.Fijo;
        /// <summary>Importe de un precio fijo o «desde»; en un rango, su mínimo (céntimos).</summary>
        public int ImporteCent;
        public int MaxCent;

        public VarianteDeclarada Clonar() => new VarianteDeclarada
        {
            Id = Id, Tipo = Tipo, DesdeMinutos = DesdeMinutos, HastaMinutos = HastaMinutos, Dias = new List<DayOfWeek>(Dias),
            TipoCliente = TipoCliente, Forma = Forma, ImporteCent = ImporteCent, MaxCent = MaxCent,
        };
    }

    /// <summary>
    /// Un concepto con el precio que declara el negocio (historia 8.3): lo que se guarda en
    /// <c>lugares/&lt;id&gt;/declaraciones/&lt;conceptoId&gt;</c> y lo que se edita. El id es el del concepto (el de la web si ya
    /// existía, o el de su nombre). No hay nada calculado (AD-3): el precio mostrado sale de <see cref="ReglaDeclaracionesLugar"/>.
    /// </summary>
    public sealed class ConceptoDeclarado
    {
        public string Id = "";
        public string Area = "";
        public string Nombre = "";
        public string Unidad = "";
        public FormaDeclarada Forma = FormaDeclarada.Fijo;
        /// <summary>Importe de un precio fijo o «desde»; en un rango, su mínimo (céntimos).</summary>
        public int ImporteCent;
        public int MaxCent;
        public List<VarianteDeclarada> Variantes = new List<VarianteDeclarada>();
        /// <summary>Fecha (del servidor) en que se declaró; al leer. Al escribir no se usa: la pone el servidor.</summary>
        public DateTime Actualizado;

        public ConceptoDeclarado Clonar()
        {
            var c = new ConceptoDeclarado
            {
                Id = Id, Area = Area, Nombre = Nombre, Unidad = Unidad, Forma = Forma, ImporteCent = ImporteCent, MaxCent = MaxCent,
                Actualizado = Actualizado,
            };
            foreach (var v in Variantes) c.Variantes.Add(v.Clonar());
            return c;
        }
    }
}
