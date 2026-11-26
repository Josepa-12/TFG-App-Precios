using System.Collections.Generic;
using System.Linq;
namespace PriceMap.Dominio
{
    public static class ReglaFavoritos
    {
        public static IReadOnlyList<ElementoFavorito> Ordenar(IEnumerable<Favorito> favoritos, IEnumerable<Lugar> lugares,
            Coordenada? posicion, bool todos = false)
        {
            var porId = lugares.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First());
            var conocidos = favoritos.Where(f => f.EsPunto || porId.ContainsKey(f.Id))
                .Select(f => new ElementoFavorito(f, f.EsPunto ? null : porId[f.Id]));
            var ordenados = posicion.HasValue
                ? conocidos.OrderBy(x => posicion.Value.DistanciaMetros(x.Posicion)).ThenBy(x => x.Id)
                : conocidos.OrderByDescending(x => x.Favorito.Creado).ThenBy(x => x.Id);
            return (todos ? ordenados : ordenados.Take(3)).ToArray();
        }
    }
}
