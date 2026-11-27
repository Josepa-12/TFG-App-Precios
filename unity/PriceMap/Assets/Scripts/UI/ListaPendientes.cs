using System;
using System.Collections.Generic;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public sealed class ListaPendientes : VisualElement
    {
        public Label Titulo { get; }
        public Label Subtitulo { get; }
        public Label Nota { get; }
        public BotonRedondo Cerrar { get; }
        public ScrollView Lista { get; }
        public readonly List<(Button boton, string id, string anuncio)> Filas = new List<(Button, string, string)>();
        readonly Action<string> elegir;
        public ListaPendientes(Action cerrar, Action<string> elegir)
        {
            this.elegir = elegir;
            name = "lista-pendientes"; AddToClassList("preguntas-velo");
            RegisterCallback<ClickEvent>(e => { if (e.target == this) cerrar(); });
            var hoja = new VisualElement(); hoja.AddToClassList("preguntas-hoja"); Add(hoja);
            var cabecera = new VisualElement(); cabecera.AddToClassList("preguntas-cabecera"); hoja.Add(cabecera);
            Titulo = HojaPregunta.Texto(Textos.T(ClavesTexto.PreguntasTitulo), "t-title"); cabecera.Add(Titulo);
            Cerrar = new BotonRedondo(Icono.Cerrar, cerrar); cabecera.Add(Cerrar);
            Lista = new ScrollView(); Lista.AddToClassList("preguntas-lista"); hoja.Add(Lista);
            Subtitulo = HojaPregunta.Texto(Textos.T(ClavesTexto.PreguntasSubtitulo), "t-body");
            Nota = HojaPregunta.Texto(Textos.T(ClavesTexto.PreguntasCaducan), "t-meta");
        }
        public void Poner(IReadOnlyList<Visita> visitas, ServicioLugares lugares)
        {
            EscalaFuente.Olvidar(Lista); Lista.Clear(); Filas.Clear(); Lista.Add(Subtitulo);
            Subtitulo.style.fontSize = StyleKeyword.Null; Nota.style.fontSize = StyleKeyword.Null;
            foreach (var visita in visitas)
            {
                var lugar = lugares?.Buscar(visita.LugarId);
                string nombre = lugar?.Nombre ?? visita.LugarId;
                string hora = HojaPregunta.Hora(visita);
                string detalle = hora + (lugar == null ? "" : " · " + lugar.Tipo);
                string anuncio = nombre + ", " + hora + (lugar == null ? "" : ", " + lugar.Tipo);
                var fila = new Button(() => elegir(visita.Id)); fila.AddToClassList("preguntas-fila");
                var color = new VisualElement { pickingMode = PickingMode.Ignore };
                color.AddToClassList("preguntas-color"); color.AddToClassList(FichaLugar.ClaseMuestra(lugar?.Plantilla ?? Plantilla.ServicioLocal));
                fila.Add(color);
                var textos = new VisualElement { pickingMode = PickingMode.Ignore }; textos.AddToClassList("preguntas-fila-textos"); fila.Add(textos);
                textos.Add(HojaPregunta.Texto(nombre, "t-label")); textos.Add(HojaPregunta.Texto(detalle, "t-meta"));
                Lista.Add(fila); Filas.Add((fila, visita.Id, anuncio));
            }
            Lista.Add(Nota);
        }
    }
}
