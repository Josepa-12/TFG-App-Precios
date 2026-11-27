using System;
using System.Text.RegularExpressions;

namespace PriceMap.Dominio
{
    public sealed class Aporte
    {
        public string Id { get; }
        public string LugarId { get; }
        public string ConceptoId { get; }
        public int ImporteCent { get; }
        public string Tipo => "confirmacion";
        public FormaPrecio Forma => FormaPrecio.Fijo;

        public Aporte(string lugarId, string conceptoId, int importeCent, string id = null)
        {
            id ??= Guid.NewGuid().ToString("N").Substring(0, 20);
            if (!Regex.IsMatch(id, @"\A[A-Za-z0-9]{20}\z") ||
                !Regex.IsMatch(lugarId ?? "", @"\A[a-z0-9-]{1,60}\z") ||
                !Regex.IsMatch(conceptoId ?? "", @"\A[a-z0-9-]{1,60}(@[a-z0-9-]{1,60})?\z") ||
                importeCent <= 0 || importeCent > ParametrosNegocio.AporteMaximoCent)
                throw new ArgumentException("Aporte no válido.");
            Id = id; LugarId = lugarId; ConceptoId = conceptoId; ImporteCent = importeCent;
        }
    }
}
