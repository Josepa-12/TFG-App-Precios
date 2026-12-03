using System;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Lo que la tarjeta enseña de una parada y no está en el plan: lo pone PantallaMapa con los lugares.</summary>
    public sealed class DatosParada
    {
        public string Nombre = "";
        /// <summary>«Bar · desde 1,80 €» o «Punto del mapa · sin precio».</summary>
        public string Detalle = "";
        /// <summary>El lugar ya no existe: se muestra tachada y solo se puede quitar.</summary>
        public bool Huerfana;
        /// <summary>Conceptos del lugar con su precio ya formateado (vacío si no hay).</summary>
        public IReadOnlyList<(string id, string nombre, string precio)> Conceptos = Array.Empty<(string, string, string)>();
    }

    /// <summary>Una fila de la tarjeta: lo que PantallaMapa declara para TalkBack y lo que miran las pruebas.</summary>
    public sealed class FilaParadaPlan
    {
        public int Indice;
        public Parada Parada;
        public DatosParada Datos;
        public bool Abierta;
        public VisualElement Raiz, Linea, Asa;
        public Label Numero, Nombre, Detalle;
        /// <summary>Coste de la parada a la derecha (historia 9.2): importe y nota («×4», «por grupo»).</summary>
        public Label Coste, CosteNota;
        /// <summary>Desglose de cada concepto usado, en la fila abierta.</summary>
        public List<Label> Desgloses = new List<Label>();
        public Button Subir, Bajar, Quitar, QuitarLinea;
        public TextField Campo;
        public Label Contador, TituloUsar;
        /// <summary>Estado en el recorrido (9.3): Pendiente sin recorrido.</summary>
        public EstadoParada Estado;
        /// <summary>«Hecha», «Ahora» o «Saltada» (null si no hay).</summary>
        public Label Etiqueta;
        public List<(string id, string nombre, Button boton)> Casillas = new List<(string, string, Button)>();
        public string Anuncio;
    }

    /// <summary>
    /// «Tu plan» (historia 9.1, UX-DR13; maqueta: filas opción B): hoja con el selector de personas (− / +, 48 dp) y las paradas
    /// en filas compactas (número, nombre, detalle y asa que arrastra). Solo la fila tocada se abre, con «¿Qué usarás?» (casillas
    /// sin marcar al añadir) o, en un punto, el campo del nombre (40 con contador), y con Subir, Bajar y Quitar. Una parada
    /// huérfana va tachada con «Lugar no disponible» y su «Quitar» en la línea. «Vaciar plan» pide confirmación. Esta clase no
    /// toca el servicio: lanza los eventos y PantallaMapa (PantallaMapaPlan) llama a ServicioPlan y la repinta con Poner.
    /// </summary>
    public sealed class TarjetaPlan : VisualElement
    {
        public const string ClaseAbierta = "plan-parada--abierta";
        public const string ClaseHuerfana = "plan-parada--huerfana";
        public const string ClasePunto = "plan-parada--punto";
        public const string ClaseArrastrando = "plan-parada--arrastrando";
        public const string ClaseMarcada = "plan-casilla--marcada";
        public const string ClaseHecha = "plan-parada--hecha";
        public const string ClaseAhora = "plan-parada--ahora";
        public const string ClaseSaltada = "plan-parada--saltada";

        readonly Func<string, string> textos;
        readonly Action cerrar;
        readonly List<FilaParadaPlan> filas = new List<FilaParadaPlan>();
        readonly VisualElement contenedorFilas;
        readonly VisualElement confirmar;

        public Label Titulo { get; }
        public Label Ayuda { get; }
        public Label Vacio { get; }
        public Label RotuloPersonas { get; }
        public Label Personas { get; }
        public Button Menos { get; }
        public Button Mas { get; }
        /// <summary>Caja del total («Gasto estimado», importe y «para N personas»), historia 9.2.</summary>
        public VisualElement CajaTotal { get; }
        public Label TotalTitulo { get; }
        public Label TotalPara { get; }
        public Label TotalImporte { get; }
        public VisualElement ContenedorAvisos { get; }
        /// <summary>Textos de los avisos que se ven debajo del total.</summary>
        public IReadOnlyList<Label> Avisos => avisos;
        readonly List<Label> avisos = new List<Label>();
        /// <summary>Recorrido del plan (9.3): lo que pinta la tarjeta; null si quien la usa no lo tiene.</summary>
        public RecorridoPlan Recorrido { get; private set; }
        /// <summary>Sin conexión: avisa de que la ruta será aproximada.</summary>
        public bool SinConexion { get; private set; }
        /// <summary>Nombre de la parada que toca ahora (vacío si no hay recorrido).</summary>
        public string SiguienteNombre { get; private set; } = "";
        /// <summary>Hay servicio de rutas: sin él no hay modo de viaje ni botones de ruta.</summary>
        public bool PuedeNavegar { get; private set; }
        public VisualElement CajaConexion { get; }
        public Label AvisoConexion { get; }
        public VisualElement CajaModo { get; }
        public Label RotuloModo { get; }
        public BotonModo ModoCoche { get; }
        public BotonModo ModoAPie { get; }
        public Label Siguiente { get; }
        public Button Empezar { get; }
        public Button Continuar { get; }
        public Button Saltar { get; }
        public Button Terminar { get; }
        public Button Vaciar { get; }
        public Label PreguntaVaciar { get; }
        public Button VaciarSi { get; }
        public Button VaciarNo { get; }
        public BotonRedondo Cerrar { get; }
        public ScrollView Lista { get; }
        public IReadOnlyList<FilaParadaPlan> Filas => filas;

        public Plan Plan { get; private set; } = Plan.Vacio;
        /// <summary>Gasto estimado que se pinta (historia 9.2); null si quien la usa no lo calcula.</summary>
        public GastoPlan Gasto { get; private set; }
        /// <summary>Id de la parada abierta (la tocada); null si todas están cerradas.</summary>
        public string Abierta { get; private set; }
        public bool ConfirmandoVaciar { get; private set; }
        public int Arrastrando { get; private set; } = -1;

        public event Action<int> PedirPersonas;
        public event Action<int> PedirSubir, PedirBajar, PedirQuitar;
        public event Action<int, int> PedirMover;
        public event Action<int, string> PedirConcepto;
        public event Action<int, string> PedirRenombrar;
        public event Action PedirVaciar;
        public event Action PedirEmpezar, PedirContinuar, PedirSaltar, PedirTerminar;
        public event Action<ModoViaje> PedirModo;
        /// <summary>Se ha repintado o ha cambiado lo abierto (TalkBack vuelve a declarar los controles).</summary>
        public event Action Cambiado;

        Func<Parada, DatosParada> datos = _ => new DatosParada();
        Plan pendiente; // un Poner que llegó arrastrando
        GastoPlan gastoPendiente;

        public TarjetaPlan(Action cerrar, Func<string, string> textos = null)
        {
            this.cerrar = cerrar;
            this.textos = textos ?? (c => Textos.T(c));
            name = "tarjeta-plan";
            AddToClassList("preguntas-velo");
            RegisterCallback<ClickEvent>(e => { if (e.target == this) cerrar?.Invoke(); });
            var hoja = new VisualElement { name = "plan-hoja" };
            hoja.AddToClassList("preguntas-hoja"); hoja.AddToClassList("plan-hoja");
            Add(hoja);
            var cabecera = new VisualElement(); cabecera.AddToClassList("preguntas-cabecera"); hoja.Add(cabecera);
            Titulo = HojaPregunta.Texto(this.textos(ClavesTexto.PlanTitulo), "t-title"); cabecera.Add(Titulo);
            Cerrar = new BotonRedondo(Icono.Cerrar, () => cerrar?.Invoke()) { name = "plan-cerrar" }; cabecera.Add(Cerrar);
            Lista = new ScrollView { name = "plan-lista" }; Lista.AddToClassList("preguntas-lista"); hoja.Add(Lista);
            Ayuda = HojaPregunta.Texto(this.textos(ClavesTexto.PlanAyuda), "t-body"); Lista.Add(Ayuda);

            var personas = new VisualElement { name = "plan-personas" }; personas.AddToClassList("plan-personas"); Lista.Add(personas);
            RotuloPersonas = HojaPregunta.Texto(this.textos(ClavesTexto.PlanPersonas), "t-label"); personas.Add(RotuloPersonas);
            var selector = new VisualElement(); selector.AddToClassList("plan-selector"); personas.Add(selector);
            Menos = Paso("plan-menos", GlifoPlan.Menos, () => PedirPersonas?.Invoke(Plan.Personas - 1)); selector.Add(Menos);
            Personas = HojaPregunta.Texto("1", "t-label"); Personas.name = "plan-personas-valor"; Personas.AddToClassList("plan-selector__valor"); selector.Add(Personas);
            Mas = Paso("plan-mas", GlifoPlan.Mas, () => PedirPersonas?.Invoke(Plan.Personas + 1)); selector.Add(Mas);

            Vacio = HojaPregunta.Texto(this.textos(ClavesTexto.PlanVacio), "t-body"); Vacio.AddToClassList("plan-vacio"); Lista.Add(Vacio);
            contenedorFilas = new VisualElement { name = "plan-filas" }; contenedorFilas.AddToClassList("plan-filas"); Lista.Add(contenedorFilas);

            // Gasto estimado (9.2): caja amarilla con el total, tras la lista y antes de «Vaciar plan», y los avisos debajo
            CajaTotal = new VisualElement { name = "plan-total" }; CajaTotal.AddToClassList("plan-total"); Lista.Add(CajaTotal);
            var izquierda = new VisualElement(); izquierda.AddToClassList("plan-total__texto"); CajaTotal.Add(izquierda);
            TotalTitulo = HojaPregunta.Texto(this.textos(ClavesTexto.PlanGastoTitulo), "t-label"); TotalTitulo.AddToClassList("plan-total__titulo"); izquierda.Add(TotalTitulo);
            TotalPara = HojaPregunta.Texto("", "t-caption"); TotalPara.AddToClassList("plan-total__para"); izquierda.Add(TotalPara);
            TotalImporte = HojaPregunta.Texto("", "t-title"); TotalImporte.name = "plan-total-importe"; TotalImporte.AddToClassList("plan-total__importe"); CajaTotal.Add(TotalImporte);
            // Con la letra muy grande el importe no cabe junto al título: la caja se apila (título arriba, importe debajo)
            CajaTotal.RegisterCallback<GeometryChangedEvent>(_ => CajaTotal.EnableInClassList("plan-total--apilada", EscalaFuente.Sistema >= 1.3f));
            RegisterCallback<GeometryChangedEvent>(_ => AjustarEscala());
            ContenedorAvisos = new VisualElement { name = "plan-avisos" }; ContenedorAvisos.AddToClassList("plan-avisos"); Lista.Add(ContenedorAvisos);

            // Recorrido (9.3): aviso sin conexión, modo de viaje, siguiente parada y los botones de ruta
            CajaConexion = new VisualElement { name = "plan-conexion" }; CajaConexion.AddToClassList("plan-conexion"); Lista.Add(CajaConexion);
            var iconoConexion = new IconoPlan(GlifoPlan.Info); iconoConexion.AddToClassList("plan-conexion__icono"); CajaConexion.Add(iconoConexion);
            AvisoConexion = HojaPregunta.Texto(this.textos(ClavesTexto.PlanSinConexionAviso), "t-caption"); AvisoConexion.AddToClassList("plan-conexion__texto"); CajaConexion.Add(AvisoConexion);
            CajaModo = new VisualElement { name = "plan-modo" }; CajaModo.AddToClassList("plan-modo"); Lista.Add(CajaModo);
            RotuloModo = HojaPregunta.Texto(this.textos(ClavesTexto.PlanModoViaje), "t-caption"); RotuloModo.AddToClassList("plan-modo__rotulo"); CajaModo.Add(RotuloModo);
            var modos = new VisualElement(); modos.AddToClassList("plan-modo__botones"); CajaModo.Add(modos);
            ModoCoche = new BotonModo(ModoViaje.Coche, this.textos(ClavesTexto.FichaModoCoche), () => PedirModo?.Invoke(ModoViaje.Coche)) { name = "plan-modo-coche" };
            ModoAPie = new BotonModo(ModoViaje.APie, this.textos(ClavesTexto.FichaModoPie), () => PedirModo?.Invoke(ModoViaje.APie)) { name = "plan-modo-pie" };
            foreach (var m in new[] { ModoCoche, ModoAPie }) { m.Tiempo.style.display = DisplayStyle.None; m.AddToClassList("plan-modo__boton"); modos.Add(m); }
            Siguiente = HojaPregunta.Texto("", "t-label"); Siguiente.name = "plan-siguiente"; Siguiente.AddToClassList("plan-siguiente"); Lista.Add(Siguiente);
            Empezar = Principal("plan-empezar", ClavesTexto.PlanEmpezar, () => PedirEmpezar?.Invoke());
            Continuar = Principal("plan-continuar", ClavesTexto.PlanContinuar, () => PedirContinuar?.Invoke());
            Saltar = Secundario("plan-saltar", ClavesTexto.PlanSaltar, () => PedirSaltar?.Invoke());
            Terminar = Secundario("plan-terminar", ClavesTexto.PlanTerminar, () => PedirTerminar?.Invoke());
            Terminar.AddToClassList("plan-boton-ruta--fantasma");

            Vaciar = new Button(PreguntarVaciar) { name = "plan-vaciar", text = this.textos(ClavesTexto.PlanVaciar) };
            Vaciar.AddToClassList("plan-vaciar"); Vaciar.AddToClassList("t-label");
            Lista.Add(Vaciar);
            confirmar = new VisualElement { name = "plan-vaciar-confirmar" }; confirmar.AddToClassList("plan-confirmar"); Lista.Add(confirmar);
            PreguntaVaciar = HojaPregunta.Texto(this.textos(ClavesTexto.PlanVaciarPregunta), "t-label"); confirmar.Add(PreguntaVaciar);
            var botones = new VisualElement(); botones.AddToClassList("plan-confirmar__botones"); confirmar.Add(botones);
            VaciarNo = new Button(NoVaciar) { name = "plan-vaciar-no", text = this.textos(ClavesTexto.PlanVaciarNo) };
            VaciarNo.AddToClassList("plan-boton"); VaciarNo.AddToClassList("t-label"); botones.Add(VaciarNo);
            VaciarSi = new Button(SiVaciar) { name = "plan-vaciar-si", text = this.textos(ClavesTexto.PlanVaciarSi) };
            VaciarSi.AddToClassList("plan-boton"); VaciarSi.AddToClassList("plan-boton--peligro"); VaciarSi.AddToClassList("t-label"); botones.Add(VaciarSi);

            // El teclado tapa la hoja: se sube con su alto (como DialogoNombre)
            schedule.Execute(() =>
            {
                float escala = panel == null || Screen.height == 0 ? 1f : panel.visualTree.worldBound.height / Screen.height;
                style.paddingBottom = TecladoAndroid.Alto * escala;
            }).Every(200);
            Actualizar();
        }

        Button Principal(string nombre, string clave, Action alPulsar)
        {
            var b = new Button(alPulsar) { name = nombre, text = textos(clave) };
            b.AddToClassList("plan-boton-ruta"); b.AddToClassList("plan-boton-ruta--principal"); b.AddToClassList("t-label");
            Lista.Add(b);
            return b;
        }

        Button Secundario(string nombre, string clave, Action alPulsar)
        {
            var b = new Button(alPulsar) { name = nombre, text = textos(clave) };
            b.AddToClassList("plan-boton-ruta"); b.AddToClassList("t-label");
            Lista.Add(b);
            return b;
        }

        /// <summary>
        /// Recorrido del plan (9.3): lo que cambia la tarjeta (filas con su estado, «Empezar ruta» o «Continuar plan», «Saltar» y
        /// «Terminar el plan»). Se pone antes de <see cref="Poner"/>; no repinta por sí solo.
        /// </summary>
        public void PonerRecorrido(RecorridoPlan recorrido, bool sinConexion, string siguienteNombre, bool puedeNavegar)
        {
            Recorrido = recorrido;
            SinConexion = sinConexion;
            SiguienteNombre = siguienteNombre ?? "";
            PuedeNavegar = puedeNavegar;
        }

        /// <summary>Hay un recorrido en marcha.</summary>
        public bool EnRecorrido => Recorrido != null && Recorrido.Activo;

        Button Paso(string nombre, GlifoPlan glifo, Action alPulsar)
        {
            var b = new Button(alPulsar) { name = nombre };
            b.AddToClassList("plan-paso");
            var icono = new IconoPlan(glifo); icono.AddToClassList("plan-paso__icono"); b.Add(icono);
            return b;
        }

        /// <summary>«Vaciar plan»: pide confirmación.</summary>
        public void PreguntarVaciar() { ConfirmandoVaciar = true; Actualizar(); }
        /// <summary>«Cancelar» de la confirmación.</summary>
        public void NoVaciar() { ConfirmandoVaciar = false; Actualizar(); }
        /// <summary>«Vaciar» de la confirmación.</summary>
        public void SiVaciar() { ConfirmandoVaciar = false; PedirVaciar?.Invoke(); }

        // ───────────────────────── Pintar ─────────────────────────

        /// <summary>Pinta el plan con los datos de cada parada; sin cambiar lo abierto (salvo que la parada ya no esté).</summary>
        public void Poner(Plan plan, Func<Parada, DatosParada> datos, GastoPlan gasto = null)
        {
            if (datos != null) this.datos = datos;
            if (Arrastrando >= 0) { pendiente = plan ?? Plan.Vacio; gastoPendiente = gasto; return; } // se aplica al soltar
            Plan = plan ?? Plan.Vacio;
            Gasto = gasto != null && gasto.Paradas.Count == Plan.Cuenta ? gasto : null;
            if (Abierta != null && !Plan.Paradas.Any(p => p.Id == Abierta)) Abierta = null;
            if (Plan.Cuenta == 0) ConfirmandoVaciar = false;
            Actualizar();
        }

        // La letra grande de las filas (coste y etiqueta debajo del nombre): si la escala cambia con la tarjeta abierta, se rehacen
        bool filasGrandes;

        /// <summary>Rehace las filas si la escala de letra cruzó el umbral desde que se pintaron (se llama al cambiar la geometría).</summary>
        public void AjustarEscala()
        {
            if (Arrastrando >= 0 || filasGrandes == (EscalaFuente.Sistema >= 1.3f)) return;
            Actualizar();
            EscalaFuente.Aplicar(this, EscalaFuente.Sistema);
        }

        void Actualizar()
        {
            Personas.text = Plan.Personas.ToString();
            Menos.SetEnabled(Plan.Personas > ParametrosNegocio.PlanPersonasMinimo);
            Mas.SetEnabled(Plan.Personas < ParametrosNegocio.PlanPersonasMaximo);
            Vacio.style.display = Plan.Cuenta == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            Vaciar.style.display = Plan.Cuenta > 0 && !ConfirmandoVaciar ? DisplayStyle.Flex : DisplayStyle.None;
            confirmar.style.display = Plan.Cuenta > 0 && ConfirmandoVaciar ? DisplayStyle.Flex : DisplayStyle.None;
            contenedorFilas.Clear();
            filas.Clear();
            filasGrandes = EscalaFuente.Sistema >= 1.3f;
            for (int i = 0; i < Plan.Cuenta; i++) filas.Add(CrearFila(i, Plan.Paradas[i]));
            foreach (var f in filas) contenedorFilas.Add(f.Raiz);
            PintarTotal();
            PintarRecorrido();
            Cambiado?.Invoke();
        }

        void PintarRecorrido()
        {
            bool hay = Plan.Cuenta > 0;
            bool activo = hay && EnRecorrido;
            Mostrar(CajaConexion, hay && SinConexion && PuedeNavegar);
            Mostrar(CajaModo, hay && PuedeNavegar && !activo);
            var modo = Recorrido?.Modo ?? ModoViaje.Coche;
            ModoCoche.Elegido = modo == ModoViaje.Coche;
            ModoAPie.Elegido = modo == ModoViaje.APie;
            Mostrar(Siguiente, activo && SiguienteNombre.Length > 0);
            Siguiente.text = Textos.Formatear(textos(ClavesTexto.PlanSiguiente), SiguienteNombre);
            Mostrar(Empezar, hay && PuedeNavegar && !activo);
            Mostrar(Continuar, activo && PuedeNavegar);
            Continuar.text = textos(ClavesTexto.PlanContinuar);
            Mostrar(Saltar, activo && Recorrido.HayMasPendientes);
            Mostrar(Terminar, activo);
        }

        static void Mostrar(VisualElement e, bool ver) => e.style.display = ver ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Total que se ve (para el guardado local y TalkBack); null si no hay precio que sumar.</summary>
        public TotalPlan? TotalMostrado => Gasto != null && Gasto.HayPrecio ? Gasto.Total : (TotalPlan?)null;

        void PintarTotal()
        {
            var total = TotalMostrado;
            CajaTotal.style.display = total.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (total.HasValue)
            {
                TotalImporte.text = FormatoGasto.Total(total.Value, textos);
                TotalPara.text = FormatoGasto.Para(Plan.Personas, textos);
            }
            ContenedorAvisos.Clear();
            avisos.Clear();
            if (Gasto == null || Plan.Cuenta == 0) { ContenedorAvisos.style.display = DisplayStyle.None; return; }
            foreach (var texto in FormatoGasto.Avisos(Gasto.Total, textos))
            {
                var linea = new VisualElement(); linea.AddToClassList("plan-aviso");
                var icono = new IconoPlan(GlifoPlan.Info); icono.AddToClassList("plan-aviso__icono"); linea.Add(icono);
                var t = HojaPregunta.Texto(texto, "t-caption"); t.AddToClassList("plan-aviso__texto"); linea.Add(t);
                ContenedorAvisos.Add(linea);
                avisos.Add(t);
            }
            ContenedorAvisos.style.display = avisos.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        FilaParadaPlan CrearFila(int i, Parada parada)
        {
            var d = datos(parada) ?? new DatosParada();
            var f = new FilaParadaPlan { Indice = i, Parada = parada, Datos = d, Abierta = !d.Huerfana && parada.Id == Abierta };
            f.Estado = Recorrido != null && Recorrido.Activo ? Recorrido.EstadoDe(parada.Id) : EstadoParada.Pendiente;
            var raiz = f.Raiz = new VisualElement { name = "plan-parada-" + (i + 1) };
            raiz.AddToClassList("plan-parada");
            raiz.EnableInClassList(ClaseAbierta, f.Abierta);
            raiz.EnableInClassList(ClaseHuerfana, d.Huerfana);
            raiz.EnableInClassList(ClasePunto, parada.EsPunto);
            raiz.EnableInClassList(ClaseHecha, f.Estado == EstadoParada.Hecha);
            raiz.EnableInClassList(ClaseAhora, f.Estado == EstadoParada.Ahora);
            raiz.EnableInClassList(ClaseSaltada, f.Estado == EstadoParada.Saltada);
            var gastoParada = Gasto != null && i < Gasto.Paradas.Count ? Gasto.Paradas[i] : null;
            f.Anuncio = d.Huerfana
                ? Textos.Formatear(textos(ClavesTexto.PlanParadaHuerfana), i + 1, Plan.Cuenta)
                : gastoParada != null
                    ? Textos.Formatear(textos(ClavesTexto.PlanParadaAnuncioCoste), i + 1, Plan.Cuenta, d.Nombre, FormatoGasto.Hablado(gastoParada, textos))
                    : Textos.Formatear(textos(ClavesTexto.PlanParadaAnuncio), i + 1, Plan.Cuenta, d.Nombre);
            if (!d.Huerfana && f.Estado != EstadoParada.Pendiente)
                f.Anuncio = Textos.Formatear(textos(f.Estado == EstadoParada.Hecha ? ClavesTexto.PlanAnuncioHecha
                    : f.Estado == EstadoParada.Ahora ? ClavesTexto.PlanAnuncioAhora : ClavesTexto.PlanAnuncioSaltada), f.Anuncio);

            var linea = f.Linea = new VisualElement { name = "plan-linea-" + (i + 1) };
            linea.AddToClassList("plan-parada__linea");
            // Un toque en la línea abre o cierra la fila; el asa tiene su propio gesto
            linea.RegisterCallback<ClickEvent>(e => { if (f.Asa == null || !f.Asa.worldBound.Contains(e.position)) Alternar(parada.Id); });
            raiz.Add(linea);
            f.Numero = HojaPregunta.Texto((i + 1).ToString(), "t-caption");
            f.Numero.AddToClassList("plan-parada__numero"); f.Numero.AddToClassList(EscalaFuente.ClaseFija);
            f.Numero.pickingMode = PickingMode.Ignore;
            if (f.Estado == EstadoParada.Hecha)
            {
                f.Numero.text = "";
                var marca = new IconoPlan(GlifoPlan.Check); marca.AddToClassList("plan-parada__marca"); f.Numero.Add(marca);
            }
            linea.Add(f.Numero);
            var info = new VisualElement { pickingMode = PickingMode.Ignore }; info.AddToClassList("plan-parada__info"); linea.Add(info);
            f.Nombre = HojaPregunta.Texto(d.Nombre, "t-label"); f.Nombre.AddToClassList("plan-parada__nombre"); f.Nombre.pickingMode = PickingMode.Ignore; info.Add(f.Nombre);
            f.Detalle = HojaPregunta.Texto(d.Detalle, "t-caption"); f.Detalle.AddToClassList("plan-parada__detalle"); f.Detalle.pickingMode = PickingMode.Ignore;
            f.Detalle.style.display = string.IsNullOrEmpty(d.Detalle) ? DisplayStyle.None : DisplayStyle.Flex;
            info.Add(f.Detalle);

            if (d.Huerfana)
            {
                f.QuitarLinea = new Button(() => PedirQuitar?.Invoke(f.Indice)) { name = "plan-quitar-linea-" + (i + 1), text = textos(ClavesTexto.PlanQuitar) };
                f.QuitarLinea.AddToClassList("plan-quitar-linea"); f.QuitarLinea.AddToClassList("t-label");
                linea.Add(f.QuitarLinea);
                return f;
            }

            if (gastoParada != null)
            {
                var (importe, nota) = FormatoGasto.Coste(gastoParada, textos);
                var coste = new VisualElement { name = "plan-coste-" + (i + 1), pickingMode = PickingMode.Ignore }; coste.AddToClassList("plan-parada__coste");
                f.Coste = HojaPregunta.Texto(importe, "t-label"); f.Coste.AddToClassList("plan-parada__importe"); f.Coste.pickingMode = PickingMode.Ignore;
                f.Coste.EnableInClassList("plan-parada__importe--sin", !gastoParada.TienePrecio);
                coste.Add(f.Coste);
                if (nota.Length > 0)
                {
                    f.CosteNota = HojaPregunta.Texto(nota, "t-caption"); f.CosteNota.AddToClassList("plan-parada__nota"); f.CosteNota.pickingMode = PickingMode.Ignore;
                    coste.Add(f.CosteNota);
                }
                // Con la letra muy grande no cabe junto al nombre: pasa debajo, en la columna de texto
                bool debajo = filasGrandes;
                coste.EnableInClassList("plan-parada__coste--debajo", debajo);
                if (debajo) info.Add(coste); else linea.Add(coste);
            }

            if (f.Estado != EstadoParada.Pendiente)
            {
                f.Etiqueta = HojaPregunta.Texto(textos(f.Estado == EstadoParada.Hecha ? ClavesTexto.PlanEtiquetaHecha
                    : f.Estado == EstadoParada.Ahora ? ClavesTexto.PlanEtiquetaAhora : ClavesTexto.PlanEtiquetaSaltada), "t-caption");
                f.Etiqueta.AddToClassList("plan-parada__etiqueta"); f.Etiqueta.pickingMode = PickingMode.Ignore;
                f.Etiqueta.EnableInClassList("plan-parada__etiqueta--ahora", f.Estado == EstadoParada.Ahora);
                if (filasGrandes) { f.Etiqueta.AddToClassList("plan-parada__etiqueta--debajo"); info.Add(f.Etiqueta); }
                else linea.Add(f.Etiqueta);
            }

            var asa = f.Asa = new VisualElement { name = "plan-asa-" + (i + 1) };
            asa.AddToClassList("plan-parada__asa");
            var icono = new IconoPlan(GlifoPlan.Asa); icono.AddToClassList("plan-parada__asa-icono"); asa.Add(icono);
            asa.RegisterCallback<PointerDownEvent>(e => EmpezarArrastre(f, e));
            asa.RegisterCallback<PointerMoveEvent>(e => { if (Arrastrando == f.Indice && asa.HasPointerCapture(e.pointerId)) MoverArrastre(e.position.y - inicioY); });
            asa.RegisterCallback<PointerUpEvent>(e => { if (Arrastrando == f.Indice) { asa.ReleasePointer(e.pointerId); TerminarArrastre(); } });
            asa.RegisterCallback<PointerCancelEvent>(e => { if (Arrastrando == f.Indice) CancelarArrastre(); });
            linea.Add(asa);

            if (f.Abierta)
            {
                var cuerpo = new VisualElement(); cuerpo.AddToClassList("plan-parada__cuerpo"); raiz.Add(cuerpo);
                if (parada.EsPunto) CampoNombre(f, cuerpo);
                else Conceptos(f, cuerpo);
            }
            // Con lector de pantalla las acciones de la parada están en todas las filas (no hay arrastre ni hace falta abrirla)
            if (f.Abierta || (OperacionesSiempre?.Invoke() ?? false))
            {
                var ops = new VisualElement { name = "plan-ops-" + (i + 1) }; ops.AddToClassList("plan-ops"); raiz.Add(ops);
                f.Subir = Operacion("plan-subir-" + (i + 1), GlifoPlan.Arriba, ClavesTexto.PlanSubir, i > 0, () => PedirSubir?.Invoke(f.Indice), ops);
                f.Bajar = Operacion("plan-bajar-" + (i + 1), GlifoPlan.Abajo, ClavesTexto.PlanBajar, i < Plan.Cuenta - 1, () => PedirBajar?.Invoke(f.Indice), ops);
                f.Quitar = Operacion("plan-quitar-" + (i + 1), GlifoPlan.Quitar, ClavesTexto.PlanQuitar, true, () => PedirQuitar?.Invoke(f.Indice), ops);
                f.Quitar.AddToClassList("plan-op--quitar");
            }
            return f;
        }

        /// <summary>Los botones de ruta, también para TalkBack y las pruebas.</summary>
        public void PulsarEmpezar() => PedirEmpezar?.Invoke();
        public void PulsarContinuar() => PedirContinuar?.Invoke();
        public void PulsarSaltar() => PedirSaltar?.Invoke();
        public void PulsarTerminar() => PedirTerminar?.Invoke();

        /// <summary>Si devuelve true, Subir/Bajar/Quitar salen en todas las filas (lector de pantalla activo).</summary>
        public Func<bool> OperacionesSiempre { get; set; }

        Button Operacion(string nombre, GlifoPlan glifo, string clave, bool activa, Action alPulsar, VisualElement padre)
        {
            var b = new Button(alPulsar) { name = nombre };
            b.AddToClassList("plan-op");
            var icono = new IconoPlan(glifo); icono.AddToClassList("plan-op__icono"); b.Add(icono);
            var t = HojaPregunta.Texto(textos(clave), "t-label"); t.pickingMode = PickingMode.Ignore; b.Add(t);
            b.SetEnabled(activa);
            padre.Add(b);
            return b;
        }

        void CampoNombre(FilaParadaPlan f, VisualElement cuerpo)
        {
            var caja = new VisualElement(); caja.AddToClassList("plan-nombre"); cuerpo.Add(caja);
            f.Campo = new TextField { name = "plan-nombre-" + (f.Indice + 1), maxLength = ParametrosNegocio.PlanNombreMaximo, value = f.Parada.Nombre };
            f.Campo.AddToClassList("plan-nombre__campo"); f.Campo.AddToClassList("t-body");
            caja.Add(f.Campo);
            var lapiz = new IconoPlan(GlifoPlan.Lapiz); lapiz.AddToClassList("plan-nombre__lapiz"); caja.Add(lapiz);
            f.Contador = HojaPregunta.Texto("", "t-caption"); f.Contador.AddToClassList("plan-nombre__contador");
            void Contar() => f.Contador.text = Textos.Formatear(textos(ClavesTexto.FavoritosNombreContador), f.Campo.value.Length);
            Contar();
            f.Campo.RegisterValueChangedCallback(_ =>
            {
                if (f.Campo.value.Length > ParametrosNegocio.PlanNombreMaximo) f.Campo.SetValueWithoutNotify(f.Campo.value.Substring(0, ParametrosNegocio.PlanNombreMaximo));
                Contar();
            });
            f.Campo.RegisterCallback<FocusInEvent>(_ => { TecladoAndroid.PasarToques(true); Lista.ScrollTo(caja); }, TrickleDown.TrickleDown);
            f.Campo.RegisterCallback<FocusOutEvent>(_ => { TecladoAndroid.PasarToques(false); Confirmar(f); }, TrickleDown.TrickleDown);
            f.Campo.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { Confirmar(f); f.Campo.Blur(); } });
            caja.Add(f.Contador);
        }

        /// <summary>Guarda el nombre escrito si vale (1–40 sin contar espacios de los lados) y cambia; si no, vuelve al de antes.</summary>
        public void Confirmar(FilaParadaPlan f)
        {
            if (f?.Campo == null) return;
            string nuevo = f.Campo.value ?? "";
            if (!ReglaPlan.NombreValido(nuevo)) { f.Campo.SetValueWithoutNotify(f.Parada.Nombre); f.Contador.text = Textos.Formatear(textos(ClavesTexto.FavoritosNombreContador), f.Parada.Nombre.Length); return; }
            if (nuevo.Trim() != f.Parada.Nombre) PedirRenombrar?.Invoke(f.Indice, nuevo.Trim());
        }

        /// <summary>Escribe ese nombre en el campo de la parada abierta (las pruebas) y lo confirma.</summary>
        public void Renombrar(int indice, string nombre)
        {
            var f = Fila(indice);
            if (f?.Campo == null) return;
            f.Campo.value = nombre;
            Confirmar(f);
        }

        void Conceptos(FilaParadaPlan f, VisualElement cuerpo)
        {
            var caja = new VisualElement { name = "plan-usar-" + (f.Indice + 1) }; caja.AddToClassList("plan-usar"); cuerpo.Add(caja);
            f.TituloUsar = HojaPregunta.Texto(textos(ClavesTexto.PlanQueUsaras), "t-caption"); f.TituloUsar.AddToClassList("plan-usar__titulo"); caja.Add(f.TituloUsar);
            if (f.Datos.Conceptos.Count == 0)
            {
                var vacio = HojaPregunta.Texto(textos(ClavesTexto.PlanSinConceptos), "t-body"); vacio.AddToClassList("plan-usar__vacio"); caja.Add(vacio);
                return;
            }
            foreach (var c in f.Datos.Conceptos)
            {
                var id = c.id;
                bool marcada = f.Parada.Conceptos.Contains(id);
                var b = new Button(() => PedirConcepto?.Invoke(f.Indice, id)) { name = "plan-casilla-" + (f.Indice + 1) + "-" + id };
                b.AddToClassList("plan-casilla");
                b.EnableInClassList(ClaseMarcada, marcada);
                var cuadro = new VisualElement { pickingMode = PickingMode.Ignore }; cuadro.AddToClassList("plan-casilla__cuadro");
                var marca = new IconoPlan(GlifoPlan.Check); marca.AddToClassList("plan-casilla__marca"); cuadro.Add(marca); b.Add(cuadro);
                string texto = string.IsNullOrEmpty(c.precio) ? c.nombre : c.nombre + " · " + c.precio;
                var t = HojaPregunta.Texto(texto, "t-label"); t.pickingMode = PickingMode.Ignore; t.AddToClassList("plan-casilla__texto"); b.Add(t);
                caja.Add(b);
                f.Casillas.Add((id, texto, b));
            }
            // Desglose de lo que se suma en esta parada («8 € × 4 personas · 32 €»)
            var gasto = Gasto != null && f.Indice < Gasto.Paradas.Count ? Gasto.Paradas[f.Indice] : null;
            if (gasto != null && gasto.TienePrecio)
                foreach (var linea in gasto.Lineas)
                {
                    var d = HojaPregunta.Texto(FormatoGasto.Desglose(linea, textos), "t-caption");
                    d.AddToClassList("plan-desglose"); d.pickingMode = PickingMode.Ignore;
                    caja.Add(d);
                    f.Desgloses.Add(d);
                }
        }

        // ───────────────────────── Abrir / cerrar una fila ─────────────────────────

        /// <summary>Abre la fila de esa parada (cierra la que estuviera abierta) o, si ya está abierta, la cierra. Una huérfana no se abre.</summary>
        public void Alternar(string id)
        {
            var f = filas.Find(x => x.Parada.Id == id);
            if (f == null || f.Datos.Huerfana) return;
            Abierta = Abierta == id ? null : id;
            Actualizar();
        }

        public FilaParadaPlan Fila(int indice) => indice >= 0 && indice < filas.Count ? filas[indice] : null;

        /// <summary>Toca la línea de la parada N (1…): la abre o la cierra.</summary>
        public void TocarFila(int numero)
        {
            var f = Fila(numero - 1);
            if (f != null) Alternar(f.Parada.Id);
        }

        // ───────────────────────── Arrastrar ─────────────────────────

        float inicioY;

        void EmpezarArrastre(FilaParadaPlan f, PointerDownEvent e)
        {
            if (Arrastrando >= 0 || e.button != 0) return;
            Arrastrando = f.Indice;
            inicioY = e.position.y;
            f.Asa.CapturePointer(e.pointerId);
            f.Raiz.AddToClassList(ClaseArrastrando);
            e.StopPropagation();
        }

        /// <summary>Empieza a arrastrar la parada de esa posición (0…); las pruebas lo usan sin puntero.</summary>
        public void IniciarArrastre(int indice)
        {
            if (Arrastrando >= 0 || indice < 0 || indice >= filas.Count || filas[indice].Datos.Huerfana) return;
            Arrastrando = indice;
            filas[indice].Raiz.AddToClassList(ClaseArrastrando);
        }

        /// <summary>La fila arrastrada sigue al dedo (<paramref name="dy"/> en dp desde donde empezó).</summary>
        public void MoverArrastre(float dy)
        {
            var f = Fila(Arrastrando);
            if (f == null) return;
            f.Raiz.style.translate = new Translate(0f, dy);
        }

        /// <summary>Suelta: si la fila cruza el centro de otras, pide moverla; vuelve a su sitio hasta que llegue el plan nuevo.</summary>
        public void TerminarArrastre()
        {
            var f = Fila(Arrastrando);
            if (f == null) return;
            float dy = f.Raiz.resolvedStyle.translate.y;
            var centros = filas.Select(x => x.Raiz.layout.center.y).ToArray();
            SoltarEn(IndiceDestino(centros, f.Indice, dy));
        }

        /// <summary>Suelta la fila arrastrada en esa posición (las pruebas lo usan sin puntero).</summary>
        public void SoltarEn(int destino)
        {
            var f = Fila(Arrastrando);
            if (f == null) return;
            // El movimiento se pide antes de aplicar el plan que llegó arrastrando: se refiere a lo que se veía al soltar
            if (destino != f.Indice) PedirMover?.Invoke(f.Indice, destino);
            Soltar(f);
        }

        /// <summary>Suelta sin mover nada.</summary>
        public void CancelarArrastre()
        {
            var f = Fila(Arrastrando);
            if (f != null) Soltar(f);
        }

        void Soltar(FilaParadaPlan f)
        {
            Arrastrando = -1;
            f.Raiz.style.translate = new Translate(0f, 0f);
            f.Raiz.RemoveFromClassList(ClaseArrastrando);
            if (pendiente != null) { var p = pendiente; var g = gastoPendiente; pendiente = null; gastoPendiente = null; Poner(p, null, g); }
        }

        /// <summary>
        /// Dónde queda una fila al soltarla: su centro, desplazado <paramref name="dy"/>, pasa a ser el de la fila que tenga
        /// más cerca (la posición se cuenta por cuántos centros de las demás quedan por encima).
        /// </summary>
        public static int IndiceDestino(IReadOnlyList<float> centros, int origen, float dy)
        {
            if (centros == null || origen < 0 || origen >= centros.Count) return origen;
            float centro = centros[origen] + dy;
            int destino = 0;
            for (int i = 0; i < centros.Count; i++)
                if (i != origen && centros[i] < centro) destino++;
            return destino;
        }

        // ───────────────────────── Acciones de TalkBack ─────────────────────────

        /// <summary>Mover una parada desde TalkBack (Subir/Bajar sin arrastre).</summary>
        public void Subir(int indice) => PedirSubir?.Invoke(indice);
        public void Bajar(int indice) => PedirBajar?.Invoke(indice);
        public void Quitar(int indice) => PedirQuitar?.Invoke(indice);
        /// <summary>Pide ese número de personas (TalkBack y las pruebas).</summary>
        public void CambiarPersonas(int personas) => PedirPersonas?.Invoke(personas);
        public void PedirConceptoDe(int indice, string id) => PedirConcepto?.Invoke(indice, id);
    }
}
