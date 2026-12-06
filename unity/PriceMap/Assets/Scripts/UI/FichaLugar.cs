using System;
using System.Collections.Generic;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Ficha del lugar (historia 1.8, parte 1; DESIGN components.sheet): hoja opaca que sube desde abajo, con
    /// esquinas superiores de 24 dp, como mucho el 72 % de la pantalla y desplazamiento interno. Cabecera (nombre,
    /// tipo con la muestra del color de su plantilla y dirección), botón de cerrar de 48 dp, la fila de acciones
    /// reservada (vacía y sin alto hasta que otras épicas la rellenen, FR-10) y los conceptos agrupados por área
    /// en el orden de los datos, con su precio, origen y frescura (FilaConcepto). Sin precios: "Aún no tiene precio".
    ///
    /// Detrás de la hoja hay un velo transparente a pantalla completa: avisa del toque fuera de la hoja para
    /// cambiar de ficha o cerrarla. El gesto no llega al mapa. La abre y cierra PantallaMapa; nada se guarda (AD-3).
    ///
    /// La misma hoja sirve de ficha de punto libre (historia 2.5, AbrirPunto): título con la dirección o las
    /// coordenadas, "Punto en el mapa" y la localidad; sin muestra ni precios. También la de una dirección o un punto
    /// del mapa elegidos en el buscador, ya con sus datos.
    /// </summary>
    public class FichaLugar : VisualElement
    {
        readonly Func<string, string> textos;
        readonly Action alCerrar;
        readonly List<Label> areas = new List<Label>();
        readonly List<FilaConcepto> filas = new List<FilaConcepto>();

        public VisualElement Velo { get; }
        /// <summary>Toque fuera de la hoja, en coordenadas del panel (dp). Sin suscriptor, cierra.</summary>
        public event Action<Vector2> ToqueFuera;
        public VisualElement Hoja { get; }
        public Label Titulo { get; }
        /// <summary>Muestra del color de la plantilla (--color-pin-*), junto al tipo.</summary>
        public VisualElement Muestra { get; }
        /// <summary>Gotita delante de "Punto en el mapa" (historia 2.5); oculta con un lugar.</summary>
        public VisualElement GotaPunto { get; }
        /// <summary>"Clínica privada · Servicio local".</summary>
        public Label Tipo { get; }
        /// <summary>Dirección; oculta si el lugar no la tiene.</summary>
        public Label Direccion { get; }
        /// <summary>«Puede que haya cerrado» (historia 7.2) bajo la dirección; oculta salvo con avisos de cierre suficientes.</summary>
        public EtiquetaRevision Cierre { get; }
        public BotonRedondo BotonCerrar { get; }
        public BotonRedondo BotonFavorito { get; }
        /// <summary>Bandera «Avisar de un precio incorrecto» (historia 7.1), a la izquierda del corazón; solo con un lugar.</summary>
        public BotonRedondo BotonAvisar { get; }
        /// <summary>Lo que dice si hay avisos para esta sesión (sin cuenta sí; con cuenta de negocio no). null: no hay.</summary>
        public Func<bool> AvisosDisponibles { get; set; }
        /// <summary>Se pulsó la bandera.</summary>
        public event Action PedirAvisar;
        /// <summary>Se pulsó «¿Es tu negocio? Reclámalo» (historia 8.1c).</summary>
        public event Action PedirReclamar;
        /// <summary>Enlace «¿Es tu negocio? Reclámalo» al pie de la ficha (8.1c).</summary>
        public Button BotonNegocio { get; private set; }
        /// <summary>Pastilla «Tu solicitud está en revisión» (8.1c), oculta salvo con una reclamación pendiente propia.</summary>
        public EtiquetaRevision EstadoNegocio { get; private set; }
        bool propiedadOculta, propiedadMia;

        // Sitio añadido por la comunidad (historia 6b): etiqueta «Sin confirmar» (la misma de «En revisión»), su explicación y
        // la fila «Sí existe / No existe»; y, con un punto libre, la fila «Añadir un sitio aquí»
        /// <summary>Lo que se sabe de un sitio de la comunidad: su estado, si lo añadió esta cuenta y si ya votó.</summary>
        public readonly struct SituacionSitio
        {
            public EstadoSitio Estado { get; }
            public bool Propio { get; }
            public bool Votado { get; }
            public SituacionSitio(EstadoSitio estado, bool propio, bool votado) { Estado = estado; Propio = propio; Votado = votado; }
        }
        /// <summary>La situación del sitio con ese id; null si no es un sitio de la comunidad (o no se sabe).</summary>
        public Func<string, SituacionSitio?> SitioDe { get; set; }
        /// <summary>Lo que dice si se puede añadir un sitio (hay servicio). null: no.</summary>
        public Func<bool> AnadirSitioDisponible { get; set; }
        public EtiquetaRevision EtiquetaSitio { get; private set; }
        public Label ExplicacionSitio { get; private set; }
        public VisualElement FilaVoto { get; private set; }
        public Button BotonSi { get; private set; }
        public Button BotonNo { get; private set; }
        public Label VotoEstado { get; private set; }
        public VisualElement FilaAnadirSitio { get; private set; }
        public BotonAnadirSitio AnadirSitio { get; private set; }
        /// <summary>Se votó «Sí existe» (true) o «No existe» (false).</summary>
        public event Action<bool> PedirVotar;
        /// <summary>Se pulsó «Añadir un sitio aquí».</summary>
        public event Action PedirAnadirSitio;
        /// <summary>Se desplegó o plegó la explicación de «Sin confirmar» (la pantalla rehace el recorrido de TalkBack).</summary>
        public event Action<EtiquetaRevision> SitioAlternado;
        public bool SitioSinConfirmar { get; private set; }
        public bool VotoVisible => SitioSinConfirmar && BotonSi.style.display != DisplayStyle.None;
        public bool AnadirSitioVisible => Punto.HasValue && AnadirSitioDisponible != null && AnadirSitioDisponible();
        string sitioVisto;
        public void TocarVoto(bool existe) { if (VotoVisible) PedirVotar?.Invoke(existe); }
        public void TocarAnadirSitio() { if (AnadirSitioVisible) PedirAnadirSitio?.Invoke(); }
        public void TocarEtiquetaSitio()
        {
            if (!SitioSinConfirmar) return;
            ExplicacionSitio.style.display = ExplicacionSitio.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None;
            SitioAlternado?.Invoke(EtiquetaSitio);
        }
        /// <summary>Pone la etiqueta, la explicación y la fila de voto según el sitio que enseña la ficha (nada si no es un sitio).</summary>
        public void RefrescarSitio()
        {
            if (EtiquetaSitio == null) return;
            var situacion = Lugar != null ? SitioDe?.Invoke(Lugar.Id) : null;
            SitioSinConfirmar = situacion.HasValue && situacion.Value.Estado == EstadoSitio.SinConfirmar;
            EnableInClassList("ficha--sitio", SitioSinConfirmar);
            string id = SitioSinConfirmar ? Lugar.Id : null;
            if (id != sitioVisto) { sitioVisto = id; ExplicacionSitio.style.display = DisplayStyle.None; }
            EtiquetaSitio.style.display = SitioSinConfirmar ? DisplayStyle.Flex : DisplayStyle.None;
            if (!SitioSinConfirmar) ExplicacionSitio.style.display = DisplayStyle.None;
            bool propio = SitioSinConfirmar && situacion.Value.Propio, votado = SitioSinConfirmar && situacion.Value.Votado;
            FilaVoto.style.display = SitioSinConfirmar ? DisplayStyle.Flex : DisplayStyle.None;
            var botones = SitioSinConfirmar && !propio && !votado ? DisplayStyle.Flex : DisplayStyle.None;
            BotonSi.style.display = botones; BotonNo.style.display = botones;
            VotoEstado.text = propio ? textos(ClavesTexto.SitioPropio) : votado ? textos(ClavesTexto.SitioVotado) : "";
            VotoEstado.style.display = propio || votado ? DisplayStyle.Flex : DisplayStyle.None;
            if (FilaAnadirSitio != null) FilaAnadirSitio.style.display = AnadirSitioVisible ? DisplayStyle.Flex : DisplayStyle.None;
        }
        /// <summary>Se pulsó «Editar precios» (historia 8.3).</summary>
        public event Action PedirEditarPrecios;
        /// <summary>«Editar precios» (historia 8.3), bajo las acciones: solo en un local propio con la propiedad verificada.</summary>
        public Button BotonEditarPrecios { get; private set; }
        /// <summary>El botón «Editar precios» está a la vista: un lugar no público cuya propiedad verificada es de esta sesión.</summary>
        public bool EditarPreciosVisible => Lugar != null && !Lugar.Publico && propiedadMia;
        /// <summary>Pulsa «Editar precios» si está a la vista.</summary>
        public void TocarEditarPrecios() { if (EditarPreciosVisible) PedirEditarPrecios?.Invoke(); }
        /// <summary>El enlace de reclamar está a la vista: un lugar no público sin propiedad verificada ni pendiente propia.</summary>
        public bool NegocioVisible => Lugar != null && !Lugar.Publico && !propiedadOculta;
        /// <summary>Pone el enlace y la pastilla según la propiedad leída (null: sin propiedad o sin saber) y el uid de la sesión.</summary>
        public void RefrescarNegocio(Propiedad propiedad = null, string uid = null, string lugarId = null)
        {
            bool pendiente = propiedad != null && propiedad.Estado == EstadoPropiedad.Pendiente && uid != null && propiedad.Uid == uid;
            propiedadOculta = propiedad?.Estado == EstadoPropiedad.Verificada || pendiente;
            // «Editar precios» solo si la propiedad leída es de este mismo lugar (una lectura tardía de otro no vale)
            propiedadMia = propiedad?.Estado == EstadoPropiedad.Verificada && uid != null && propiedad.Uid == uid && lugarId != null && lugarId == Lugar?.Id;
            if (BotonEditarPrecios != null) BotonEditarPrecios.style.display = EditarPreciosVisible ? DisplayStyle.Flex : DisplayStyle.None;
            BotonNegocio.style.display = NegocioVisible ? DisplayStyle.Flex : DisplayStyle.None;
            // «Pendiente de verificar» de las altas de la 8.2 ya no existe: un sitio de la comunidad no tiene propiedad pendiente
            EstadoNegocio.Texto.text = textos(ClavesTexto.NegocioRevision);
            EstadoNegocio.style.display = Lugar != null && !Lugar.Publico && pendiente ? DisplayStyle.Flex : DisplayStyle.None;
            RefrescarSitio();
        }
        Button NuevoVoto(string nombre, string clave, bool existe)
        {
            var b = new Button(() => TocarVoto(existe)) { name = nombre, text = textos(clave) };
            b.AddToClassList("ficha__voto-boton"); b.AddToClassList("t-label");
            return b;
        }
        /// <summary>Pulsa el enlace de reclamar si está a la vista.</summary>
        public void TocarNegocio() { if (NegocioVisible) PedirReclamar?.Invoke(); }
        /// <summary>La bandera está a la vista: un lugar (no un punto libre) y avisos disponibles.</summary>
        public bool AvisarVisible => Lugar != null && AvisosDisponibles != null && AvisosDisponibles();
        public void RefrescarAviso()
        {
            BotonAvisar.style.display = AvisarVisible ? DisplayStyle.Flex : DisplayStyle.None;
            Ofertas?.PonerPuedeAvisar(AvisarVisible); // 8.4: «¿Ya no está vigente?» sigue a la bandera
        }
        /// <summary>
        /// Historia 8.4: las ofertas vigentes de un lugar por su id (<see cref="Aplicacion.ServicioOfertas.Vigentes"/>); null: ninguna.
        /// </summary>
        public Func<string, IReadOnlyList<Oferta>> OfertasDe { get; set; }
        /// <summary>Bloque «Ofertas» de la ficha abierta; null si el lugar no tiene ninguna vigente.</summary>
        public BloqueOfertas Ofertas { get; private set; }
        /// <summary>Se pulsó «¿Ya no está vigente?» en una oferta.</summary>
        public event Action<Oferta> PedirAvisarOferta;
        // «Avísame si cambia» (historia 7.3, maqueta B): botón bajo las acciones, solo con un lugar con precios posibles y un
        // servicio de vigilancia para la sesión (sin cuenta sí sale: pedirá cuenta; con cuenta de negocio no)
        Aplicacion.ServicioVigilancia vigilancia;
        /// <summary>Lo que dice si hay vigilancia para esta sesión (sin cuenta sí; con negocio no). null: no hay.</summary>
        public Func<bool> VigilanciaDisponible { get; set; }
        /// <summary>Se pulsó «Avísame si cambia».</summary>
        public event Action PedirAvisame;
        public VisualElement FilaAvisame { get; private set; }
        public BotonAvisame Avisame { get; private set; }
        /// <summary>El botón está a la vista: un lugar con precios y vigilancia disponible.</summary>
        public bool AvisameVisible => Lugar != null && !Lugar.Publico && vigilancia != null && VigilanciaDisponible != null && VigilanciaDisponible();
        public void VincularVigilancia(Aplicacion.ServicioVigilancia servicio)
        {
            if (vigilancia != null) vigilancia.Cambiado -= RefrescarAvisame;
            vigilancia = servicio;
            if (vigilancia != null) vigilancia.Cambiado += RefrescarAvisame;
            RefrescarAvisame();
        }
        /// <summary>Pone el botón al día: si se ve, si ya vigila el lugar y si el lugar tiene precio (otro texto).</summary>
        public void RefrescarAvisame()
        {
            if (FilaAvisame == null) return;
            bool visible = AvisameVisible;
            FilaAvisame.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            bool sinPrecio = HuellaPrecio.De(ConAportes?.Invoke(Lugar) ?? Lugar, ahoraPrecios).Length == 0;
            Avisame.Poner(vigilancia.Esta(Lugar.Id), sinPrecio);
        }
        // «Añadir al plan» (historia 9.1, maqueta: fila bajo las acciones): un lugar o un punto libre, con el plan de la sesión
        Aplicacion.ServicioPlan plan;
        /// <summary>Lo que dice si hay plan para esta sesión (sin cuenta sí: pedirá cuenta; con negocio no). null: no hay.</summary>
        public Func<bool> PlanDisponible { get; set; }
        /// <summary>Se pulsó «Añadir al plan» / «En tu plan».</summary>
        public event Action PedirPlan;
        public VisualElement FilaPlan { get; private set; }
        public BotonAnadirPlan AnadirPlan { get; private set; }
        /// <summary>La fila está a la vista: un lugar o un punto libre y plan disponible para la sesión.</summary>
        public bool PlanVisible => (Lugar != null || Punto.HasValue) && plan != null && PlanDisponible != null && PlanDisponible();
        /// <summary>Posición (1…) en el plan de lo que enseña la ficha; 0 si no está.</summary>
        public int ParadaDePlan => plan == null ? 0 : (Lugar != null ? ReglaPlan.IndiceDeLugar(plan.Plan, Lugar.Id)
            : Punto.HasValue ? ReglaPlan.IndiceDePuntoCerca(plan.Plan, Punto.Value) : -1) + 1;
        public void VincularPlan(Aplicacion.ServicioPlan servicio)
        {
            if (plan != null) plan.Cambiado -= RefrescarPlan;
            plan = servicio;
            if (plan != null) plan.Cambiado += RefrescarPlan;
            RefrescarPlan();
        }
        /// <summary>Pone la fila al día: si se ve y si lo que enseña la ficha ya está en el plan.</summary>
        public void RefrescarPlan()
        {
            if (FilaPlan == null) return;
            bool visible = PlanVisible;
            FilaPlan.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible) AnadirPlan.Poner(ParadaDePlan);
        }
        /// <summary>Pulsa la fila si está a la vista (pruebas y TalkBack).</summary>
        public void TocarPlan() { if (PlanVisible) PedirPlan?.Invoke(); }
        Aplicacion.ServicioFavoritos favoritos;
        public void VincularFavoritos(Aplicacion.ServicioFavoritos servicio)
        {
            if (favoritos != null) favoritos.Cambiados -= RefrescarFavorito;
            favoritos = servicio;
            if (favoritos != null) favoritos.Cambiados += RefrescarFavorito;
            RefrescarFavorito();
        }
        public string FavoritoId => Lugar?.Id ?? puntoFavoritoId;
        string puntoFavoritoId;
        public string DireccionPunto { get; private set; } = "";
        public event Action PedirNombreFavorito;
        string puntoCandidato, nombreCandidato;
        /// <summary>Punto que se acaba de mandar guardar: la ficha lo da por suyo cuando el servicio ya lo tiene
        /// (con «Ahora no» nunca llega y no queda ningún id fantasma).</summary>
        public void EsperarFavorito(string id, string nombre)
        {
            puntoCandidato = id; nombreCandidato = nombre;
            RefrescarFavorito();
        }
        public void AbrirFavorito(Favorito favorito)
        {
            AbrirPunto(favorito.Posicion, null, favorito.Nombre, textos(ClavesTexto.PuntoTipo), false, favorito.Direccion);
            DireccionPunto = favorito.Direccion;
            puntoFavoritoId = favorito.Id;
            RefrescarFavorito();
        }
        public void RefrescarFavorito()
        {
            BotonFavorito.style.display = Posicion != null && favoritos != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (favoritos == null) return;
            if (puntoCandidato != null && Punto.HasValue && favoritos.Es(puntoCandidato))
            {
                // Guardado: arriba el nombre y debajo la dirección, como al abrirlo desde la lista.
                puntoFavoritoId = puntoCandidato; puntoCandidato = null;
                Titulo.text = nombreCandidato;
                if (!BuscandoDireccion) PonerLineaDireccion(false, DireccionPunto);
            }
            bool guardado = favoritos.Es(FavoritoId);
            BotonFavorito.Icono = guardado ? Icono.CorazonLleno : Icono.Corazon;
            BotonFavorito.tooltip = textos(guardado ? ClavesTexto.FavoritosQuitar : ClavesTexto.FavoritosGuardar);
        }
        void TocarFavorito()
        {
            if (favoritos == null) return;
            if (favoritos.Es(FavoritoId)) favoritos.Quitar(FavoritoId);
            else if (Lugar != null) favoritos.Guardar(Lugar.Id);
            else if (Punto.HasValue) PedirNombreFavorito?.Invoke();
        }
        /// <summary>Fila de acciones bajo la cabecera (FR-10): su sitio en el árbol es fijo, fuera del contenido.</summary>
        public VisualElement FilaAcciones { get; }
        /// <summary>
        /// Modos (coche y a pie) con sus minutos y el botón Ir (historia 2.6). Oculta hasta que PantallaMapa tiene
        /// rutas (MostrarAcciones).
        /// </summary>
        public FilaAcciones Acciones { get; }
        public bool AccionesVisibles => Acciones.style.display != DisplayStyle.None;
        public ScrollView Contenido { get; }
        /// <summary>Hueco bajo el contenido con el alto de la barra de gestos (zona segura inferior).</summary>
        public VisualElement HuecoInferior { get; }

        /// <summary>Encabezados de área en el orden en que se ven.</summary>
        public IReadOnlyList<Label> Areas => areas;
        public IReadOnlyList<FilaConcepto> Filas => filas;
        /// <summary>"Aún no tiene precio"; null si el lugar tiene algún precio o "Consultar".</summary>
        public Label SinPrecio { get; private set; }

        /// <summary>Lugar de la ficha; null con la ficha de un punto libre.</summary>
        public Lugar Lugar { get; private set; }
        /// <summary>Punto libre de la ficha (historia 2.5); null con la ficha de un lugar.</summary>
        public Coordenada? Punto { get; private set; }
        /// <summary>Dirección o punto del mapa del buscador que enseña la ficha, con sus datos ya sabidos; null en los demás.</summary>
        public Aplicacion.ResultadoBusqueda Conocido { get; private set; }
        /// <summary>Coordenada de lo que enseña la ficha: el lugar o el punto libre.</summary>
        public Coordenada? Posicion => Lugar != null ? Lugar.Posicion : Punto;
        /// <summary>Con un punto libre: true mientras se espera su dirección ("Buscando la dirección…").</summary>
        public bool BuscandoDireccion { get; private set; }
        public bool Abierta { get; private set; }

        /// <param name="alCerrar">Lo que hacen el botón de cerrar y el toque fuera de la hoja.</param>
        /// <param name="textos">Textos de la UI (por defecto Localization); las pruebas pasan los de es-ES.</param>
        public FichaLugar(Action alCerrar, Func<string, string> textos = null)
        {
            this.alCerrar = alCerrar;
            this.textos = textos ?? (c => Textos.T(c));
            name = "ficha";
            AddToClassList("ficha");
            pickingMode = PickingMode.Ignore;

            // Velo debajo de la hoja: conserva el toque al soltar y comunica su posición en el panel
            Velo = new VisualElement { name = "ficha-velo", pickingMode = PickingMode.Position };
            Velo.AddToClassList("ficha__velo");
            Velo.AddManipulator(new Clickable(TocarVelo));
            Add(Velo);

            Hoja = new VisualElement { name = "ficha-hoja", pickingMode = PickingMode.Position };
            Hoja.AddToClassList("ficha__hoja");
            Add(Hoja);

            var cabecera = Nuevo("ficha-cabecera", "ficha__cabecera");
            Hoja.Add(cabecera);
            var textosCabecera = Nuevo("ficha-cabecera-textos", "ficha__cabecera-textos");
            cabecera.Add(textosCabecera);
            Titulo = Texto("ficha-titulo", "ficha__titulo", "t-title");
            textosCabecera.Add(Titulo);
            var lineaTipo = Nuevo("ficha-linea-tipo", "ficha__linea-tipo");
            textosCabecera.Add(lineaTipo);
            Muestra = Nuevo("ficha-muestra", "ficha__muestra");
            lineaTipo.Add(Muestra);
            // Gotita del punto libre (historia 2.5), en el sitio de la muestra: su color es el del centro; el del
            // cuerpo lo lleva el hijo que la dibuja
            GotaPunto = Nuevo("ficha-gota", "ficha__gota");
            var cuerpoGota = Nuevo("ficha-gota-cuerpo", "ficha__gota-cuerpo");
            cuerpoGota.generateVisualContent += mgc =>
                ChinchetaPunto.Dibujar(mgc, cuerpoGota.contentRect, cuerpoGota.resolvedStyle.color, GotaPunto.resolvedStyle.color, 0f);
            cuerpoGota.RegisterCallback<GeometryChangedEvent>(_ => cuerpoGota.MarkDirtyRepaint());
            GotaPunto.Add(cuerpoGota);
            GotaPunto.style.display = DisplayStyle.None;
            lineaTipo.Add(GotaPunto);
            Tipo = Texto("ficha-tipo", "ficha__tipo", "t-meta");
            lineaTipo.Add(Tipo);
            Direccion = Texto("ficha-direccion", "ficha__direccion", "t-meta");
            textosCabecera.Add(Direccion);
            BotonAvisar = new BotonRedondo(Icono.Bandera, () => PedirAvisar?.Invoke()) { name = "ficha-avisar" };
            BotonAvisar.AddToClassList("ficha__avisar");
            BotonAvisar.tooltip = this.textos(ClavesTexto.AvisarBoton);
            cabecera.Add(BotonAvisar);
            BotonFavorito = new BotonRedondo(Icono.Corazon, TocarFavorito) { name = "ficha-favorito" };
            BotonFavorito.AddToClassList("ficha__favorito");
            cabecera.Add(BotonFavorito);
            RefrescarFavorito();
            BotonCerrar = new BotonRedondo(Icono.Cerrar, Cerrar) { name = "ficha-cerrar" };
            BotonCerrar.AddToClassList("ficha__cerrar");
            cabecera.Add(BotonCerrar);

            // Historia 7.2: «Puede que haya cerrado», justo bajo la cabecera y con todo el ancho de la hoja (al 200 % la columna
            // del nombre es estrecha y el aviso ocuparía media pantalla)
            var filaCierre = Nuevo("ficha-fila-cierre", "ficha__fila-cierre");
            Hoja.Add(filaCierre);
            Cierre = new EtiquetaRevision(this.textos(ClavesTexto.RevisionCierre)) { name = "ficha-cierre" };
            Cierre.AddToClassList("ficha__cierre");
            Cierre.style.display = DisplayStyle.None;
            filaCierre.Add(Cierre);

            EstadoNegocio = new EtiquetaRevision(this.textos(ClavesTexto.NegocioRevision)) { name = "ficha-negocio-estado" };
            EstadoNegocio.AddToClassList("ficha__cierre");
            filaCierre.Add(EstadoNegocio);
            EtiquetaSitio = new EtiquetaRevision(this.textos(ClavesTexto.SitioSinConfirmar), TocarEtiquetaSitio) { name = "ficha-sitio-estado" };
            EtiquetaSitio.AddToClassList("ficha__cierre");
            EtiquetaSitio.style.display = DisplayStyle.None;
            filaCierre.Add(EtiquetaSitio);
            ExplicacionSitio = new Label(this.textos(ClavesTexto.SitioExplicacion)) { name = "ficha-sitio-explicacion", pickingMode = PickingMode.Ignore };
            ExplicacionSitio.AddToClassList("ficha__revision-texto"); ExplicacionSitio.AddToClassList("ficha__sitio-explicacion"); ExplicacionSitio.AddToClassList("t-meta");
            ExplicacionSitio.style.display = DisplayStyle.None;
            filaCierre.Add(ExplicacionSitio);
            FilaVoto = Nuevo("ficha-fila-voto", "ficha__voto");
            FilaVoto.style.display = DisplayStyle.None;
            BotonSi = NuevoVoto("ficha-voto-si", ClavesTexto.SitioVotoSi, true); FilaVoto.Add(BotonSi);
            BotonNo = NuevoVoto("ficha-voto-no", ClavesTexto.SitioVotoNo, false); FilaVoto.Add(BotonNo);
            VotoEstado = Texto("ficha-voto-estado", "ficha__voto-estado", "t-meta");
            VotoEstado.style.display = DisplayStyle.None;
            FilaVoto.Add(VotoEstado);
            filaCierre.Add(FilaVoto);
            BotonNegocio = new Button(TocarNegocio) { name = "ficha-negocio", text = this.textos(ClavesTexto.NegocioEnlace) };
            BotonNegocio.AddToClassList("ficha__negocio"); BotonNegocio.AddToClassList("t-meta-fuerte");
            RefrescarNegocio();

            FilaAcciones = Nuevo("fila-acciones", "ficha__acciones");
            Hoja.Add(FilaAcciones);
            Acciones = new FilaAcciones(this.textos);
            FilaAcciones.Add(Acciones);
            MostrarAcciones(false);

            FilaPlan = Nuevo("fila-plan", "ficha__plan");
            AnadirPlan = new BotonAnadirPlan(() => PedirPlan?.Invoke(), this.textos);
            FilaPlan.Add(AnadirPlan);
            FilaPlan.style.display = DisplayStyle.None;
            Hoja.Add(FilaPlan);

            FilaAnadirSitio = Nuevo("fila-anadir-sitio", "ficha__plan");
            AnadirSitio = new BotonAnadirSitio(() => PedirAnadirSitio?.Invoke(), this.textos);
            FilaAnadirSitio.Add(AnadirSitio);
            FilaAnadirSitio.style.display = DisplayStyle.None;
            Hoja.Add(FilaAnadirSitio);
            RefrescarSitio();

            FilaAvisame = Nuevo("fila-avisame", "ficha__avisame");
            Avisame = new BotonAvisame(() => PedirAvisame?.Invoke(), this.textos);
            FilaAvisame.Add(Avisame);
            FilaAvisame.style.display = DisplayStyle.None;
            Hoja.Add(FilaAvisame);

            // Historia 8.3: el dueño verificado edita sus precios desde la ficha de su local
            BotonEditarPrecios = new Button(TocarEditarPrecios) { name = "ficha-editar-precios", text = this.textos(ClavesTexto.PreciosEditar) };
            BotonEditarPrecios.AddToClassList("ficha__editar-precios"); BotonEditarPrecios.AddToClassList("t-label");
            BotonEditarPrecios.style.display = DisplayStyle.None;
            Hoja.Add(BotonEditarPrecios);

            // Sin barras de desplazamiento (no hay tema por defecto de Unity que las dibuje): se arrastra con el dedo
            Contenido = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "ficha-contenido",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            Contenido.AddToClassList("ficha__contenido");
            Contenido.contentContainer.RegisterCallback<GeometryChangedEvent>(RepetirDesplazamiento);
            // Si el usuario desplaza, manda él
            Contenido.RegisterCallback<PointerDownEvent>(_ => desplazamientoPendiente = null, TrickleDown.TrickleDown);
            Contenido.RegisterCallback<WheelEvent>(_ => desplazamientoPendiente = null, TrickleDown.TrickleDown);
            Hoja.Add(Contenido);

            HuecoInferior = Nuevo("ficha-hueco-inferior", "ficha__hueco-inferior");
            Hoja.Add(HuecoInferior);

            // Con la fuente grande (≥ 1,5) los botones redondos pasan a una fila propia bajo la dirección y el nombre usa
            // todo el ancho; a escala normal no cambia nada (clase ficha--escala-grande)
            RegisterCallback<GeometryChangedEvent>(_ => EnableInClassList(ClaseEscalaGrande, EscalaFuente.Sistema >= EscalaBotonesAparte));

            Mostrar(false);
        }

        /// <summary>Desde esta escala de fuente los botones de la cabecera van en su propia fila.</summary>
        public const float EscalaBotonesAparte = 1.5f;
        public const string ClaseEscalaGrande = "ficha--escala-grande";

        /// <summary>
        /// Rellena la ficha con el lugar, calculando cada precio con "ahora" (AD-12, en UTC), y la muestra. La
        /// variante vigente de cada concepto se elige con "ahora" pasado a la hora local del móvil.
        /// </summary>
        public void Abrir(Lugar lugar, DateTime ahora)
        {
            Lugar = lugar ?? throw new ArgumentNullException(nameof(lugar));
            Punto = null;
            RefrescarNegocio();
            Conocido = null;
            BuscandoDireccion = false;
            RemoveFromClassList(ClasePunto);
            Titulo.text = lugar.Nombre;
            Muestra.style.display = DisplayStyle.Flex;
            GotaPunto.style.display = DisplayStyle.None;
            foreach (var p in new[] { Plantilla.ServicioLocal, Plantilla.Hosteleria, Plantilla.Ocio })
                Muestra.EnableInClassList(ClaseMuestra(p), p == lugar.Plantilla);
            Tipo.text = Textos.Formatear(textos(ClavesTexto.FichaTipo), lugar.Tipo, textos(ClavePlantilla(lugar.Plantilla)));
            Direccion.text = lugar.Direccion;
            Direccion.style.display = string.IsNullOrWhiteSpace(lugar.Direccion) ? DisplayStyle.None : DisplayStyle.Flex;
            Acciones.Reiniciar(Textos.Formatear(textos(ClavesTexto.FichaIrA), lugar.Nombre));

            ahoraPrecios = ahora;
            explicaciones.Clear();
            PintarConceptos(ConAportes?.Invoke(lugar) ?? lugar, ahora);
            Contenido.scrollOffset = Vector2.zero;
            desplazamientoPendiente = null;
            Mostrar(true);
        }

        /// <summary>
        /// Historia 4.10, parte 2: rehace el lugar con los aportes de sus clientes antes de pintar sus precios (null: tal
        /// como se cargó). <see cref="Lugar"/> sigue siendo el lugar que se abrió.
        /// </summary>
        public Func<Lugar, Lugar> ConAportes { get; set; }

        /// <summary>
        /// Historia 7.2: qué está en revisión en un lugar, por su id (<see cref="Aplicacion.ServicioRevision.De"/>); null:
        /// nada. Los precios siguen visibles con la etiqueta «En revisión» y, con avisos de cierre, «Puede que haya cerrado».
        /// </summary>
        public Func<string, Revision> RevisionDe { get; set; }

        readonly HashSet<string> explicaciones = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>Se ha desplegado o plegado una explicación (la pantalla rehace el recorrido de TalkBack).</summary>
        public event Action<EtiquetaRevision> RevisionAlternada;

        /// <summary>La explicación desplegada bajo el concepto con ese id, o null si no lo está.</summary>
        public Label Explicacion(string conceptoId) => Contenido.Q<Label>("ficha-revision-" + conceptoId);

        /// <summary>Despliega o pliega la explicación de «En revisión» bajo la fila de ese concepto (lo hace el toque del chip).</summary>
        public void AlternarRevision(string conceptoId)
        {
            var fila = Fila(conceptoId);
            if (fila == null || fila.Etiqueta == null) return;
            var actual = Explicacion(conceptoId);
            if (actual != null) { EscalaFuente.Olvidar(actual); actual.RemoveFromHierarchy(); explicaciones.Remove(conceptoId); }
            else
            {
                explicaciones.Add(conceptoId);
                Contenido.contentContainer.Insert(Contenido.contentContainer.IndexOf(fila) + 1, NuevaExplicacion(conceptoId));
            }
            RevisionAlternada?.Invoke(fila.Etiqueta);
        }

        Label NuevaExplicacion(string conceptoId)
        {
            var l = new Label(textos(ClavesTexto.RevisionExplicacion)) { name = "ficha-revision-" + conceptoId, pickingMode = PickingMode.Ignore };
            l.AddToClassList("ficha__revision-texto");
            l.AddToClassList("t-meta");
            return l;
        }

        DateTime ahoraPrecios;
        Vector2? desplazamientoPendiente;

        /// <summary>
        /// Vuelve a pintar los precios del lugar abierto (han cambiado sus aportes) sin cerrarse, sin tocar la cabecera ni
        /// las acciones y sin perder el desplazamiento. Devuelve false si no hay ficha de lugar abierta.
        /// </summary>
        public bool RefrescarPrecios()
        {
            if (!Abierta || Lugar == null) return false;
            var desplazamiento = Contenido.scrollOffset;
            PintarConceptos(ConAportes?.Invoke(Lugar) ?? Lugar, ahoraPrecios);
            RefrescarAvisame(); // sin precio ↔ con precio cambia el texto
            Contenido.scrollOffset = desplazamiento;
            // El contenido nuevo aún no está dispuesto (el desplazador puede quedarse corto): se repite al disponerse y, si
            // ese aviso no llega (misma geometría), se olvida poco después para que no salte más tarde
            desplazamientoPendiente = desplazamiento;
            Contenido.schedule.Execute(() => RepetirDesplazamiento(null)).StartingIn(50);
            return true;
        }

        void RepetirDesplazamiento(GeometryChangedEvent _)
        {
            if (desplazamientoPendiente == null) return;
            Contenido.scrollOffset = desplazamientoPendiente.Value;
            desplazamientoPendiente = null;
        }

        /// <summary>
        /// Quita las filas de la ficha anterior (su tamaño base de letra ya no hace falta, EscalaFuente). El enlace «¿Es tu
        /// negocio?» se queda: es el mismo elemento de siempre y, si se olvidara su tamaño base con la letra ya escalada,
        /// la siguiente pasada tomaría la letra grande como base y la volvería a escalar en cada repintado.
        /// </summary>
        void VaciarContenido()
        {
            BotonNegocio.RemoveFromHierarchy();
            ExplicacionSitio.RemoveFromHierarchy(); // igual que el enlace: su tamaño base de letra se conserva
            FilaVoto.RemoveFromHierarchy();
            EscalaFuente.Olvidar(Contenido);
            Contenido.Clear();
        }

        /// <summary>
        /// La explicación y la fila de voto de un sitio sin confirmar van al principio del contenido que se desplaza: fijas
        /// bajo la cabecera, al 200 % se comían el alto del ScrollView y las filas de debajo quedaban sin sitio.
        /// </summary>
        void ColocarSitio()
        {
            Contenido.contentContainer.Insert(0, ExplicacionSitio);
            Contenido.contentContainer.Insert(1, FilaVoto);
        }

        void PintarConceptos(Lugar lugar, DateTime ahora)
        {
            VaciarContenido();
            areas.Clear();
            filas.Clear();
            SinPrecio = null;
            Ofertas = null;

            // Ofertas vigentes (8.4), lo primero bajo las acciones; un lugar público no las tiene
            var vigentes = lugar.Publico ? null : OfertasDe?.Invoke(lugar.Id);
            if (vigentes != null && vigentes.Count > 0)
            {
                Ofertas = new BloqueOfertas(vigentes, textos, o => PedirAvisarOferta?.Invoke(o), AvisarVisible);
                Contenido.Add(Ofertas);
            }

            // La vigente depende de la hora del móvil: "ahora" llega en UTC desde el Arranque (AD-12)
            var horaLocal = ahora.ToLocalTime();
            var revision = lugar.Publico ? PriceMap.Dominio.Revision.Ninguna : RevisionDe?.Invoke(lugar.Id) ?? PriceMap.Dominio.Revision.Ninguna;
            Cierre.style.display = revision.PosibleCierre ? DisplayStyle.Flex : DisplayStyle.None;

            // Solo los conceptos con importe o "Consultar"; sin nada que mostrar, no se inventa nada (UX-DR16)
            var porArea = new List<(string area, List<FilaConcepto> filas)>();
            foreach (var c in lugar.Conceptos)
            {
                if (c == null) continue;
                var precio = CalculadoraPrecio.Calcular(c.Fuentes, ahora);
                if (!precio.TienePrecio && !precio.EsConsultar) continue;
                var grupo = porArea.Find(g => g.area == c.Area);
                if (grupo.filas == null) { grupo = (c.Area, new List<FilaConcepto>()); porArea.Add(grupo); }
                string id = c.Id;
                precio = precio.ConRevision(revision.EnRevision(id), revision.PosibleCierre);
                grupo.filas.Add(new FilaConcepto(c, precio, textos, ahora, horaLocal, () => AlternarRevision(id)));
            }

            // Agrupados por área, en el orden en que aparece cada área en los datos
            foreach (var (area, filasArea) in porArea)
            {
                if (!string.IsNullOrWhiteSpace(area))
                {
                    var encabezado = new Label(area) { name = "ficha-area", pickingMode = PickingMode.Ignore };
                    encabezado.AddToClassList("ficha__area");
                    encabezado.AddToClassList("t-label");
                    Contenido.Add(encabezado);
                    areas.Add(encabezado);
                }
                foreach (var f in filasArea)
                {
                    Contenido.Add(f);
                    filas.Add(f);
                    // Una explicación que estaba desplegada se mantiene al repintar (llega un aviso o un aporte)
                    if (f.Etiqueta != null && explicaciones.Contains(f.Concepto.Id)) Contenido.Add(NuevaExplicacion(f.Concepto.Id));
                    else explicaciones.Remove(f.Concepto.Id);
                }
            }

            if (filas.Count == 0)
            {
                SinPrecio = new Label(textos(ClavesTexto.FichaSinPrecio)) { name = "ficha-sin-precio", pickingMode = PickingMode.Ignore };
                SinPrecio.AddToClassList("ficha__sin-precio");
                SinPrecio.AddToClassList("t-body");
                Contenido.Add(SinPrecio);
            }
            Contenido.Add(BotonNegocio);
            ColocarSitio();
        }

        /// <summary>Clase de la ficha con un punto libre (historia 2.5).</summary>
        public const string ClasePunto = "ficha--punto";

        /// <summary>
        /// Ficha de punto libre (historia 2.5): la misma hoja, sin muestra ni precios. Título con las coordenadas
        /// ("36,7781, -6,3515") hasta que llegue la dirección, subtítulo "Punto en el mapa" y, debajo, "Buscando la
        /// dirección…" si se va a preguntar (buscando) o nada. Nada se guarda (FR17).
        /// </summary>
        public void AbrirPunto(Coordenada punto, bool buscando) =>
            AbrirPunto(punto, null, TextoCoordenadas(punto, textos), textos(ClavesTexto.PuntoTipo), buscando, null);

        /// <summary>
        /// Ficha de punto libre de una dirección o un punto del mapa del buscador, con sus datos ya sabidos (22/11/2026):
        /// nunca sale "Buscando la dirección…". Dirección: "Calle Ancha, 10" (sin calle, el nombre del resultado), "Punto
        /// en el mapa" y la localidad si la hay y no repite el título; un sitio con nombre propio además de calle
        /// (23/11/2026), su nombre y debajo "Avenida Calzada, 20, Sanlúcar de Barrameda". Punto del mapa: su nombre y, en
        /// el sitio de "Punto en el mapa", su categoría ("Banco").
        /// </summary>
        public void AbrirPunto(Aplicacion.ResultadoBusqueda conocido)
        {
            if (conocido == null) throw new ArgumentNullException(nameof(conocido));
            bool esDireccion = conocido.Tipo == Aplicacion.TipoResultado.Direccion;
            string titulo = (esDireccion ? TituloDireccion(conocido.Direccion, textos) : null) ?? conocido.Nombre.Trim();
            if (titulo.Length == 0) titulo = TextoCoordenadas(conocido.Posicion, textos);
            string tipo = esDireccion ? "" : FilaResultado.Mayuscula(FilaResultado.TipoDe(conocido, textos));
            if (string.IsNullOrWhiteSpace(tipo)) tipo = textos(ClavesTexto.PuntoTipo);
            string localidad = esDireccion ? conocido.Direccion?.Localidad?.Trim() : null;
            if (string.Equals(localidad, titulo, StringComparison.OrdinalIgnoreCase)) localidad = null;
            if (esDireccion && TieneNombrePropio(conocido.Nombre, conocido.Direccion))
            {
                localidad = string.IsNullOrWhiteSpace(localidad) ? titulo : Textos.Formatear(textos(ClavesTexto.PuntoAnuncio), titulo, localidad);
                titulo = conocido.Nombre.Trim();
            }
            AbrirPunto(conocido.Posicion, conocido, titulo, tipo, false, localidad);
        }

        // El sitio está en una calle y su nombre no es la calle ni "calle número" (sin contar mayúsculas, tildes ni signos)
        static bool TieneNombrePropio(string nombre, Aplicacion.Direccion d)
        {
            string n = ReglaBusqueda.Normalizar(nombre);
            return d != null && !string.IsNullOrWhiteSpace(d.Calle) && n.Length > 0
                && n != ReglaBusqueda.Normalizar(d.Calle) && n != ReglaBusqueda.Normalizar(d.Calle + " " + d.Numero);
        }

        void AbrirPunto(Coordenada punto, Aplicacion.ResultadoBusqueda conocido, string titulo, string tipo, bool buscando, string localidad)
        {
            Lugar = null;
            RefrescarNegocio();
            puntoFavoritoId = null; puntoCandidato = null;
            DireccionPunto = conocido?.Direccion?.ToString() ?? "";
            Punto = punto;
            Conocido = conocido;
            AddToClassList(ClasePunto);
            Titulo.text = titulo;
            Muestra.style.display = DisplayStyle.None;
            GotaPunto.style.display = DisplayStyle.Flex;
            RepintarGota(); // el tema pudo cambiar con la ficha cerrada
            Tipo.text = tipo;
            Cierre.style.display = DisplayStyle.None;
            explicaciones.Clear();
            VaciarContenido();
            areas.Clear();
            filas.Clear();
            SinPrecio = null;
            ColocarSitio();
            PonerLineaDireccion(buscando, localidad);
            Acciones.Reiniciar(textos(ClavesTexto.FichaIrPunto));
            Contenido.scrollOffset = Vector2.zero;
            RefrescarSitio(); // «Añadir un sitio aquí» (6b): Punto ya está puesto
            Mostrar(true);
        }

        /// <summary>Vuelve a dibujar la gotita (sus colores llegan con el estilo del tema).</summary>
        public void RepintarGota() => GotaPunto.Q("ficha-gota-cuerpo")?.MarkDirtyRepaint();

        /// <summary>
        /// Llega la respuesta de Photon para el punto abierto: con calle, el título pasa a "Calle Ancha, 10" y debajo
        /// va la localidad (si la hay); sin calle o sin dirección (null: fallo o nada cerca) se quedan las coordenadas.
        /// "Buscando la dirección…" desaparece en todos los casos.
        /// </summary>
        public void PonerDireccionPunto(Aplicacion.Direccion direccion)
        {
            if (Punto == null) return;
            DireccionPunto = direccion?.ToString() ?? "";
            // Ya guardado: el título es el nombre del favorito; solo cambia la línea de debajo.
            if (puntoFavoritoId != null) { PonerLineaDireccion(false, DireccionPunto); return; }
            var titulo = TituloDireccion(direccion, textos);
            if (titulo != null) Titulo.text = titulo;
            PonerLineaDireccion(false, titulo != null ? direccion.Localidad : null);
        }

        void PonerLineaDireccion(bool buscando, string localidad)
        {
            BuscandoDireccion = buscando;
            Direccion.text = buscando ? textos(ClavesTexto.PuntoBuscando) : localidad ?? "";
            Direccion.style.display = string.IsNullOrWhiteSpace(Direccion.text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>
        /// Lo que lee TalkBack en el título de un punto libre: el título y, si se ve, la localidad ("Calle Ancha, 10,
        /// Sanlúcar de Barrameda"). "Buscando la dirección…" no se lee.
        /// </summary>
        public string AnuncioTituloPunto()
        {
            if (BuscandoDireccion || string.IsNullOrWhiteSpace(Direccion.text)) return Titulo.text;
            return Textos.Formatear(textos(ClavesTexto.PuntoAnuncio), Titulo.text, Direccion.text);
        }

        static readonly System.Globalization.NumberFormatInfo ComaDecimal =
            new System.Globalization.NumberFormatInfo { NumberDecimalSeparator = ",", NegativeSign = "-" };

        /// <summary>Coordenadas con 4 decimales y coma decimal: "36,7781, -6,3515".</summary>
        public static string TextoCoordenadas(Coordenada c, Func<string, string> textos) =>
            Textos.Formatear(textos(ClavesTexto.PuntoCoordenadas),
                c.Latitud.ToString("0.0000", ComaDecimal), c.Longitud.ToString("0.0000", ComaDecimal));

        /// <summary>"Calle Ancha, 10" (o solo la calle, sin número); null si no hay dirección o no está en una calle.</summary>
        public static string TituloDireccion(Aplicacion.Direccion d, Func<string, string> textos)
        {
            if (d == null || string.IsNullOrWhiteSpace(d.Calle)) return null;
            return string.IsNullOrWhiteSpace(d.Numero)
                ? d.Calle.Trim()
                : Textos.Formatear(textos(ClavesTexto.PuntoCalleNumero), d.Calle.Trim(), d.Numero.Trim());
        }

        /// <summary>
        /// Textos del recorrido de TalkBack en orden (historia 1.8, parte 3), sin el botón de cerrar: título, tipo,
        /// dirección si la hay y, en el orden en que se ven, encabezados de área, la frase de cada concepto seguida
        /// de sus variantes y "Aún no tiene precio". Cambian con cada apertura.
        /// </summary>
        public List<(VisualElement elemento, string texto)> TextosTalkBack()
        {
            // Punto libre (historia 2.5): título (con la localidad) y subtítulo; "Cerrar ficha" lo añade PantallaMapa
            if (Punto != null)
            {
                var punto = new List<(VisualElement, string)> { (Titulo, AnuncioTituloPunto()), (Tipo, Tipo.text) };
                if (AnadirSitioVisible) punto.Add((AnadirSitio, AnadirSitio.Anuncio));
                return punto;
            }
            var r = new List<(VisualElement, string)> { (Titulo, Titulo.text), (Tipo, Tipo.text) };
            if (!string.IsNullOrWhiteSpace(Direccion.text)) // sin dirección, la línea está oculta (Abrir)
                r.Add((Direccion, Direccion.text));
            if (Cierre.style.display != DisplayStyle.None) r.Add((Cierre, Cierre.Texto.text)); // historia 7.2
            if (EstadoNegocio.style.display != DisplayStyle.None) r.Add((EstadoNegocio, EstadoNegocio.Texto.text));
            if (SitioSinConfirmar)
            {
                r.Add((EtiquetaSitio, EtiquetaSitio.Texto.text));
                if (ExplicacionSitio.style.display != DisplayStyle.None) r.Add((ExplicacionSitio, ExplicacionSitio.text));
                if (VotoVisible) { r.Add((BotonSi, BotonSi.text)); r.Add((BotonNo, BotonNo.text)); }
                else if (VotoEstado.style.display != DisplayStyle.None) r.Add((VotoEstado, VotoEstado.text));
            }
            foreach (var hijo in Contenido.Children())
            {
                if (hijo is BloqueOfertas bloque) foreach (var par in bloque.TextosTalkBack) r.Add((par.elemento, par.texto));
                else if (hijo is FilaConcepto fila)
                {
                    r.Add((fila, fila.Anuncio));
                    foreach (var v in fila.Variantes) r.Add((v, v.Anuncio));
                    // Historia 7.2: el chip es un botón (activarlo despliega la explicación, que va después como texto)
                    if (fila.Etiqueta != null) r.Add((fila.Etiqueta, textos(ClavesTexto.RevisionAnuncio)));
                }
                else if (hijo is Label texto && texto != ExplicacionSitio) r.Add((texto, texto.text));
            }
            return r;
        }

        /// <summary>
        /// Desplaza el contenido hasta el elemento si está dentro de él (TalkBack ha puesto el foco en su nodo y
        /// puede quedar fuera de la parte visible). Los de la cabecera no se desplazan.
        /// </summary>
        public void DesplazarHasta(VisualElement elemento)
        {
            if (elemento == null || !Abierta || !Contenido.contentContainer.Contains(elemento)) return;
            Desplazamientos++;
            UltimoDesplazado = elemento;
            if (Contenido.panel != null) Contenido.ScrollTo(elemento); // sin panel (pruebas), ScrollTo falla
        }

        /// <summary>Veces que DesplazarHasta ha desplazado el contenido y último elemento pedido (para las pruebas).</summary>
        internal int Desplazamientos { get; private set; }
        internal VisualElement UltimoDesplazado { get; private set; }

        /// <summary>Fila del concepto con ese id; null si no se muestra.</summary>
        public FilaConcepto Fila(string idConcepto) => filas.Find(f => f.Concepto.Id == idConcepto);

        internal void TocarVelo(EventBase evento)
        {
            if (ToqueFuera == null) { Cerrar(); return; }
            if (evento is IPointerEvent puntero) ToqueFuera.Invoke(puntero.position);
            else if (evento is IMouseEvent raton) ToqueFuera.Invoke(raton.mousePosition);
            else Cerrar();
        }

        /// <summary>Sin posición de toque, conserva el cierre de la ficha.</summary>
        public void TocarFuera() => Cerrar();

        void Cerrar() => alCerrar?.Invoke();

        /// <summary>Enseña u oculta la fila de modos e Ir (historia 2.6): sin servicio de rutas, la fila queda vacía.</summary>
        public void MostrarAcciones(bool visible) => Acciones.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>
        /// La tapa (o la destapa) la hoja «Cómo llegar», que se abre encima: no se ve ni se toca, pero sigue abierta con
        /// sus datos para cuando se cierre la hoja.
        /// </summary>
        public void Tapar(bool tapada) => style.display = Abierta && !tapada ? DisplayStyle.Flex : DisplayStyle.None;

        public void Mostrar(bool abierta)
        {
            RefrescarFavorito();
            RefrescarAviso();
            Abierta = abierta;
            RefrescarAvisame();
            RefrescarPlan();
            style.display = abierta ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Alto (dp) de la barra de gestos bajo la hoja; lo pone PantallaMapa con Screen.safeArea.</summary>
        public void PonerMargenInferior(float dp) => HuecoInferior.style.height = Mathf.Max(0f, dp);

        public static string ClavePlantilla(Plantilla p) => p switch
        {
            Plantilla.Hosteleria => ClavesTexto.PlantillaHosteleria,
            Plantilla.Ocio => ClavesTexto.PlantillaOcio,
            _ => ClavesTexto.PlantillaServicio,
        };

        public static string ClaseMuestra(Plantilla p) => p switch
        {
            Plantilla.Hosteleria => "ficha__muestra--hosteleria",
            Plantilla.Ocio => "ficha__muestra--ocio",
            _ => "ficha__muestra--servicio",
        };

        static VisualElement Nuevo(string nombre, string clase)
        {
            var e = new VisualElement { name = nombre, pickingMode = PickingMode.Ignore };
            e.AddToClassList(clase);
            return e;
        }

        static Label Texto(string nombre, string clase, string tipografia)
        {
            var l = new Label { name = nombre, pickingMode = PickingMode.Ignore };
            l.AddToClassList(clase);
            l.AddToClassList(tipografia);
            return l;
        }
    }
}
