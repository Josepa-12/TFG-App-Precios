using System;
using System.Linq;
using System.Collections.Generic;
using PriceMap.Dominio;
using UnityEngine.UIElements;
namespace PriceMap.UI
{
    public sealed class SeccionFavoritos : VisualElement
    {
        readonly Func<string, string> textos;
        readonly VisualElement lista = new VisualElement();
        public Label Titulo { get; }
        public Button VerTodos { get; }
        public bool Expandida { get; private set; }
        public bool HayFavoritos { get; private set; }
        public readonly List<(Button boton, ElementoFavorito lugar, string anuncio)> Filas = new List<(Button, ElementoFavorito, string)>();
        public event Action Cambiados;
        public event Action<ElementoFavorito> Elegido;
        IReadOnlyList<ElementoFavorito> lugares = Array.Empty<ElementoFavorito>();
        Coordenada? posicion;
        public SeccionFavoritos(Func<string, string> textos)
        {
            this.textos = textos;
            name = "favoritos";
            var cabecera = new VisualElement(); cabecera.AddToClassList("favoritos__cabecera"); Add(cabecera);
            Titulo = new Label(textos(ClavesTexto.FavoritosTitulo)); Titulo.AddToClassList("t-label");
            Titulo.AddToClassList("buscador__titulo-cerca"); cabecera.Add(Titulo);
            Add(lista);
            lista.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                EnableInClassList("favoritos--fuente-grande", EscalaFuente.Sistema > 1f);
                EscalaFuente.Aplicar(lista, EscalaFuente.Sistema);
            });
            VerTodos = new Button(Alternar); VerTodos.AddToClassList("favoritos__todos");
            VerTodos.AddToClassList("t-label"); cabecera.Add(VerTodos);
            style.display = DisplayStyle.None;
        }
        public void Alternar() { Expandida = !Expandida; Pintar(); }
        public void Poner(IReadOnlyList<ElementoFavorito> ordenados, Coordenada? origen)
        {
            int cantidadAnterior = lugares.Count;
            lugares = ordenados; posicion = origen;
            HayFavoritos = lugares.Count > 0;
            if (lugares.Count <= 3) Expandida = false;
            // Conserva la posición y el orden completos para Ver todos, aunque las filas visibles no cambien.
            var visibles = lugares.Take(Expandida ? lugares.Count : 3).Select(l => (l.Id, Anuncio(l)));
            if (cantidadAnterior == lugares.Count && visibles.SequenceEqual(Filas.Select(f => (f.lugar.Id, f.anuncio)))) return;
            Pintar();
        }
        string Anuncio(ElementoFavorito lugar)
        {
            string distancia = posicion.HasValue ? FormatoDistancia.Texto(posicion.Value.DistanciaMetros(lugar.Posicion)) : null;
            return lugar.Nombre + (distancia == null ? "" : ", " + distancia);
        }
        void Pintar()
        {
            EscalaFuente.Olvidar(lista); lista.Clear(); Filas.Clear();
            for (int i = 0; i < (Expandida ? lugares.Count : Math.Min(3, lugares.Count)); i++)
            {
                var lugar = lugares[i];
                string anuncio = Anuncio(lugar);
                var fila = new Button(() => Elegido?.Invoke(lugar)); fila.AddToClassList("favoritos__fila");
                var circulo = new VisualElement { pickingMode = PickingMode.Ignore };
                circulo.AddToClassList("buscador__resultado-icono");
                if (!lugar.Favorito.EsPunto) circulo.AddToClassList("buscador__resultado-icono--" + HojaBuscador.Nombre(ReglaCerca.CategoriaDeTipo(lugar.Lugar?.Tipo)));
                circulo.AddToClassList("favoritos__icono");
                var icono = new VisualElement { pickingMode = PickingMode.Ignore }; icono.AddToClassList("buscador__resultado-glifo");
                if (lugar.Favorito.EsPunto)
                {
                    circulo.AddToClassList("favoritos__punto");
                    icono.generateVisualContent += mgc => ChinchetaPunto.Dibujar(mgc, icono.contentRect, icono.resolvedStyle.color, circulo.resolvedStyle.color, 0f);
                }
                else icono.generateVisualContent += mgc => IconosLugar.Dibujar(mgc.painter2D, IconosLugar.GlifoDe(lugar.Lugar?.Tipo), icono.contentRect, icono.resolvedStyle.color);
                circulo.Add(icono); fila.Add(circulo);
                var nombre = new Label(lugar.Nombre) { pickingMode = PickingMode.Ignore };
                nombre.AddToClassList("t-label"); nombre.AddToClassList("favoritos__nombre"); fila.Add(nombre);
                if (posicion.HasValue)
                {
                    var distancia = new Label(FormatoDistancia.Texto(posicion.Value.DistanciaMetros(lugar.Posicion))) { pickingMode = PickingMode.Ignore };
                    distancia.AddToClassList("t-caption"); distancia.AddToClassList("favoritos__distancia"); fila.Add(distancia);
                }
                lista.Add(fila); Filas.Add((fila, lugar, anuncio));
            }
            if (Filas.Count > 0) Filas[Filas.Count - 1].boton.AddToClassList("favoritos__fila--ultima");
            VerTodos.text = Expandida ? textos(ClavesTexto.FavoritosMenos) : Textos.Formatear(textos(ClavesTexto.FavoritosTodos), lugares.Count);
            VerTodos.style.display = lugares.Count > 3 ? DisplayStyle.Flex : DisplayStyle.None;
            Cambiados?.Invoke();
        }
        public void Mostrar(bool categorias) => style.display = categorias && HayFavoritos ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
