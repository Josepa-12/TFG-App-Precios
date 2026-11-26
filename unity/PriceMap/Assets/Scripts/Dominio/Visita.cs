using System;
using System.Globalization;

namespace PriceMap.Dominio
{
    public sealed class Visita
    {
        public string LugarId { get; }
        public string Fecha { get; }
        public string Id => LugarId + "_" + Fecha;
        public Visita(string lugarId, DateTime ahora)
        {
            LugarId = lugarId;
            Fecha = ahora.ToUniversalTime().ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }
    }
}
