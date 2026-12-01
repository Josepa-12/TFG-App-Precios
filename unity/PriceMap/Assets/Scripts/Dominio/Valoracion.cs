using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PriceMap.Dominio
{
    public sealed class Valoracion
    {
        public string Id { get; }
        public string LugarId { get; }
        public IReadOnlyDictionary<string, int> Criterios { get; }
        public Valoracion(string lugarId, IReadOnlyDictionary<string, int> criterios, string id = null)
        {
            Id = id ?? Guid.NewGuid().ToString("N").Substring(0, 20);
            if (!Regex.IsMatch(Id, @"\A[A-Za-z0-9]{20}\z") || !Regex.IsMatch(lugarId ?? "", @"\A[a-z0-9-]{1,60}\z") || criterios == null || criterios.Count == 0 || criterios.Count > 3 || criterios.Any(x => !Regex.IsMatch(x.Key ?? "", @"\A[a-z-]{1,20}\z") || x.Value < 1 || x.Value > 5)) throw new ArgumentException("Valoración no válida.");
            LugarId = lugarId; Criterios = new Dictionary<string, int>(criterios);
        }
    }
}
