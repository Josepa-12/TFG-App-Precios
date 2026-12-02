using System;
using System.Collections.Generic;
using System.Globalization;
using PriceMap.Dominio;
using PriceMap.Aplicacion;
using UnityEngine.UIElements;
using UnityEngine;

namespace PriceMap.UI
{
    public class HojaPregunta : VisualElement
    {
        public ScrollView Contenido { get; }
        public string VisitaId => visita.Id;
        public Lugar Lugar => lugar;
        public Label ErrorEnvio { get; private set; }
        public Label Fecha { get; private set; }
        public Label Titulo { get; private set; }
        public Label Explicacion { get; private set; }
        public Label Cabecera { get; private set; }
        public Button MasTarde { get; private set; }
        public readonly List<Label> TextosPaso = new List<Label>();
        public readonly List<(Button boton, string anuncio, Action accion)> Botones = new List<(Button, string, Action)>();
        public Button Numero { get; private set; }
        /// <summary>Paso Tramo (hostelería): los cinco botones, en el orden de <see cref="TramoGasto.Todos"/>.</summary>
        public readonly List<Button> Tramos = new List<Button>();
        public readonly List<Button> Sugeridos = new List<Button>();
        public readonly List<(string id, VisualElement fila)> Criterios = new List<(string, VisualElement)>();
        public readonly List<EstrellaValoracion> Estrellas = new List<EstrellaValoracion>();
        readonly Dictionary<string, int> puntuaciones = new Dictionary<string, int>();
        internal event Action<VisualElement> ValoracionCambiada;
        public int Puntuacion(string id) => puntuaciones.TryGetValue(id, out var valor) ? valor : 0;
        public static string NombreCriterio(string id) => T("pregunta.Criterio." + id);
        public string ValorCriterio(string id) => Puntuacion(id) == 0 ? T(ClavesTexto.ValoracionSinPuntuar)
            : Textos.Formatear(T(ClavesTexto.ValoracionEstrellas), Puntuacion(id).ToString());
        public void Puntuar(string id, int valor)
        {
            if (bloqueada || !Criterios.Exists(c => c.id == id)) return;
            valor = Mathf.Clamp(valor, 0, 5);
            if (valor == 0) puntuaciones.Remove(id); else puntuaciones[id] = valor;
            ActualizarValoracion();
            ValoracionCambiada?.Invoke(Criterios.Find(c => c.id == id).fila);
        }
        void ActualizarValoracion()
        {
            for (int i = 0; i < Criterios.Count; i++)
                for (int k = 0; k < 5; k++) Estrellas[i * 5 + k].Llena = k < Puntuacion(Criterios[i].id);
            Enviar.SetEnabled(!bloqueada && puntuaciones.Count > 0);
        }
        public Label TextoEnviando { get; private set; }
        static readonly string[] ClavesTramo = { ClavesTexto.PreguntaTramo1, ClavesTexto.PreguntaTramo2,
            ClavesTexto.PreguntaTramo3, ClavesTexto.PreguntaTramo4, ClavesTexto.PreguntaTramo5 };
        public static string TextoTramo(int indice) => Textos.T(ClavesTramo[indice]);
        public TextField Campo { get; private set; }
        public Label Aviso { get; private set; }
        public ReglaPrecio Regla { get; private set; }
        // Historia 4.10, parte 3: precios que ya aportaron otros clientes, entre el texto de ayuda y la regla
        /// <summary>Rótulo «Lo que pagaron otros clientes» (oculto sin pastillas; null fuera de «otro precio»).</summary>
        public Label RotuloPastillas { get; private set; }
        /// <summary>Fila que salta de línea con las pastillas (oculta sin ellas).</summary>
        public VisualElement FilaPastillas { get; private set; }
        /// <summary>Una pastilla por importe, en el orden de <see cref="Aportados"/>.</summary>
        public readonly List<Button> Pastillas = new List<Button>();
        /// <summary>Importes de las pastillas (de <see cref="ReglaPreciosAportados.MasRepetidos"/>).</summary>
        public IReadOnlyList<PrecioAportado> Aportados => aportados;
        readonly List<PrecioAportado> aportados = new List<PrecioAportado>();
        Func<IReadOnlyList<AportePrecio>> aportesLugar;
        Func<DateTime> relojPastillas;
        /// <summary>De dónde salen los aportes públicos del lugar y el «ahora» (UTC) de la ventana; sin ellos, no hay pastillas.</summary>
        internal void ConAportes(Func<IReadOnlyList<AportePrecio>> aportes, Func<DateTime> ahora)
        { aportesLugar = aportes; relojPastillas = ahora; }
        public string LugarId => visita.LugarId;
        /// <summary>Si la pastilla de ese índice es la elegida (su importe es el valor actual).</summary>
        public bool PastillaElegida(int indice) => indice >= 0 && indice < aportados.Count && aportados[indice].ImporteCent == Valor
            && !aviso.HasValue && !(editando && string.IsNullOrEmpty(Campo?.value));
        public Button Enviar { get; private set; }
        public int Valor { get; private set; }
        public string AnuncioNumero => Textos.Formatear(T(ClavesTexto.PreguntaEscribir), FormatoPrecio.Hablado(Valor));
        internal event Action PrecioCambiado;
        internal event Action EdicionCambiada;
        public bool Editando => editando;
        string ultimoAviso;
        /// <summary>Opción (o sugerido de pionero) con la que se puso el valor inicial de la regla.</summary>
        object opcionPrecio;
        bool editando, bloqueada;
        MotivoImporte? aviso;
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
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (editando && e.target is VisualElement objetivo && objetivo != Campo && !Campo.Contains(objetivo)) TerminarEdicion();
            }, TrickleDown.TrickleDown);
            RegisterCallback<DetachFromPanelEvent>(_ => CerrarTeclado());
            schedule.Execute(() =>
            {
                if (editando && Campo?.touchScreenKeyboard != null &&
                    (Campo.touchScreenKeyboard.status == TouchScreenKeyboard.Status.Done || Campo.touchScreenKeyboard.status == TouchScreenKeyboard.Status.Canceled ||
                     Campo.touchScreenKeyboard.status == TouchScreenKeyboard.Status.LostFocus)) TerminarEdicion();
                float escala = panel == null || Screen.height == 0 ? 1f : panel.visualTree.worldBound.height / Screen.height;
                style.paddingBottom = editando ? TecladoAndroid.Alto * escala : 0;
            }).Every(200);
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
            CerrarTeclado(); editando = false; bloqueada = enviando;
            if (flujo?.Paso != PasoPregunta.OtroPrecio) opcionPrecio = null;
            Numero = Enviar = null; Campo = null; Aviso = null; Regla = null;
            RotuloPastillas = null; FilaPastillas = null; Pastillas.Clear(); aportados.Clear();
            Contenido.Clear(); Contenido.scrollOffset = UnityEngine.Vector2.zero;
            TextosPaso.Clear(); Botones.Clear(); Tramos.Clear(); Sugeridos.Clear(); Criterios.Clear(); Estrellas.Clear();
            if (flujo?.Paso != PasoPregunta.Valorar) puntuaciones.Clear();
            Fecha = Cabecera = Explicacion = ErrorEnvio = TextoEnviando = null; MasTarde = null;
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
            if (paso != PasoPregunta.HasIdo && paso != PasoPregunta.Valorar)
            {
                var fila = new VisualElement(); fila.AddToClassList("pregunta-navegacion"); Contenido.Add(fila);
                Boton(T(ClavesTexto.PreguntaAtras), () => servicio?.Atras(), "pregunta-textual", fila);
                MasTarde = Boton(T(ClavesTexto.PreguntaMasTarde), cerrar, "pregunta-textual", fila);
            }
            int m = flujo?.EsHosteleria == true ? 2 : flujo?.EsPionero == true ? 3
                : 1 + (flujo?.Opciones.Count > 1 ? 1 : 0) + (flujo?.Opciones.Count > 0 ? 1 : 0);
            int pasosPrecio = m;
            bool hayPrecio = flujo != null && (flujo.EsHosteleria || flujo.EsPionero || flujo.Opciones.Count > 0);
            if (hayPrecio && flujo.Criterios.Count > 0) m++;
            int n = paso == PasoPregunta.HasIdo ? 1 : paso == PasoPregunta.QueUsaste || paso == PasoPregunta.Pionero ? 2 : paso == PasoPregunta.Valorar ? m : pasosPrecio;
            if (m > 1) Cabecera = Linea(Textos.Formatear(T(ClavesTexto.PreguntaPaso), n.ToString(), m.ToString()), "t-meta");
            string nombre = lugar?.Nombre ?? visita.LugarId;
            if (paso == PasoPregunta.Valorar)
            {
                Titulo = Linea(Textos.Formatear(T(ClavesTexto.ValoracionTitulo), nombre), "t-title");
                Explicacion = Linea(T(ClavesTexto.ValoracionTexto));
                if (!string.IsNullOrEmpty(error)) ErrorEnvio = Linea(T(ClavesTexto.PreguntaError), "pregunta-error");
                foreach (string id in flujo.Criterios)
                {
                    var fila = new VisualElement(); fila.AddToClassList("pregunta-criterio"); Contenido.Add(fila);
                    fila.Add(Texto(NombreCriterio(id), "t-label")); Criterios.Add((id, fila));
                    var estrellas = new VisualElement(); estrellas.AddToClassList("pregunta-estrellas"); fila.Add(estrellas);
                    for (int k = 1; k <= 5; k++)
                    {
                        int valor = k;
                        var estrella = new EstrellaValoracion(() => Puntuar(id, Puntuacion(id) == valor ? 0 : valor));
                        estrella.SetEnabled(!enviando); estrellas.Add(estrella); Estrellas.Add(estrella);
                    }
                }
                Enviar = Boton(T(enviando ? ClavesTexto.PreguntaEnviando : ClavesTexto.ValoracionEnviar), () =>
                { if (Enviar.enabledInHierarchy && servicio != null) _ = servicio.Valorar(new Dictionary<string, int>(puntuaciones)); }, "pregunta-principal");
                MasTarde = Boton(T(ClavesTexto.ValoracionSaltar), () => { if (!bloqueada) servicio?.Saltar(); }, "pregunta-textual");
            }
            else if (paso == PasoPregunta.HasIdo)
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
                    // Historia 7.2: el concepto en revisión (el primero) lleva la etiqueta bajo el nombre
                    string anuncio = Nombre(o) + ", " + precio + (o.EnRevision ? ", " + T(ClavesTexto.RevisionEtiqueta) : "");
                    var b = Boton(anuncio, () => servicio?.Elegir(o.ConceptoId), "pregunta-opcion");
                    b.text = "";
                    var etiqueta = Texto(Nombre(o), "t-label"); etiqueta.AddToClassList("pregunta-opcion-nombre");
                    if (o.EnRevision)
                    {
                        b.AddToClassList("pregunta-opcion--revision");
                        var izquierda = new VisualElement { name = "pregunta-opcion-izquierda", pickingMode = PickingMode.Ignore };
                        izquierda.AddToClassList("pregunta-opcion-izquierda");
                        etiqueta.style.marginRight = 0; etiqueta.style.flexGrow = 0;
                        izquierda.Add(etiqueta);
                        izquierda.Add(new EtiquetaRevision(T(ClavesTexto.RevisionEtiqueta)) { name = "pregunta-revision-" + o.ConceptoId });
                        b.Add(izquierda);
                    }
                    else b.Add(etiqueta);
                    var importe = Texto(precio, "t-meta"); importe.AddToClassList("pregunta-opcion-precio");
                    if (o.Precio.TienePrecio) importe.AddToClassList("pregunta-opcion-importe");
                    b.Add(importe);
                }
            }
            else if (paso == PasoPregunta.Tramo)
            {
                Titulo = Linea(Textos.Formatear(T(ClavesTexto.PreguntaTramoTitulo), nombre), "t-title");
                Explicacion = Linea(T(ClavesTexto.PreguntaTramoTexto));
                if (!string.IsNullOrEmpty(error))
                {
                    ErrorEnvio = Linea(T(ClavesTexto.PreguntaError));
                    ErrorEnvio.AddToClassList("pregunta-error");
                }
                for (int i = 0; i < TramoGasto.Todos.Count; i++)
                {
                    int indice = i;
                    var b = Boton(TextoTramo(i), () => { if (servicio != null) _ = servicio.ElegirTramo(indice); }, "pregunta-opcion");
                    b.AddToClassList("pregunta-tramo");
                    b.EnableInClassList("pregunta-tramo-marcado", enviando && flujo.TramoElegido == TramoGasto.Todos[i]);
                    Tramos.Add(b);
                }
                if (enviando) TextoEnviando = Linea(T(ClavesTexto.PreguntaEnviando), "t-meta");
            }
            else if (paso == PasoPregunta.Pionero)
            {
                Titulo = Linea(Textos.Formatear(T(ClavesTexto.PreguntaPioneroTitulo), nombre), "t-title");
                Explicacion = Linea(T(ClavesTexto.PreguntaPioneroTexto));
                foreach (var s in flujo.Sugeridos)
                {
                    var sugerido = s;
                    string unidad = Textos.Formatear(T(ClavesTexto.PreguntaPioneroPor), sugerido.Unidad);
                    var b = Boton(sugerido.Nombre + ", " + unidad, () => servicio?.ElegirSugerido(sugerido.Id), "pregunta-opcion");
                    b.text = "";
                    var etiqueta = Texto(sugerido.Nombre, "t-label"); etiqueta.AddToClassList("pregunta-opcion-nombre"); b.Add(etiqueta);
                    var detalle = Texto(unidad, "t-meta"); detalle.AddToClassList("pregunta-opcion-precio"); b.Add(detalle);
                    Sugeridos.Add(b);
                }
            }
            else if (paso == PasoPregunta.TeCosto)
            {
                string precio = FormatoPrecio.Euros(flujo.ImporteCent.Value);
                // Historia 7.2: un precio fijo en revisión se pregunta como «¿Sigue costando 40 €?»
                Titulo = Linea(Textos.Formatear(T(flujo.PideConfirmar ? ClavesTexto.RevisionSigue : ClavesTexto.PreguntaTeCosto), precio), "t-title");
                Explicacion = Linea(Nombre(flujo.Elegida));
                if (!string.IsNullOrEmpty(error))
                {
                    ErrorEnvio = Linea(T(ClavesTexto.PreguntaError));
                    ErrorEnvio.AddToClassList("pregunta-error");
                }
                Boton(enviando ? T(ClavesTexto.PreguntaEnviando) : Textos.Formatear(T(ClavesTexto.PreguntaSiPrecio), precio), () => { if (servicio != null) _ = servicio.Confirmar(); }, "pregunta-principal");
                Boton(T(flujo.PideConfirmar ? ClavesTexto.RevisionOtro : ClavesTexto.PreguntaNoPrecio), () => servicio?.OtroPrecio(), "pregunta-secundario");
            }
            else
            {
                Titulo = Linea(T(ClavesTexto.PreguntaCuanto), "t-title");
                PintarPrecio(flujo, error, enviando);
            }
            foreach (var b in Botones) b.boton.SetEnabled(!enviando);
            if (Criterios.Count > 0) ActualizarValoracion();
            else if (Enviar != null) ActualizarPrecio();
        }
        void PintarPrecio(FlujoPregunta flujo, string error, bool enviando)
        {
            object opcion = (object)flujo.Elegida ?? flujo.SugeridoElegido;
            if (opcionPrecio != opcion) { opcionPrecio = opcion; Valor = flujo.ImporteInicial; aviso = null; }
            Explicacion = Linea(flujo.Elegida != null ? Nombre(flujo.Elegida) :
                (flujo.SugeridoElegido?.Nombre ?? "") + " · " + Textos.Formatear(T(ClavesTexto.PreguntaPioneroPor), flujo.SugeridoElegido?.Unidad ?? ""));
            Numero = Boton(FormatoPrecio.Euros(Valor), EditarPrecio, "pregunta-numero");
            Numero.RemoveFromClassList("t-label"); Numero.AddToClassList("t-price-grande");
            Numero.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; p.strokeColor = Numero.resolvedStyle.color; p.lineWidth = 1;
                float w = Numero.contentRect.width, y = Numero.contentRect.yMax;
                for (float x = w * .2f; x < w * .8f; x += 8) { p.BeginPath(); p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + 4, y)); p.Stroke(); }
            };
            Campo = new TextField { keyboardType = TouchScreenKeyboardType.DecimalPad };
            Campo.AddToClassList("pregunta-campo"); Campo.AddToClassList("t-price-grande");
            Campo.style.display = DisplayStyle.None; Contenido.Add(Campo);
            Campo.RegisterValueChangedCallback(e =>
            {
                var lectura = ReglaImporte.Leer(e.newValue); aviso = string.IsNullOrEmpty(e.newValue) ? null : lectura.Motivo;
                if (lectura.Ok) Valor = lectura.ImporteCent.Value;
                ActualizarPrecio();
            });
            Campo.RegisterCallback<FocusInEvent>(_ => TecladoAndroid.PasarToques(true), TrickleDown.TrickleDown);
            Campo.RegisterCallback<FocusOutEvent>(_ => TerminarEdicion(), TrickleDown.TrickleDown);
            Campo.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { TerminarEdicion(); e.StopPropagation(); } }, TrickleDown.TrickleDown);
            Aviso = Linea(T(ClavesTexto.PreguntaAyuda), "t-meta");
            conceptoPastillas = flujo.Elegida?.ConceptoId ?? flujo.SugeridoElegido?.Id;
            RotuloPastillas = Texto(T(ClavesTexto.PreguntaOtrosClientes), "t-meta"); RotuloPastillas.name = "pregunta-pastillas-rotulo";
            RotuloPastillas.AddToClassList("pregunta-pastillas-rotulo"); Contenido.Add(RotuloPastillas);
            FilaPastillas = new VisualElement { name = "pregunta-pastillas" }; FilaPastillas.AddToClassList("pregunta-pastillas");
            Contenido.Add(FilaPastillas);
            RefrescarPastillas();
            Regla = new ReglaPrecio { Valor = Valor }; Contenido.Add(Regla); Regla.SetEnabled(!enviando); Campo.SetEnabled(!enviando);
            Regla.Cambiado += v => { Valor = v; aviso = null; ActualizarPrecio(); };
            if (!string.IsNullOrEmpty(error)) { ErrorEnvio = Linea(T(ClavesTexto.PreguntaError)); ErrorEnvio.AddToClassList("pregunta-error"); }
            Enviar = Boton(enviando ? T(ClavesTexto.PreguntaEnviando) : T(ClavesTexto.PreguntaEnviar), () =>
            { if (Enviar.enabledSelf && servicio != null) _ = servicio.EnviarOtro(Valor); }, "pregunta-principal");
        }
        string conceptoPastillas;
        /// <summary>
        /// Rehace solo la fila de pastillas con los aportes de ahora (llegan en vivo): el valor, lo escrito y la edición no
        /// cambian. Reutiliza los botones que siguen (el foco de TalkBack no se pierde). Devuelve si cambió cuántas hay.
        /// </summary>
        public bool RefrescarPastillas()
        {
            if (FilaPastillas == null) return false;
            IReadOnlyList<PrecioAportado> nuevos;
            try { nuevos = aportesLugar == null ? null : ReglaPreciosAportados.MasRepetidos(aportesLugar(), conceptoPastillas, relojPastillas?.Invoke() ?? DateTime.UtcNow); }
            catch (Exception e)
            {
                Debug.LogWarning("PriceMap: no se pudieron leer los aportes para las pastillas: " + e.Message);
                nuevos = null; // una escucha rota deja el paso como sin aportes
            }
            int antes = Pastillas.Count;
            aportados.Clear();
            if (nuevos != null) aportados.AddRange(nuevos);
            while (Pastillas.Count > aportados.Count) { Pastillas[Pastillas.Count - 1].RemoveFromHierarchy(); Pastillas.RemoveAt(Pastillas.Count - 1); }
            while (Pastillas.Count < aportados.Count)
            {
                int indice = Pastillas.Count;
                var b = new Button(() => ElegirPastilla(indice)) { name = "pregunta-pastilla-" + indice, text = "" };
                b.AddToClassList("pregunta-pastilla"); b.AddToClassList("t-label");
                var marca = new VisualElement { name = "marca", pickingMode = PickingMode.Ignore };
                marca.AddToClassList("pregunta-pastilla-marca");
                marca.generateVisualContent += ctx =>
                {
                    var p = ctx.painter2D; var r = marca.contentRect;
                    p.strokeColor = marca.resolvedStyle.color; p.lineWidth = 2; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                    p.BeginPath(); p.MoveTo(new Vector2(r.width * .15f, r.height * .55f));
                    p.LineTo(new Vector2(r.width * .42f, r.height * .8f)); p.LineTo(new Vector2(r.width * .88f, r.height * .22f)); p.Stroke();
                };
                b.Add(marca);
                var importe = new Label { name = "importe", pickingMode = PickingMode.Ignore }; importe.AddToClassList("pregunta-pastilla-importe");
                b.Add(importe);
                FilaPastillas.Add(b); Pastillas.Add(b);
            }
            for (int i = 0; i < Pastillas.Count; i++)
            {
                Pastillas[i].Q<Label>("importe").text = FormatoPrecio.Euros(aportados[i].ImporteCent);
                Pastillas[i].SetEnabled(!bloqueada);
            }
            var mostrar = aportados.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            RotuloPastillas.style.display = mostrar; FilaPastillas.style.display = mostrar;
            MarcarPastillas();
            return antes != Pastillas.Count;
        }
        /// <summary>Pone el importe de esa pastilla en el número y la regla (sin enviar); termina la edición si la había.</summary>
        public void ElegirPastilla(int indice)
        {
            if (bloqueada || Regla == null || indice < 0 || indice >= aportados.Count) return;
            TerminarEdicion();
            Valor = aportados[indice].ImporteCent; aviso = null;
            ActualizarPrecio();
        }
        void MarcarPastillas()
        {
            for (int i = 0; i < Pastillas.Count; i++)
            {
                bool elegida = PastillaElegida(i);
                Pastillas[i].EnableInClassList("pregunta-pastilla--elegida", elegida);
                Pastillas[i].Q("marca").style.display = elegida ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }
        public void EditarPrecio()
        {
            if (bloqueada || Campo == null) return;
            editando = true; aviso = null;
            Campo.SetValueWithoutNotify((Valor / 100m).ToString("0.##", CultureInfo.GetCultureInfo("es-ES")));
            Numero.style.display = DisplayStyle.None; Campo.style.display = DisplayStyle.Flex;
            ActualizarPrecio(); Campo.Focus(); Campo.SelectAll(); EdicionCambiada?.Invoke();
        }
        public void TerminarEdicion()
        {
            if (!editando) return;
            editando = false; aviso = null; CerrarTeclado();
            Campo.style.display = DisplayStyle.None; Numero.style.display = DisplayStyle.Flex;
            ActualizarPrecio(); EdicionCambiada?.Invoke();
        }
        void CerrarTeclado()
        {
            if (Campo?.touchScreenKeyboard != null) Campo.touchScreenKeyboard.active = false;
            TecladoAndroid.PasarToques(false); style.paddingBottom = 0;
        }
        void ActualizarPrecio()
        {
            Numero.text = FormatoPrecio.Euros(Valor); Regla.Valor = Valor;
            Aviso.text = T(aviso.HasValue ? (aviso == MotivoImporte.Alto ? ClavesTexto.PreguntaAlto : ClavesTexto.PreguntaInvalido)
                : editando ? ClavesTexto.PreguntaAyudaEscribir : ClavesTexto.PreguntaAyuda);
            Aviso.EnableInClassList("pregunta-aviso", aviso.HasValue); Campo.EnableInClassList("pregunta-campo-error", aviso.HasValue);
            Enviar.SetEnabled(!bloqueada && !aviso.HasValue && !(editando && string.IsNullOrEmpty(Campo.value)));
            MarcarPastillas();
            PrecioCambiado?.Invoke();
            string nuevoAviso = aviso.HasValue ? Aviso.text : null;
            if (nuevoAviso != null && nuevoAviso != ultimoAviso) AccesibilidadPantalla.Anunciar(nuevoAviso);
            ultimoAviso = nuevoAviso;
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
