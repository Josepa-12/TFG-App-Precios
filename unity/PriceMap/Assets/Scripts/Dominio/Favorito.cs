using System;
namespace PriceMap.Dominio
{
    public sealed class Favorito
    {
        public string LugarId { get; }
        public string Id => LugarId;
        public DateTime Creado { get; }
        public bool EsPunto { get; }
        public string Nombre { get; }
        public Coordenada Posicion { get; }
        public string Direccion { get; }
        public Favorito(string lugarId, DateTime creado) { LugarId = lugarId; Creado = creado; }
        public Favorito(string id, DateTime creado, string nombre, Coordenada posicion, string direccion)
        { LugarId = id; Creado = creado; EsPunto = true; Nombre = nombre; Posicion = posicion; Direccion = direccion; }
    }
    public sealed class ElementoFavorito
    {
        public Favorito Favorito { get; }
        public Lugar Lugar { get; }
        public string Id => Favorito.Id;
        public string Nombre => Lugar?.Nombre ?? Favorito.Nombre;
        public Coordenada Posicion => Lugar?.Posicion ?? Favorito.Posicion;
        public ElementoFavorito(Favorito favorito, Lugar lugar = null) { Favorito = favorito; Lugar = lugar; }
    }
}
