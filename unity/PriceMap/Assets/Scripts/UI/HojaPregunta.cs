using System;
using System.Collections.Generic;
using System.Globalization;
using PriceMap.Dominio;
using PriceMap.Aplicacion;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public class HojaPregunta : VisualElement
    {
        public ScrollView Contenido { get; }
        public string VisitaId => visita.Id;
        public Label ErrorEnvio { get; private set; }
        public Label Fecha { get; private set; }
        public Label Titulo { get; private set; }
        public Label Explicacion { get; private set; }
        public Label Cabecera { get; private set; }
        public Button MasTarde { get; private set; }
        public readonly List<Label> TextosPaso = new List<Label>();
        public readonly List<(Button boton, string anuncio, Action accion)> Botones = new List<(Button, string, Action)>();
        readonly Visita visita;
        readonly Lugar lugar;
        readonly Action cerrar;
        ServicioAportes servicio;
        internal void ConServicio(ServicioAportes valor) => servicio = valor;
        public HojaPregunta(Visita visita, Lugar lugar, Action cerrar, ServicioAportes servicio = null)
        {
            this.visita = visita; this.lugar = lugar; this.cerrar = cerrar; this.servicio = servicio;
            name = "hoja-pregunta"; AddToClassList("preguntas-velo");
            RegisterCallback<ClickEvent>(e => { if (e.target == this) cerrar(); });
            Contenido = new ScrollView(); Contenido.AddToClassList("preguntas-hoja"); Add(Contenido);
            Pintar(servicio?.Flujo, servicio?.Error, servicio?.Enviando ?? false);
        }
        Label Linea(string texto, string clase = "t-body")
        { var l = Texto(texto, clase); Contenido.Add(l); TextosPaso.Add(l); return l; }
        Button Boton(string texto, Action accion, string clase, VisualElement padre = null)
        {
            var b = new Button(accion) { text = texto };
            b.AddToClassList("pregunta-boton"); b.AddToClassList("t-label"); b.AddToClassList(clase);
            (padre ?? Contenido).Add(b); Botones.Add((b, texto, accion)); return b;
        }
        static string T(string clave) => Textos.T(clave);
        public static string Nombre(OpcionPregunta o) => o.NombreConcepto + (o.Condicion == null ? "" : " · " + FilaConcepto.TextoCondicion(o.Condicion, Textos.T));
        public void Pintar(FlujoPregunta flujo, string error, bool enviando)
        {
            Contenido.Clear(); Contenido.scrollOffset = UnityEngine.Vector2.zero;
            TextosPaso.Clear(); Botones.Clear();
            Fecha = Cabecera = Explicacion = ErrorEnvio = null; MasTarde = null;
            if (error == ServicioAportes.VisitaSinRespuestas)
            {
                Titulo = Linea(T(ClavesTexto.PreguntaCaducada), "t-title");
                Explicacion = Linea(T(ClavesTexto.PreguntaCaducadaTexto));
                MasTarde = Boton(T(ClavesTexto.PreguntaCerrar), cerrar, "pregunta-principal"); return;
            }
            if (flujo == null && !string.IsNullOrEmpty(error))
            {
                Titulo = Linea(T(ClavesTexto.PreguntaError), "t-title");
                MasTarde = Boton(T(ClavesTexto.PreguntaCerrar), cerrar, "pregunta-principal"); return;
            }
            var paso = flujo?.Paso ?? PasoPregunta.HasIdo;
            if (paso == PasoPregunta.Gracias || paso == PasoPregunta.GraciasNoFui) return;
            if (paso != PasoPregunta.HasIdo)
            {
                var fila = new VisualElement(); fila.AddToClassList("pregunta-navegacion"); Contenido.Add(fila);
                Boton(T(ClavesTexto.PreguntaAtras), () => servicio?.Atras(), "pregunta-textual", fila);
                MasTarde = Boton(T(ClavesTexto.PreguntaMasTarde), cerrar, "pregunta-textual", fila);
            }
            int m = 1 + (flujo?.Opciones.Count > 1 ? 1 : 0) + (flujo?.Opciones.Count > 0 ? 1 : 0);
            int n = paso == PasoPregunta.HasIdo ? 1 : paso == PasoPregunta.QueUsaste ? 2 : m;
            if (m > 1) Cabecera = Linea(Textos.Formatear(T(ClavesTexto.PreguntaPaso), n.ToString(), m.ToString()), "t-meta");
            string nombre = lugar?.Nombre ?? visita.LugarId;
            if (paso == PasoPregunta.HasIdo)
            {
                Titulo = Linea(Textos.Formatear(T(ClavesTexto.PreguntaHasIdo), nombre), "t-title");
                Fecha = Linea(Textos.Formatear(T(ClavesTexto.PreguntaVisita), Hora(visita, true)), "t-meta");
                if (flujo != null) Boton(T(ClavesTexto.PreguntaSiFui), () => servicio?.HasIdo(true), "pregunta-principal");
                MasTarde = Boton(T(ClavesTexto.PreguntaMasTarde), cerrar, "pregunta-secundario");
                if (flujo != null) Boton(T(ClavesTexto.PreguntaNoFui), () => servicio?.HasIdo(false), "pregunta-textual");
            }
            else if (paso == PasoPregunta.QueUsaste)
            {
                Titulo = Linea(Textos.Formatear(T(ClavesTexto.PreguntaQueUsaste), nombre), "t-title");
                Explicacion = Linea(T(ClavesTexto.PreguntaElige));
                foreach (var o in flujo.Opciones)
                {
                    string precio = o.Precio.TienePrecio ? FilaConcepto.TextoPrecio(o.Precio, Textos.T) : T(ClavesTexto.PreguntaSinPrecio);
                    var b = Boton(Nombre(o) + ", " + precio, () => servicio?.Elegir(o.ConceptoId), "pregunta-opcion");
                    b.text = "";
                    var etiqueta = Texto(Nombre(o), "t-label"); etiqueta.AddToClassList("pregunta-opcion-nombre"); b.Add(etiqueta);
                    var importe = Texto(precio, "t-meta"); importe.AddToClassList("pregunta-opcion-precio");
                    if (o.Precio.TienePrecio) importe.AddToClassList("pregunta-opcion-importe");
                    b.Add(importe);
                }
            }
            else if (paso == PasoPregunta.TeCosto)
            {
                string precio = FormatoPrecio.Euros(flujo.ImporteCent.Value);
                Titulo = Linea(Textos.Formatear(T(ClavesTexto.PreguntaTeCosto), precio), "t-title");
                Explicacion = Linea(Nombre(flujo.Elegida));
                if (!string.IsNullOrEmpty(error))
                {
                    ErrorEnvio = Linea(T(ClavesTexto.PreguntaError));
                    ErrorEnvio.AddToClassList("pregunta-error");
                }
                Boton(enviando ? T(ClavesTexto.PreguntaEnviando) : Textos.Formatear(T(ClavesTexto.PreguntaSiPrecio), precio), () => { if (servicio != null) _ = servicio.Confirmar(); }, "pregunta-principal");
                Boton(T(ClavesTexto.PreguntaNoPrecio), () => servicio?.OtroPrecio(), "pregunta-secundario");
            }
            else
            {
                Titulo = Linea(T(ClavesTexto.PreguntaCuanto), "t-title");
                Explicacion = Linea(T(ClavesTexto.PreguntaPronto));
            }
            foreach (var b in Botones) b.boton.SetEnabled(!enviando);
        }
        internal static Label Texto(string texto, string clase)
        {
            var l = new Label(texto) { pickingMode = PickingMode.Ignore };
            l.AddToClassList(clase); l.AddToClassList("preguntas-texto"); return l;
        }
        public static string Hora(Visita visita, bool minuscula = false)
        {
            var local = visita.Creado?.ToLocalTime() ?? DateTime.Now;
            if (local.Date < DateTime.Now.Date.AddDays(-1)) return local.ToString("dd/MM/yyyy, HH:mm", CultureInfo.GetCultureInfo("es-ES"));
            bool hoy = local.Date == DateTime.Now.Date;
            string clave = minuscula ? (hoy ? ClavesTexto.PreguntaHoy : ClavesTexto.PreguntaAyer)
                : (hoy ? ClavesTexto.PreguntasHoy : ClavesTexto.PreguntasAyer);
            return Textos.Formatear(Textos.T(clave), local.ToString("HH:mm"));
        }
    }
}
