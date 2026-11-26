using System.Collections.Generic;
using System.Linq;
namespace PriceMap.Dominio
{
    public static class ReglaFavoritos
    {
        public static IReadOnlyList<Lugar> Ordenar(IEnumerable<Favorito> favoritos, IEnumerable<Lugar> lugares,
            Coordenada? posicion, bool todos = false)
        {
            var conocidos = favoritos.Join(lugares, f => f.LugarId, l => l.Id, (f, l) => new { Favorito = f, Lugar = l });
            var ordenados = posicion.HasValue
                ? conocidos.OrderBy(x => posicion.Value.DistanciaMetros(x.Lugar.Posicion)).ThenBy(x => x.Lugar.Id)
                : conocidos.OrderByDescending(x => x.Favorito.Creado).ThenBy(x => x.Lugar.Id);
            return (todos ? ordenados : ordenados.Take(3)).Select(x => x.Lugar).ToArray();
        }
    }
}
