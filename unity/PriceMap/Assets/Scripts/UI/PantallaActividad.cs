using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Las tres pestañas de «Tu actividad».</summary>
    public enum PestanaActividad { Pendientes, Aportes, Favoritos }

    /// <summary>
    /// «Tu actividad» (historia 6.1, FR57; maqueta B del 02/12/2026), encima del perfil: barra con «‹» y el título, tres
    /// pestañas («Pendientes» con su contador, «Aportes» y «Favoritos»; se abre en «Aportes») y debajo la lista de la elegida.
    /// Pendientes: lugar, cuándo y «Responder». Aportes: concepto con su tipo, lugar y fecha, y el valor (más recientes primero,
    /// de 20 en 20 con «Ver más»). Favoritos: los de la 3.6; tocar uno abre su ficha. Cada pestaña vacía dice su texto corto.
    /// Solo lee de ServicioActividad; la pone, la sigue y la quita PantallaMapa. Nada se anima.
    /// </summary>
    public class PantallaActividad : VisualElement
    {
        public const string ClaseSeleccionada = "actividad__pestana--elegida";
        public const string ClaseGrande = "actividad--grande";

        readonly ServicioActividad servicio;
        readonly Func<IReadOnlyList<ElementoFavorito>> favoritos;
        readonly Func<Coordenada?> origen;
        readonly Func<string, Lugar> buscar;
        readonly Func<DateTime> ahora;
        readonly Func<string, string> textos;
        readonly Dictionary<PestanaActividad, (VisualElement caja, Label texto, Label contador)> pestanas =
            new Dictionary<PestanaActividad, (VisualElement, Label, Label)>();

        public PestanaActividad Pestana { get; private set; } = PestanaActividad.Aportes;

        public VisualElement PaginaActividad { get; }
        public VisualElement BotonAtras { get; }
        public Label Titulo { get; }
        public VisualElement Pestanas { get; }
        public ScrollView Contenido { get; }
        /// <summary>El texto del vacío de la pestaña, si está vacía; null si no.</summary>
        public Label Vacio { get; private set; }
        /// <summary>«Ver más» de los aportes; null si no hay más.</summary>
        public Button VerMas { get; private set; }

        public readonly List<(Button boton, string visitaId, string anuncio)> FilasPendientes = new List<(Button, string, string)>();
        public readonly List<(VisualElement fila, string anuncio)> FilasAportes = new List<(VisualElement, string)>();
        public readonly List<(Button boton, ElementoFavorito favorito, string anuncio)> FilasFavoritos = new List<(Button, ElementoFavorito, string)>();

        /// <summary>Avisos activos de «Avísame si cambia» (historia 7.3), en la pestaña Favoritos: título del bloque (null si no hay ninguno).</summary>
        public Label TituloAvisos { get; private set; }
        /// <summary>Un aviso activo: su tarjeta (nombre y «Si cambia el precio»), su botón «Desactivar» y lo que lee TalkBack.</summary>
        public readonly List<(VisualElement tarjeta, string texto, Button boton, string lugarId, string anuncio)> FilasAvisos =
            new List<(VisualElement, string, Button, string, string)>();

        /// <summary>Atrás (o «‹»): se vuelve al perfil.</summary>
        public event Action Volver;
        /// <summary>«Desactivar» de un aviso activo (historia 7.3): el id de su lugar.</summary>
        public event Action<string> DesactivarAviso;
        /// <summary>«Responder» de un pendiente: el id de su visita.</summary>
        public event Action<string> Responder;
        /// <summary>Se toca un favorito.</summary>
        public event Action<ElementoFavorito> FavoritoElegido;
        /// <summary>Se ha vuelto a dibujar la lista (otra pestaña, datos nuevos): TalkBack redeclara las filas.</summary>
        public event Action Repintada;
        /// <summary>Ha cambiado lo que TalkBack dice de ese elemento (una pestaña con su contador).</summary>
        public event Action<VisualElement> EtiquetaCambiada;

        /// <param name="favoritos">Los favoritos ya ordenados (los de la 3.6); la pantalla no sabe de lugares ni de posición.</param>
        /// <param name="origen">Posición del usuario para la distancia; null sin ella.</param>
        /// <param name="buscar">Lugar por id (nombre de los pendientes).</param>
        /// <param name="ahora">Hora local de ahora (hoy/ayer); por defecto DateTime.Now.</param>
        /// <param name="textos">Textos de la UI (por defecto Localization); las pruebas pasan los de es-ES.</param>
        public PantallaActividad(ServicioActividad servicio, Func<IReadOnlyList<ElementoFavorito>> favoritos, Func<Coordenada?> origen,
            Func<string, Lugar> buscar, Func<DateTime> ahora = null, Func<string, string> textos = null)
        {
            this.servicio = servicio ?? throw new ArgumentNullException(nameof(servicio));
            this.favoritos = favoritos ?? (() => Array.Empty<ElementoFavorito>());
            this.origen = origen ?? (() => null);
            this.buscar = buscar ?? (_ => null);
            this.ahora = ahora ?? (() => DateTime.Now);
            this.textos = textos ?? (c => Textos.T(c));
            name = "actividad";
            AddToClassList("perfil"); // opaca y a pantalla completa, como el perfil y la tienda
            AddToClassList("actividad");
            pickingMode = PickingMode.Position;
            RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema));

            PaginaActividad = Nuevo(this, "actividad-pagina", "perfil__pagina");
            var barra = Nuevo(PaginaActividad, "actividad-cabecera", "perfil__barra");
            BotonAtras = new VisualElement { name = "actividad-atras", focusable = true, pickingMode = PickingMode.Position };
            BotonAtras.AddToClassList("bienvenida__atras");
            BotonAtras.AddToClassList("perfil__atras");
            BotonAtras.Add(new IconoBienvenida(GlifoBienvenida.Atras));
            BotonAtras.AddManipulator(new Clickable(() => Atras()));
            BotonAtras.RegisterCallback<NavigationSubmitEvent>(_ => Atras());
            barra.Add(BotonAtras);
            Titulo = Etiqueta(barra, "actividad-titulo", "perfil__titulo", "t-title", this.textos(ClavesTexto.ActividadTitulo));

            Pestanas = Nuevo(PaginaActividad, "actividad-pestanas", "actividad__pestanas");
            Pestanas.pickingMode = PickingMode.Position;
            foreach (var p in new[] { PestanaActividad.Pendientes, PestanaActividad.Aportes, PestanaActividad.Favoritos })
            {
                var pestana = p;
                var caja = new VisualElement { name = "actividad-pestana-" + p.ToString().ToLowerInvariant(), focusable = true, pickingMode = PickingMode.Position };
                caja.AddToClassList("actividad__pestana");
                var texto = Etiqueta(caja, caja.name + "-texto", "actividad__pestana-texto", "t-label", this.textos(ClaveDe(p)));
                Label contador = null;
                if (p == PestanaActividad.Pendientes)
                {
                    contador = Etiqueta(caja, caja.name + "-contador", "actividad__contador", "t-caption", "");
                    contador.style.display = DisplayStyle.None;
                }
                caja.AddManipulator(new Clickable(() => Elegir(pestana)));
                caja.RegisterCallback<NavigationSubmitEvent>(_ => Elegir(pestana));
                Pestanas.Add(caja);
                pestanas[p] = (caja, texto, contador);
            }

            Contenido = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "actividad-contenido",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            Contenido.AddToClassList("perfil__contenido");
            PaginaActividad.Add(Contenido);

            this.servicio.Cambiado += Actualizar;
            Actualizar();
        }

        /// <summary>Deja de escuchar al servicio (al quitarla).</summary>
        public void Olvidar() => servicio.Cambiado -= Actualizar;

        static string ClaveDe(PestanaActividad p) => p == PestanaActividad.Pendientes ? ClavesTexto.ActividadPendientes
            : p == PestanaActividad.Aportes ? ClavesTexto.ActividadAportes : ClavesTexto.ActividadFavoritos;

        static VisualElement Nuevo(VisualElement padre, string nombre, params string[] clases)
        {
            var e = new VisualElement { name = nombre, pickingMode = PickingMode.Ignore };
            foreach (var c in clases) e.AddToClassList(c);
            padre.Add(e);
            return e;
        }

        static Label Etiqueta(VisualElement padre, string nombre, string clase, string tipografia, string texto)
        {
            var l = new Label(texto) { name = nombre, pickingMode = PickingMode.Ignore };
            l.AddToClassList(clase);
            l.AddToClassList(tipografia);
            padre.Add(l);
            return l;
        }

        string F(string clave, params object[] args) => Textos.Formatear(textos(clave), args);

        // ───────────────────────── Textos ─────────────────────────

        /// <summary>«Hoy, 17:30», «Ayer, 17:30» o «28/11/2026, 17:30»; vacío si no se sabe (UTC → hora local).</summary>
        public string Cuando(DateTime? creadoUtc)
        {
            if (creadoUtc == null) return "";
            var local = creadoUtc.Value.Kind == DateTimeKind.Local ? creadoUtc.Value : creadoUtc.Value.ToLocalTime();
            var hoy = ahora().Date;
            string hora = local.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (local.Date == hoy) return F(ClavesTexto.PreguntasHoy, hora);
            if (local.Date == hoy.AddDays(-1)) return F(ClavesTexto.PreguntasAyer, hora);
            return local.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + ", " + hora;
        }

        /// <summary>El tipo del aporte («Confirmación», «Otro precio», «Pionero»); vacío en los antiguos y en un tramo.</summary>
        public string TipoDe(Aporte aporte) => aporte.Tipo == "confirmacion" ? textos(ClavesTexto.ActividadTipoConfirmacion)
            : aporte.Tipo == "distinto" ? textos(ClavesTexto.ActividadTipoDistinto)
            : aporte.Tipo == "pionero" ? textos(ClavesTexto.ActividadTipoPionero) : "";

        /// <summary>El concepto: su nombre, «Gasto por persona» en un tramo o, si no se conoce, su id.</summary>
        public string Concepto(ActividadAporte a) => a.Aporte.EsTramo ? textos(ClavesTexto.FichaGastoPersona)
            : !string.IsNullOrWhiteSpace(a.NombreConcepto) ? a.NombreConcepto : a.Aporte.ConceptoId;

        /// <summary>El valor: «40 €» y, en un tramo, «10–20 € por persona» (el último, «más de 50 € por persona»).</summary>
        public string Valor(ActividadAporte a)
        {
            var aporte = a.Aporte;
            if (!aporte.EsTramo) return FormatoPrecio.Euros(aporte.ImporteCent);
            return F(ClavesTexto.ActividadValorPorUnidad, TramoTexto(aporte), textos(ClavesTexto.FichaGastoUnidad));
        }

        string TramoTexto(Aporte aporte) => aporte.MaxCent == null
            ? F(ClavesTexto.FichaPrecioRangoAbierto, FormatoPrecio.Euros(aporte.MinCent.Value))
            : F(ClavesTexto.FichaPrecioRango, FormatoPrecio.Numero(aporte.MinCent.Value), FormatoPrecio.Euros(aporte.MaxCent.Value));

        /// <summary>El valor para TalkBack («2 euros con 50 céntimos», «de 10 a 20 euros por persona»).</summary>
        public string ValorHablado(ActividadAporte a)
        {
            var aporte = a.Aporte;
            if (!aporte.EsTramo) return FormatoPrecio.Hablado(aporte.ImporteCent);
            string unidad = textos(ClavesTexto.FichaGastoUnidad);
            return aporte.MaxCent == null
                ? F(ClavesTexto.ActividadTramoAbiertoHablado, FormatoPrecio.Hablado(aporte.MinCent.Value), unidad)
                : F(ClavesTexto.ActividadTramoHablado, FormatoPrecio.Hablado(aporte.MinCent.Value), FormatoPrecio.Hablado(aporte.MaxCent.Value), unidad);
        }

        /// <summary>Lo que dice TalkBack de un aporte, entero: concepto, tipo, lugar, cuándo y valor.</summary>
        public string AnuncioAporte(ActividadAporte a)
        {
            var partes = new List<string> { Concepto(a) };
            string tipo = TipoDe(a.Aporte);
            if (tipo.Length > 0) partes.Add(tipo);
            partes.Add(a.NombreLugar);
            string cuando = a.PorEnviar ? textos(ClavesTexto.ActividadPorEnviar) : Cuando(a.Creado);
            if (cuando.Length > 0) partes.Add(cuando);
            partes.Add(ValorHablado(a));
            return string.Join(", ", partes);
        }

        /// <summary>Lo que dice TalkBack de una pestaña («Pendientes, 2», «Aportes, seleccionado» lo pone el estado).</summary>
        public string EtiquetaPestana(PestanaActividad p)
        {
            int n = servicio.Pendientes.Count;
            return p == PestanaActividad.Pendientes && n > 0 ? F(ClavesTexto.ActividadPendientesN, n) : textos(ClaveDe(p));
        }

        // ───────────────────────── Uso ─────────────────────────

        /// <summary>Elige otra pestaña (toque, «Intro» o doble toque de TalkBack).</summary>
        public void Elegir(PestanaActividad pestana)
        {
            if (Pestana == pestana) return;
            Pestana = pestana;
            Contenido.scrollOffset = Vector2.zero;
            Pintar();
        }

        /// <summary>«Responder» de un pendiente (o su doble toque en TalkBack): pide abrir su pregunta.</summary>
        public void PulsarResponder(string visitaId) => Responder?.Invoke(visitaId);

        /// <summary>Un favorito (o su doble toque en TalkBack): pide abrir su ficha.</summary>
        public void PulsarFavorito(ElementoFavorito favorito) => FavoritoElegido?.Invoke(favorito);

        /// <summary>Atrás de Android o «‹»: se vuelve al perfil. Devuelve true (siempre lo gestiona).</summary>
        public bool Atras()
        {
            Volver?.Invoke();
            return true;
        }

        /// <summary>Vuelve a dibujar con lo que hay ahora (el contador y la lista de la pestaña).</summary>
        public void Actualizar()
        {
            int n = servicio.Pendientes.Count;
            var (_, _, contador) = pestanas[PestanaActividad.Pendientes];
            string antes = contador.text;
            contador.text = n.ToString(CultureInfo.InvariantCulture);
            contador.style.display = PantallaBienvenida.Ver(n > 0);
            if (antes != contador.text) EtiquetaCambiada?.Invoke(pestanas[PestanaActividad.Pendientes].caja);
            Pintar();
        }

        void Pintar()
        {
            foreach (var par in pestanas) par.Value.caja.EnableInClassList(ClaseSeleccionada, par.Key == Pestana);
            EscalaFuente.Olvidar(Contenido);
            Contenido.Clear();
            FilasPendientes.Clear(); FilasAportes.Clear(); FilasFavoritos.Clear(); FilasAvisos.Clear();
            Vacio = null; VerMas = null; TituloAvisos = null;
            switch (Pestana)
            {
                case PestanaActividad.Pendientes: PintarPendientes(); break;
                case PestanaActividad.Aportes: PintarAportes(); break;
                default: PintarFavoritos(); break;
            }
            // Con la fuente grande lo que sale después se dispone entonces
            Contenido.Query<TextElement>().ForEach(t => t.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(this, EscalaFuente.Sistema)));
            Repintada?.Invoke();
        }

        void PonerVacio(string clave)
        {
            Vacio = Etiqueta(Contenido, "actividad-vacio", "actividad__vacio", "t-body", textos(clave));
        }

        void PintarPendientes()
        {
            var visitas = servicio.Pendientes;
            if (visitas.Count == 0) { PonerVacio(ClavesTexto.ActividadVacioPendientes); return; }
            foreach (var visita in visitas)
            {
                var v = visita;
                var lugar = buscar(v.LugarId);
                string nombre = lugar?.Nombre ?? v.LugarId;
                string cuando = Cuando(v.Creado);
                var tarjeta = Nuevo(Contenido, "actividad-pendiente-" + v.Id, "actividad__tarjeta");
                var texto = Nuevo(tarjeta, null, "actividad__texto");
                Etiqueta(texto, null, "actividad__titulo", "t-label", nombre);
                Etiqueta(texto, null, "actividad__detalle", "t-meta", cuando);
                var responder = new Button(() => PulsarResponder(v.Id)) { name = "actividad-responder-" + v.Id, text = textos(ClavesTexto.ActividadResponder), focusable = true };
                responder.AddToClassList("actividad__responder");
                responder.AddToClassList("t-label");
                tarjeta.Add(responder);
                FilasPendientes.Add((responder, v.Id, F(ClavesTexto.ActividadAnuncioPendiente, nombre, cuando)));
            }
        }

        void PintarAportes()
        {
            var lista = servicio.Aportes;
            if (lista.Count == 0) { PonerVacio(ClavesTexto.ActividadVacioAportes); return; }
            foreach (var a in lista)
            {
                var tarjeta = Nuevo(Contenido, "actividad-aporte-" + a.Id, "actividad__tarjeta");
                tarjeta.focusable = true;
                var texto = Nuevo(tarjeta, null, "actividad__texto");
                var cabecera = Nuevo(texto, null, "actividad__concepto");
                Etiqueta(cabecera, null, "actividad__titulo", "t-label", Concepto(a));
                string tipo = TipoDe(a.Aporte);
                if (tipo.Length > 0) Etiqueta(cabecera, null, "actividad__tipo", "t-caption", tipo);
                string cuando = a.PorEnviar ? textos(ClavesTexto.ActividadPorEnviar) : Cuando(a.Creado);
                Etiqueta(texto, null, "actividad__detalle", "t-meta", cuando.Length == 0 ? a.NombreLugar : a.NombreLugar + " · " + cuando);
                Etiqueta(tarjeta, null, "actividad__valor", "t-label", Valor(a));
                FilasAportes.Add((tarjeta, AnuncioAporte(a)));
            }
            if (servicio.HayMas)
            {
                VerMas = new Button(servicio.VerMas) { name = "actividad-ver-mas", text = textos(ClavesTexto.ActividadVerMas), focusable = true };
                VerMas.AddToClassList("actividad__mas");
                VerMas.AddToClassList("t-label");
                Contenido.Add(VerMas);
            }
        }

        void PintarFavoritos()
        {
            var lista = favoritos();
            var avisos = servicio.Vigilados;
            // «Avisos activos» (historia 7.3, maqueta B): solo si hay alguno, sobre la lista de favoritos
            if (avisos.Count > 0)
            {
                TituloAvisos = Etiqueta(Contenido, "actividad-avisos-titulo", "actividad__subtitulo", "t-meta-fuerte", textos(ClavesTexto.VigilanciaTitulo));
                foreach (var aviso in avisos)
                {
                    var v = aviso;
                    string nombre = buscar(v.LugarId)?.Nombre ?? v.Nombre;
                    string detalle = textos(v.Huella.Length == 0 ? ClavesTexto.VigilanciaCuandoTenga : ClavesTexto.VigilanciaSiCambia);
                    var tarjeta = Nuevo(Contenido, "actividad-aviso-" + v.LugarId, "actividad__tarjeta");
                    var texto = Nuevo(tarjeta, null, "actividad__texto");
                    Etiqueta(texto, null, "actividad__titulo", "t-label", nombre);
                    Etiqueta(texto, null, "actividad__detalle", "t-meta", detalle);
                    var boton = new Button(() => DesactivarAviso?.Invoke(v.LugarId)) { name = "actividad-desactivar-" + v.LugarId, text = textos(ClavesTexto.VigilanciaDesactivar), focusable = true };
                    boton.AddToClassList("actividad__desactivar");
                    boton.AddToClassList("t-label");
                    tarjeta.Add(boton);
                    FilasAvisos.Add((tarjeta, nombre + ", " + detalle, boton, v.LugarId, F(ClavesTexto.VigilanciaAnuncioDesactivar, nombre)));
                }
                if (lista.Count > 0) Etiqueta(Contenido, "actividad-favoritos-titulo", "actividad__subtitulo", "t-meta-fuerte", textos(ClavesTexto.ActividadFavoritos));
            }
            if (lista.Count == 0) { PonerVacio(ClavesTexto.ActividadVacioFavoritos); return; }
            var posicion = origen();
            foreach (var f in lista)
            {
                var elemento = f;
                string distancia = posicion.HasValue ? FormatoDistancia.Texto(posicion.Value.DistanciaMetros(elemento.Posicion)) : null;
                var fila = new Button(() => PulsarFavorito(elemento)) { name = "actividad-favorito-" + elemento.Id, focusable = true };
                fila.AddToClassList("actividad__tarjeta");
                fila.AddToClassList("actividad__favorito");
                var texto = Nuevo(fila, null, "actividad__texto");
                Etiqueta(texto, null, "actividad__titulo", "t-label", elemento.Nombre);
                if (distancia != null) Etiqueta(texto, null, "actividad__detalle", "t-meta", distancia);
                FilasFavoritos.Add((fila, elemento, elemento.Nombre + (distancia == null ? "" : ", " + distancia)));
                Contenido.Add(fila);
            }
        }

        /// <summary>Lo que recorre TalkBack, en orden: título, pestañas y las filas de la pestaña elegida (con «Ver más»), y «‹».</summary>
        public IEnumerable<PantallaBienvenida.ControlLector> Controles()
        {
            yield return Control(Titulo, () => Titulo.text, null, rol: AccessibilityRole.Header);
            foreach (var par in pestanas)
            {
                var p = par.Key;
                yield return Control(par.Value.caja, () => EtiquetaPestana(p), () => Elegir(p), seleccionado: () => Pestana == p,
                    rol: AccessibilityRole.TabButton);
            }
            if (TituloAvisos != null) { var titulo = TituloAvisos; yield return Control(titulo, () => titulo.text, null, rol: AccessibilityRole.Header); }
            foreach (var f in FilasAvisos)
            {
                var fila = f;
                yield return Control(fila.tarjeta, () => fila.texto, null);
                yield return Control(fila.boton, () => fila.anuncio, () => DesactivarAviso?.Invoke(fila.lugarId));
            }
            if (Vacio != null) { var vacio = Vacio; yield return Control(vacio, () => vacio.text, null); }
            foreach (var f in FilasPendientes) { var fila = f; yield return Control(fila.boton, () => fila.anuncio, () => PulsarResponder(fila.visitaId)); }
            foreach (var f in FilasAportes) { var fila = f; yield return Control(fila.fila, () => fila.anuncio, null); }
            foreach (var f in FilasFavoritos) { var fila = f; yield return Control(fila.boton, () => fila.anuncio, () => PulsarFavorito(fila.favorito)); }
            if (VerMas != null) { var mas = VerMas; yield return Control(mas, () => mas.text, servicio.VerMas); }
            yield return Control(BotonAtras, () => textos(ClavesTexto.BienvenidaAtras), () => Atras());
        }

        static PantallaBienvenida.ControlLector Control(VisualElement e, Func<string> etiqueta, Action accion, Func<bool> seleccionado = null,
            AccessibilityRole? rol = null) =>
            new PantallaBienvenida.ControlLector { Elemento = e, Etiqueta = etiqueta, Accion = accion, Visible = () => true, Seleccionado = seleccionado, Rol = rol };

        /// <summary>Deja a la vista ese elemento de la página (foco de TalkBack).</summary>
        public void DesplazarHasta(VisualElement elemento)
        {
            if (elemento != null && Contenido.panel != null && Contenido.contentContainer.Contains(elemento)) Contenido.ScrollTo(elemento);
        }

        /// <summary>Con el texto del sistema grande (≥ 140 %), las pestañas una debajo de otra: ninguna palabra se parte.</summary>
        public void PonerEscala(float escala) => EnableInClassList(ClaseGrande, escala >= PantallaBienvenida.EscalaGrande);

        /// <summary>Vuelve a dibujar los iconos (su color llega con el estilo del tema).</summary>
        public void Repintar() => this.Query<IconoBienvenida>().ForEach(i => i.MarkDirtyRepaint());

        /// <summary>Barra de estado, barra de gestos y bordes (dp), con Screen.safeArea (PantallaMapa).</summary>
        public void PonerZonaSegura(float izquierda, float arriba, float derecha, float abajo)
        {
            PaginaActividad.style.paddingTop = Mathf.Max(0f, arriba);
            PaginaActividad.style.paddingLeft = Mathf.Max(0f, izquierda);
            PaginaActividad.style.paddingRight = Mathf.Max(0f, derecha);
            PaginaActividad.style.paddingBottom = Mathf.Max(0f, abajo);
        }
    }
}
