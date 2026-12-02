using System;
using System.Text.RegularExpressions;

namespace PriceMap.Dominio
{
    public sealed class Aporte
    {
        public string Id { get; }
        public string LugarId { get; }
        public string ConceptoId { get; }
        /// <summary>Importe del aporte fijo; 0 en un tramo.</summary>
        public int ImporteCent { get; }
        /// <summary>Solo en un tramo (hostelería).</summary>
        public int? MinCent { get; }
        public int? MaxCent { get; }
        /// <summary>«confirmacion», «distinto», «pionero» o «tramo».</summary>
        public string Tipo { get; }
        public bool EsTramo => Tipo == "tramo";
        public FormaPrecio Forma => EsTramo ? FormaPrecio.Rango : FormaPrecio.Fijo;

        public Aporte(string lugarId, string conceptoId, int importeCent, string id = null, string tipo = "confirmacion")
        {
            id = Validar(id, lugarId, conceptoId);
            if ((tipo != "confirmacion" && tipo != "distinto" && tipo != "pionero") || importeCent <= 0 || importeCent > ParametrosNegocio.AporteMaximoCent)
                throw new ArgumentException("Aporte no válido.");
            Tipo = tipo; Id = id; LugarId = lugarId; ConceptoId = conceptoId; ImporteCent = importeCent;
        }

        Aporte(string id, string lugarId, string conceptoId, int importeCent, string tipo)
        {
            Id = Validar(id, lugarId, conceptoId);
            if (importeCent <= 0 || importeCent > ParametrosNegocio.AporteMaximoCent) throw new ArgumentException("Aporte no válido.");
            LugarId = lugarId; ConceptoId = conceptoId; ImporteCent = importeCent; Tipo = tipo;
        }

        /// <summary>
        /// 4.9b: aporte fijo rehecho de su copia privada. 6.1: con el tipo guardado («confirmacion», «distinto» o «pionero»);
        /// los aportes antiguos no lo traen y queda vacío; cualquier otro texto se ignora.
        /// </summary>
        public static Aporte DeCopia(string id, string lugarId, string conceptoId, int importeCent, string tipo = null)
        {
            if (id == null) throw new ArgumentException("Aporte no válido.");
            bool conocido = tipo == "confirmacion" || tipo == "distinto" || tipo == "pionero";
            return new Aporte(id, lugarId, conceptoId, importeCent, conocido ? tipo : "");
        }

        Aporte(string lugarId, TramoGasto tramo, string id)
        {
            if (tramo == null || !TramoGasto.Existe(tramo.MinCent, tramo.MaxCent)) throw new ArgumentException("Aporte no válido.");
            Id = Validar(id, lugarId, TramoGasto.ConceptoGasto);
            LugarId = lugarId; ConceptoId = TramoGasto.ConceptoGasto; Tipo = "tramo";
            MinCent = tramo.MinCent; MaxCent = tramo.MaxCent;
        }

        /// <summary>Gasto por persona en hostelería: uno de los cinco tramos de <see cref="TramoGasto.Todos"/>.</summary>
        public static Aporte DeTramo(string lugarId, TramoGasto tramo, string id = null) => new Aporte(lugarId, tramo, id);

        static string Validar(string id, string lugarId, string conceptoId)
        {
            id ??= Guid.NewGuid().ToString("N").Substring(0, 20);
            if (!Regex.IsMatch(id, @"\A[A-Za-z0-9]{20}\z") ||
                !Regex.IsMatch(lugarId ?? "", @"\A[a-z0-9-]{1,60}\z") ||
                !Regex.IsMatch(conceptoId ?? "", @"\A[a-z0-9-]{1,60}(@[a-z0-9-]{1,60})?\z"))
                throw new ArgumentException("Aporte no válido.");
            return id;
        }
    }
}
