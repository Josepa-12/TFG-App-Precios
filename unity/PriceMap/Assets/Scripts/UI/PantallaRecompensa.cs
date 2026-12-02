using System;
using System.Collections.Generic;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Recompensa de una pregunta; no modifica el progreso confirmado de la cuenta.</summary>
    public class PantallaRecompensa : VisualElement
    {
        public const int CierreMs = 5000;
        public ScrollView Contenido { get; }
        public Label Moneda { get; }
        public Label Titulo { get; }
        public Label Primero { get; }
        public Label NivelTexto { get; }
        public Label Xp { get; }
        public VisualElement Barra { get; }
        public Label Subes { get; }
        public Label NotaPendiente { get; }
        /// <summary>Tarjeta «¡Ahora eres Fiable!» y «Tus avisos cuentan ×1,5» (historia 5.4); solo si el aporte sube la reputación.</summary>
        public VisualElement TarjetaReputacion { get; }
        public IconoReputacion IconoReputacion { get; }
        public Label Ahora { get; }
        public Label Avisos { get; }
        /// <summary>La reputación a la que se sube con este aporte; null: no se sube.</summary>
        public Reputacion? Asciende { get; private set; }
        public Button Volver { get; }
        /// <summary>«Ir a la tienda» (historia 5.1, parte 2): secundario, debajo de «Volver al mapa»; null sin tienda.</summary>
        public Button IrATienda { get; }
        public string Anuncio { get; private set; }
        public bool Abierta { get; private set; }
        public event Action Cerrada;
        /// <summary>Se ha pulsado «Ir a la tienda» (quien escucha cierra la recompensa y abre la tienda).</summary>
        public event Action TiendaPulsada;
        IVisualElementScheduledItem cierre, animacion;
        public IEnumerable<Label> Etiquetas
        {
            get
            {
                bool conReputacion = TarjetaReputacion.style.display != DisplayStyle.None;
                foreach (var t in new[] { Titulo, Primero, Moneda, NivelTexto, Xp, Subes, conReputacion ? Ahora : null, conReputacion ? Avisos : null, NotaPendiente })
                    if (t != null && t.style.display != DisplayStyle.None) yield return t;
            }
        }
        /// <param name="conTienda">Con «Ir a la tienda» (un cliente con sesión y progreso).</param>
        public PantallaRecompensa(bool conTienda = false)
        {
            name = "recompensa"; AddToClassList("recompensa");
            Contenido = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden };
            Contenido.AddToClassList("recompensa__contenido"); Add(Contenido);
            // El viewport toma la altura del contenido; la del ScrollView es la que permite centrarlo (maqueta B).
            Contenido.RegisterCallback<GeometryChangedEvent>(ev =>
                Contenido.contentContainer.style.minHeight = ev.newRect.height);
            Label Texto(string nombre, string tipo)
            {
                var t = new Label { name = "recompensa-" + nombre, pickingMode = PickingMode.Ignore };
                t.AddToClassList("recompensa__" + nombre); t.AddToClassList(tipo); Contenido.Add(t); return t;
            }
            Moneda = Texto("moneda", "t-display");
            Titulo = Texto("titulo", "t-display");
            Primero = Texto("primero", "t-body");
            var fila = new VisualElement(); fila.AddToClassList("recompensa__fila");
            NivelTexto = Texto("nivel", "t-label"); Xp = Texto("xp", "t-body");
            fila.Add(NivelTexto); fila.Add(Xp); Contenido.Add(fila);
            var fondo = new VisualElement(); fondo.AddToClassList("recompensa__pista");
            Barra = new VisualElement { name = "recompensa-barra" }; Barra.AddToClassList("recompensa__barra");
            fondo.Add(Barra); Contenido.Add(fondo);
            Subes = Texto("subes", "t-heading");
            TarjetaReputacion = new VisualElement { name = "recompensa-reputacion" };
            TarjetaReputacion.AddToClassList("recompensa__reputacion"); TarjetaReputacion.style.display = DisplayStyle.None;
            IconoReputacion = new IconoReputacion(Reputacion.Fiable); IconoReputacion.AddToClassList("recompensa__reputacion-icono");
            TarjetaReputacion.Add(IconoReputacion);
            var textosReputacion = new VisualElement { pickingMode = PickingMode.Ignore }; textosReputacion.AddToClassList("recompensa__reputacion-textos");
            TarjetaReputacion.Add(textosReputacion);
            Label TextoRep(string nombre, string tipo)
            {
                var t = new Label { name = "recompensa-" + nombre, pickingMode = PickingMode.Ignore };
                t.AddToClassList("recompensa__" + nombre); t.AddToClassList(tipo); textosReputacion.Add(t); return t;
            }
            Ahora = TextoRep("ahora", "t-heading"); Avisos = TextoRep("avisos", "t-body");
            Contenido.Add(TarjetaReputacion);
            NotaPendiente = Texto("pendiente", "t-body");
            Volver = PantallaBienvenida.NuevoBoton("recompensa-volver", Textos.T(ClavesTexto.RecompensaVolver), Cerrar, principal: true);
            HojaCuenta.Boton(Volver); Volver.AddToClassList("recompensa__volver");
            var pie = new VisualElement(); pie.AddToClassList("recompensa__pie"); pie.Add(Volver); Add(pie);
            if (conTienda)
            {
                IrATienda = PantallaBienvenida.NuevoBoton("recompensa-tienda", Textos.T(ClavesTexto.RecompensaTienda), PulsarTienda, principal: false);
                HojaCuenta.Boton(IrATienda); IrATienda.AddToClassList("recompensa__tienda");
                pie.Add(IrATienda);
            }
            RegisterCallback<GeometryChangedEvent>(_ =>
            {
                EscalaFuente.Aplicar(this, EscalaFuente.Sistema);
                if (Screen.width <= 0) return;
                float escala = layout.width / Screen.width;
                var segura = Screen.safeArea;
                style.paddingTop = (Screen.height - segura.yMax) * escala;
                style.paddingBottom = segura.yMin * escala;
                style.paddingLeft = segura.xMin * escala; style.paddingRight = (Screen.width - segura.xMax) * escala;
            });
            // UI Toolkit pausa el planificador mientras el elemento está desconectado. No cancelar aquí:
            // un UIDocument puede desconectar y volver a conectar el mismo árbol al actualizar su panel.
            RegisterCallback<DetachFromPanelEvent>(ev => { if (ev.target == this) EscalaFuente.Olvidar(this); });
        }
        public void Mostrar(Recompensa recompensa, Nivel nivelAntes, Nivel nivelDespues, string lugar,
            bool pendiente, bool sinAnimar, bool cierreSolo, Reputacion? asciende = null)
        {
            Cancelar(); Abierta = true;
            string T(string clave, params object[] args) => Textos.Formatear(Textos.T(clave), args);
            Moneda.text = T(ClavesTexto.RecompensaMonedas, recompensa.Monedas);
            Titulo.text = T(recompensa.Pionero ? ClavesTexto.RecompensaPionero : ClavesTexto.RecompensaGracias);
            Primero.text = T(ClavesTexto.RecompensaPrimero, lugar);
            Primero.style.display = recompensa.Pionero && !string.IsNullOrEmpty(lugar) ? DisplayStyle.Flex : DisplayStyle.None;
            NivelTexto.text = T(ClavesTexto.RecompensaNivel, nivelDespues.Numero);
            Xp.text = T(ClavesTexto.RecompensaXp, recompensa.Xp, nivelDespues.Progreso, nivelDespues.Total);
            bool sube = nivelDespues.Numero > nivelAntes.Numero;
            Subes.text = T(ClavesTexto.RecompensaSubes, nivelDespues.Numero);
            Subes.style.display = sube ? DisplayStyle.Flex : DisplayStyle.None;
            Asciende = asciende;
            TarjetaReputacion.style.display = asciende != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (asciende != null)
            {
                Func<string, string> leer = Textos.T;
                Ahora.text = TextosReputacion.Ahora(leer, asciende.Value); Avisos.text = TextosReputacion.Avisos(leer, asciende.Value);
                IconoReputacion.Poner(asciende.Value);
            }
            NotaPendiente.text = T(ClavesTexto.RecompensaPendiente);
            NotaPendiente.style.display = pendiente ? DisplayStyle.Flex : DisplayStyle.None;
            Anuncio = T(ClavesTexto.RecompensaAnuncio, recompensa.Monedas, recompensa.Xp)
                + (recompensa.Pionero ? ". " + Titulo.text : "") + (sube ? ". " + Subes.text : "")
                + (asciende != null ? ". " + Ahora.text + ". " + Avisos.text : "");
            void Pintar(float t)
            {
                Moneda.style.opacity = t;
                TarjetaReputacion.style.opacity = t; // aparece con la moneda; sin animar, de golpe
                Moneda.style.translate = new Translate(0, 24 * (1 - t));
                // Al subir se termina el nivel anterior y se empieza el nuevo, sin hacer retroceder la barra.
                float progreso = Mathf.Lerp(nivelAntes.Progreso, nivelAntes.Progreso + recompensa.Xp, t);
                Barra.style.width = Length.Percent((t >= 1 ? nivelDespues.Progreso : progreso % nivelDespues.Total) * 100f / nivelDespues.Total);
            }
            Pintar(sinAnimar ? 1 : 0);
            if (!sinAnimar)
            {
                double inicio = Time.realtimeSinceStartupAsDouble;
                animacion = schedule.Execute(() =>
                {
                    float t = Mathf.Clamp01((float)(Time.realtimeSinceStartupAsDouble - inicio) / .65f);
                    Pintar(t); if (t >= 1) animacion?.Pause();
                }).Every(16);
            }
            if (cierreSolo) cierre = schedule.Execute(() => { if (!AccesibilidadPantalla.LectorActivo) Cerrar(); }).StartingIn(CierreMs);
        }
        /// <summary>«Ir a la tienda»: solo con la recompensa abierta.</summary>
        public void PulsarTienda()
        {
            if (!Abierta || IrATienda == null) return;
            TiendaPulsada?.Invoke();
        }
        public void Cancelar() { cierre?.Pause(); animacion?.Pause(); cierre = animacion = null; }
        public void Cerrar()
        {
            if (!Abierta) return;
            Abierta = false; Cancelar(); Cerrada?.Invoke();
        }
    }
}
