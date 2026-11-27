using System;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    // Las hojas aparecen sin transición: también respetan reducir animaciones.
    public class HojaPregunta : VisualElement
    {
        public ScrollView Contenido { get; }
        public Label Fecha { get; }
        public Label Titulo { get; }
        public Label Explicacion { get; }
        public Button MasTarde { get; }
        public HojaPregunta(Visita visita, Lugar lugar, Action cerrar)
        {
            name = "hoja-pregunta";
            AddToClassList("preguntas-velo");
            RegisterCallback<ClickEvent>(e => { if (e.target == this) cerrar(); });
            Contenido = new ScrollView();
            Contenido.AddToClassList("preguntas-hoja");
            Add(Contenido);
            Fecha = Texto(Textos.Formatear(Textos.T(ClavesTexto.PreguntaVisita), Hora(visita, true)), "t-meta");
            Titulo = Texto(Textos.Formatear(Textos.T(ClavesTexto.PreguntaNotificacionTitulo), lugar?.Nombre ?? visita.LugarId), "t-title");
            Explicacion = Texto(Textos.T(ClavesTexto.PreguntaNotificacionTexto), "t-body");
            Contenido.Add(Fecha); Contenido.Add(Titulo); Contenido.Add(Explicacion);
            MasTarde = new Button(cerrar) { text = Textos.T(ClavesTexto.PreguntaMasTarde), name = "pregunta-mas-tarde" };
            MasTarde.AddToClassList("preguntas-mas-tarde"); MasTarde.AddToClassList("t-label");
            Contenido.Add(MasTarde);
        }
        internal static Label Texto(string texto, string clase)
        {
            var l = new Label(texto) { pickingMode = PickingMode.Ignore };
            l.AddToClassList(clase); l.AddToClassList("preguntas-texto"); return l;
        }
        public static string Hora(Visita visita, bool minuscula = false)
        {
            var local = visita.Creado?.ToLocalTime() ?? DateTime.Now;
            bool hoy = local.Date == DateTime.Now.Date;
            string clave = minuscula ? (hoy ? ClavesTexto.PreguntaHoy : ClavesTexto.PreguntaAyer)
                : (hoy ? ClavesTexto.PreguntasHoy : ClavesTexto.PreguntasAyer);
            return Textos.Formatear(Textos.T(clave), local.ToString("HH:mm"));
        }
    }
}
