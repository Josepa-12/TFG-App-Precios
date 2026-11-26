using System;
namespace PriceMap.Dominio
{
    public sealed class Favorito
    {
        public string LugarId { get; }
        public DateTime Creado { get; }
        public Favorito(string lugarId, DateTime creado) { LugarId = lugarId; Creado = creado; }
    }
}
