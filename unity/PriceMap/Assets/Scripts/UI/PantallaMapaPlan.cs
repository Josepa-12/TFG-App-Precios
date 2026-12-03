using System;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Plan de tarde (historia 9.1, parte de la pantalla): el botón «Plan» bajo la píldora del filtro (oculto con una ruta en
    /// curso o eligiéndose), la fila «Añadir al plan» de la ficha (lugar o punto libre; sin cuenta pide cuenta y sigue al
    /// entrar; con cuenta de negocio no sale), la tarjeta «Tu plan» y los números de las paradas sobre los marcadores y las
    /// chinchetas mientras está abierta. Lo guardado es de <see cref="ServicioPlan"/>.
    /// </summary>
    public partial class PantallaMapa
    {
        /// <summary>Clave local (nunca en la nube) del último total mostrado de «Tu plan», para la 9.3 sin conexión.</summary>
        public const string ClaveUltimoTotalPlan = "plan.ultimoTotal";
        /// <summary>Preferencias del móvil donde se guarda el último total (lo pone Arranque); null: no se guarda.</summary>
        public IPreferencias PreferenciasPlan
        {
            get => preferenciasPlan;
            set { preferenciasPlan = value; recorrido?.UsarPreferencias(value); }
        }
        IPreferencias preferenciasPlan;
        ServicioPlan servicioPlan;
        BotonPlan botonPlan;
        object exclusivoAntesPlan;
        readonly List<ChinchetaPunto> chinchetasPlan = new List<ChinchetaPunto>();

        /// <summary>La tarjeta «Tu plan»; null si no está a la vista.</summary>
        public TarjetaPlan PlanVista { get; private set; }
        public bool PlanAbierto => PlanVista != null;
        /// <summary>El botón «Plan» del mapa; null sin plan.</summary>
        public BotonPlan BotonPlanMapa => botonPlan;
        public ServicioPlan ServicioPlan => servicioPlan;

        // Hay servicio de plan y la sesión no es de negocio (sin cuenta sí sale: pedirá cuenta)
        bool PlanDisponible => servicioPlan != null && (cuentas?.Usuario == null || cuentas.Tipo != TipoCuenta.Negocio);

        void CrearPlan()
        {
            servicioPlan = cuentas?.Plan;
            if (servicioPlan == null || ficha == null) return;
            ficha.PlanDisponible = () => PlanDisponible;
            ficha.VincularPlan(servicioPlan);
            ficha.PedirPlan += TocarPlanFicha;
            CrearRecorrido(); // antes que AlCambiarPlan: lo que el plan cambie, el recorrido ya lo sabe al pintar
            servicioPlan.Cambiado += AlCambiarPlan;
            servicioPlan.Fallo += AlFallarPlan;
            cuentas.SesionCambiada += AlCambiarSesionPlan;
            cuentas.TipoCambiado += AlCambiarSesionPlan;
            var hueco = raiz.Q("hueco-precios");
            if (hueco != null)
            {
                botonPlan = new BotonPlan(() => AbrirPlan());
                hueco.Add(botonPlan);
                accesibilidad.Boton(botonPlan, () => botonPlan.Anuncio, botonPlan.Pulsar,
                    visible: () => botonPlan.Visible && !ModalUbicacionAbierta, enModal: false);
            }
            if (toast != null) toast.Cambiado += AlCambiarToastPlan;
            ActualizarBotonPlan();
        }

        void OlvidarPlan()
        {
            CerrarPlan(false);
            if (ficha != null) { ficha.PedirPlan -= TocarPlanFicha; ficha.VincularPlan(null); }
            if (toast != null) toast.Cambiado -= AlCambiarToastPlan;
            if (cuentas != null)
            {
                cuentas.SesionCambiada -= AlCambiarSesionPlan;
                cuentas.TipoCambiado -= AlCambiarSesionPlan;
            }
            OlvidarRecorrido();
            if (servicioPlan == null) return;
            servicioPlan.Cambiado -= AlCambiarPlan;
            servicioPlan.Fallo -= AlFallarPlan;
        }

        /// <summary>Muestra el botón «Plan» si hay paradas y no se elige ni se navega una ruta (ni hay menú, buscador o tarjeta delante).</summary>
        public bool BotonPlanDebeVerse => servicioPlan != null && PlanDisponible && servicioPlan.Hay && !rutaActiva && !EligiendoRuta
            && !MenuAbierto && !BuscadorAbierto && !PlanAbierto && !PlanTerminadoAbierto;

        internal void ActualizarBotonPlan()
        {
            if (botonPlan == null) return;
            bool ver = BotonPlanDebeVerse;
            botonPlan.Poner(servicioPlan.Cuenta, recorrido != null && recorrido.Activo ? recorrido.NumeroSiguiente : 0);
            if (botonPlan.Visible == ver) return;
            botonPlan.Mostrar(ver);
            accesibilidad?.Reconstruir();
        }

        void AlCambiarSesionPlan()
        {
            ficha?.RefrescarPlan();
            if (cuentas?.Usuario == null) BorrarTotalPlan(); // el total es de quien tenía la sesión
            if (PlanAbierto && (cuentas?.Usuario == null || !PlanDisponible)) CerrarPlan(); // sin sesión no hay plan que enseñar
            ActualizarBotonPlan();
            if (FichaAbierta) accesibilidad?.Reconstruir();
        }

        ServicioLugares lugaresPlan;

        // Con la tarjeta abierta, los lugares ajenos (altas) que lleguen después la repintan: no quedan como «no disponible»
        void RepintarPlanPorLugares()
        {
            if (PlanVista == null || servicioPlan == null) return;
            PintarPlan();
            NumerarPlan();
        }

        /// <summary>Gasto estimado del plan con los lugares y aportes de ahora (historia 9.2); nada se guarda en la nube.</summary>
        internal GastoPlan GastoActual() =>
            CalculadoraPlan.Calcular(servicioPlan.Plan, id => lugaresPreguntas?.BuscarConAportes(id), ahora, ahora.ToLocalTime());

        // Pinta la tarjeta con el plan, los datos de cada parada y su gasto; guarda en el móvil el último total mostrado
        void PintarPlan()
        {
            var gasto = GastoActual();
            PonerRecorridoEnTarjeta();
            PlanVista.Poner(servicioPlan.Plan, DatosPlan, gasto);
            GuardarTotalPlan(gasto);
        }

        string totalGuardadoPlan; // lo último escrito: no se vuelve a escribir lo mismo en cada repintado

        void GuardarTotalPlan(GastoPlan gasto)
        {
            if (PreferenciasPlan == null) return;
            if (!gasto.HayPrecio) { BorrarTotalPlan(); return; }
            string cadena = gasto.Total.ACadena();
            if (cadena == totalGuardadoPlan) return;
            totalGuardadoPlan = cadena;
            PreferenciasPlan.Guardar(ClaveUltimoTotalPlan, cadena);
        }

        void BorrarTotalPlan()
        {
            if (totalGuardadoPlan == "") return; // ya borrado
            totalGuardadoPlan = "";
            PreferenciasPlan?.Borrar(ClaveUltimoTotalPlan);
        }

        // Con lector de pantalla, al cambiar las personas se dice el total nuevo
        void AnunciarTotalPlan()
        {
            if (!AccesibilidadPantalla.LectorActivo || servicioPlan == null) return;
            var gasto = GastoActual();
            if (gasto.HayPrecio) AccesibilidadPantalla.Anunciar(FormatoGasto.TotalHablado(gasto.Total));
        }

        // Un aporte que llega de un lugar del plan cambia su precio: la tarjeta abierta se recalcula
        void RepintarPlanPorAportes(string lugarId)
        {
            if (PlanVista == null || servicioPlan == null || ReglaPlan.IndiceDeLugar(servicioPlan.Plan, lugarId) < 0) return;
            PintarPlan();
        }

        void SoltarLugaresPlan()
        {
            if (lugaresPlan != null) lugaresPlan.AltasCambiadas -= RepintarPlanPorLugares;
            lugaresPlan = null;
        }

        // El plan cambia (por el usuario o por otro móvil): botón, fila de la ficha, tarjeta y números
        void AlCambiarPlan()
        {
            ficha?.RefrescarPlan();
            if (FichaAbierta && ficha.PlanVisible && accesibilidad != null) accesibilidad.RefrescarEtiqueta(ficha.AnadirPlan);
            ActualizarBotonPlan();
            if (servicioPlan.Plan.EstaVacio) BorrarTotalPlan();
            if (PlanVista != null)
            {
                PintarPlan();
                NumerarPlan();
            }
        }

        static string Recortar(string texto, int max) => texto != null && texto.Length > max ? texto.Substring(0, max) : texto;

        void AlQuitarPlan(ResultadoPlan r)
        {
            if (r == ResultadoPlan.Error) MostrarToast(Textos.T(ClavesTexto.PlanError));
        }

        void AlFallarPlan(string codigo) => MostrarToast(Textos.T(ClavesTexto.PlanError));

        // ───────────────────────── Ficha ─────────────────────────

        /// <summary>«Añadir al plan» / «En tu plan» de la ficha: añade o, si ya está, quita (con un toast).</summary>
        void TocarPlanFicha()
        {
            if (!ficha.PlanVisible || servicioPlan == null) return;
            int parada = ficha.ParadaDePlan;
            if (parada > 0)
            {
                servicioPlan.Quitar(servicioPlan.Plan.Paradas[parada - 1].Id, r =>
                {
                    if (r == ResultadoPlan.Hecho) MostrarToast(Textos.T(ClavesTexto.PlanQuitado));
                    else AlQuitarPlan(r);
                });
                return;
            }
            Parada nueva;
            if (ficha.Lugar != null) nueva = Parada.DeLugar(ficha.Lugar.Id);
            else if (ficha.Punto.HasValue) nueva = Parada.DePunto(ReglaPlan.NuevoIdPunto(), NombrePuntoPlan(), ficha.Punto.Value, Recortar(ficha.DireccionPunto, 200));
            else return;
            servicioPlan.Anadir(nueva, r =>
            {
                if (r == ResultadoPlan.Hecho) MostrarToastPlan(Textos.T(ClavesTexto.PlanAnadido), Textos.T(ClavesTexto.PlanVer), () => AbrirPlan());
                else if (r == ResultadoPlan.Lleno) MostrarToast(Textos.T(ClavesTexto.PlanLleno));
                else if (r == ResultadoPlan.Error) MostrarToast(Textos.T(ClavesTexto.PlanError));
                ficha?.RefrescarPlan();
            });
        }

        // Nombre automático de un punto: el de la ficha (nombre o dirección) o, si solo hay coordenadas, «Punto del mapa»
        string NombrePuntoPlan()
        {
            string titulo = ficha.Titulo.text?.Trim() ?? "";
            if (titulo.Length == 0 || (ficha.Punto.HasValue && titulo == FichaLugar.TextoCoordenadas(ficha.Punto.Value, Textos.T)))
                titulo = Textos.T(ClavesTexto.PlanPuntoNombre);
            return titulo.Length > ParametrosNegocio.PlanNombreMaximo ? titulo.Substring(0, ParametrosNegocio.PlanNombreMaximo).TrimEnd() : titulo;
        }

        // Toast con una acción («Ver plan»): se declara para TalkBack mientras se ve
        void MostrarToastPlan(string texto, string accion, Action alAccionar)
        {
            if (toast == null) return;
            ColocarToast();
            toast.Mostrar(texto, accion, alAccionar);
            accesibilidad.QuitarControles(toast);
            accesibilidad.Boton(toast.Accion, () => toast.Accion.text, toast.PulsarAccion,
                visible: () => toast.Visible && toast.Accion.style.display != DisplayStyle.None, enModal: true, grupo: toast);
            accesibilidad.Reconstruir();
            AccesibilidadPantalla.Anunciar(texto);
        }

        void AlCambiarToastPlan()
        {
            if (toast.Accion.style.display == DisplayStyle.None)
            {
                accesibilidad?.QuitarControles(toast);
                accesibilidad?.Reconstruir();
            }
        }

        // La fila de la ficha va justo antes de «Avísame si cambia» (se declara a la vez)
        void DeclararPlanEnTalkBack()
        {
            if (servicioPlan == null) return;
            accesibilidad.Boton(ficha.AnadirPlan, () => ficha.AnadirPlan.Anuncio, ficha.AnadirPlan.Pulsar,
                visible: () => FichaALaVista && ficha.PlanVisible, seleccionado: () => ficha.AnadirPlan.EnPlan,
                enModal: true, grupo: ficha);
        }

        // ───────────────────────── Tarjeta ─────────────────────────

        /// <summary>Abre «Tu plan» (con paradas o vacío); sin plan o con la cuenta de negocio, nada.</summary>
        public void AbrirPlan()
        {
            if (PlanVista != null || PlanTerminadoAbierto || !PlanDisponible || accesibilidad == null) return;
            var hueco = raiz.Q("hueco-plan") ?? raiz.Q("zona-segura-toast")?.parent ?? raiz;
            exclusivoAntesPlan = accesibilidad.Exclusivo;
            toast?.Ocultar();
            var vista = PlanVista = new TarjetaPlan(() => CerrarPlan()) { OperacionesSiempre = () => AccesibilidadPantalla.LectorActivo };
            vista.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(vista, EscalaFuente.Sistema));
            hueco.Add(vista);
            vista.PedirPersonas += n => { servicioPlan.Personas(n); AnunciarTotalPlan(); };
            // La tarjeta habla de posiciones de lo que ella enseña; el servicio, de ids (un cambio remoto no mueve otra parada)
            string IdDe(int i) => i >= 0 && i < vista.Plan.Cuenta ? vista.Plan.Paradas[i].Id : null;
            vista.PedirSubir += i => { var id = IdDe(i); if (id != null) servicioPlan.Subir(id); };
            vista.PedirBajar += i => { var id = IdDe(i); if (id != null) servicioPlan.Bajar(id); };
            vista.PedirQuitar += i => { var id = IdDe(i); if (id != null) servicioPlan.Quitar(id, AlQuitarPlan); };
            vista.PedirMover += (de, a) => { var id = IdDe(de); if (id != null) servicioPlan.Mover(id, a); };
            vista.PedirConcepto += (i, c) => { var id = IdDe(i); if (id != null) servicioPlan.AlternarConcepto(id, c); };
            vista.PedirRenombrar += (i, n) => { var id = IdDe(i); if (id != null) servicioPlan.Renombrar(id, n); };
            ConectarRecorrido(vista);
            vista.PedirVaciar += () => { servicioPlan.Vaciar(); CerrarPlan(); MostrarToast(Textos.T(ClavesTexto.PlanVaciado)); };
            SoltarLugaresPlan();
            lugaresPlan = lugaresPreguntas;
            if (lugaresPlan != null) lugaresPlan.AltasCambiadas += RepintarPlanPorLugares;
            PintarPlan();
            vista.Cambiado += () => DeclararPlan(vista);
            accesibilidad.Exclusivo = vista; ModalNuevo();
            DeclararPlan(vista);
            ActualizarBotonPlan();
            NumerarPlan();
            accesibilidad.PedirFoco(vista.Titulo);
        }

        /// <summary>Cierra «Tu plan»; vuelve lo que hubiera debajo (la ficha o el mapa).</summary>
        public void CerrarPlan() => CerrarPlan(true);

        void CerrarPlan(bool enfocar)
        {
            var vista = PlanVista;
            if (vista == null) return;
            PlanVista = null;
            SoltarLugaresPlan();
            vista.CancelarArrastre();
            EscalaFuente.Olvidar(vista);
            vista.RemoveFromHierarchy();
            if (accesibilidad != null)
            {
                accesibilidad.QuitarControles(vista);
                accesibilidad.Exclusivo = exclusivoAntesPlan;
                exclusivoAntesPlan = null;
                accesibilidad.Modal = ModalUbicacionAbierta || FichaAbierta || BuscadorAbierto || MenuAbierto;
                accesibilidad.Reconstruir();
            }
            NumerarPlan();
            ActualizarBotonPlan();
            if (enfocar && accesibilidad != null)
                accesibilidad.PedirFoco(FichaAbierta && ficha.PlanVisible ? ficha.AnadirPlan : botonPlan != null && botonPlan.Visible ? botonPlan : null);
        }

        // Lo que enseña la tarjeta de cada parada: los datos del lugar de ahora (con los aportes) o, si ya no existe, huérfana
        DatosParada DatosPlan(Parada parada)
        {
            if (parada.EsPunto)
                return new DatosParada { Nombre = parada.Nombre, Detalle = Textos.T(ClavesTexto.PlanPuntoDetalle) };
            var lugar = lugaresPreguntas?.BuscarConAportes(parada.Id);
            if (lugar == null) return new DatosParada { Nombre = Textos.T(ClavesTexto.PlanHuerfana), Huerfana = true };
            var resumen = lugaresPreguntas.Resumen(parada.Id, ahora).Valor;
            var precio = resumen?.PrecioAnunciado;
            string detalle = precio == null
                ? Textos.Formatear(Textos.T(ClavesTexto.PlanDetalleSinPrecio), lugar.Tipo)
                : Textos.Formatear(Textos.T(ClavesTexto.PlanDetalleConPrecio), lugar.Tipo, FormatoPrecio.Euros(precio.Value.MinCent));
            var conceptos = new List<(string, string, string)>();
            foreach (var c in lugar.Conceptos)
            {
                var valor = CalculadoraPrecio.Calcular(c.Fuentes, ahora).Valor;
                conceptos.Add((c.Id, c.Nombre, valor.HasValue ? FormatoPrecio.Precio(valor.Value) : ""));
            }
            return new DatosParada { Nombre = lugar.Nombre, Detalle = detalle, Conceptos = conceptos };
        }

        // TalkBack: título, cierre, personas (− / +), cada parada («Parada 2 de 4, Bar Pepe») con Subir/Bajar/Quitar y, abierta,
        // sus conceptos o el nombre del punto; y «Vaciar plan»
        void DeclararPlan(TarjetaPlan vista)
        {
            if (accesibilidad == null || PlanVista != vista) return;
            accesibilidad.QuitarControles(vista);
            void Texto(Label t) => accesibilidad.Texto(t, () => t.text, enModal: true, grupo: vista,
                alEnfocar: () => { if (vista.panel != null) vista.Lista.ScrollTo(t); });
            void Boton(Button b, Func<string> etiqueta, Action accion, Func<bool> seleccionado = null, Func<string> valor = null) =>
                accesibilidad.Boton(b, etiqueta, () => { if (b.enabledInHierarchy) accion(); }, valor: valor, seleccionado: seleccionado,
                    enModal: true, grupo: vista, alEnfocar: () => { if (vista.panel != null) vista.Lista.ScrollTo(b); });
            Texto(vista.Titulo);
            accesibilidad.Boton(vista.Cerrar, () => Textos.T(ClavesTexto.PlanCerrar), () => CerrarPlan(), enModal: true, grupo: vista);
            Texto(vista.Ayuda);
            Texto(vista.RotuloPersonas);
            Boton(vista.Menos, () => Textos.T(ClavesTexto.PlanPersonasMenos), () => vista.CambiarPersonas(vista.Plan.Personas - 1), valor: () => vista.Personas.text);
            Boton(vista.Mas, () => Textos.T(ClavesTexto.PlanPersonasMas), () => vista.CambiarPersonas(vista.Plan.Personas + 1), valor: () => vista.Personas.text);
            if (vista.Plan.Cuenta == 0) Texto(vista.Vacio);
            foreach (var fila in vista.Filas)
            {
                var f = fila;
                var linea = f.Linea;
                accesibilidad.Boton(linea, () => f.Anuncio, () => vista.Alternar(f.Parada.Id), seleccionado: () => f.Abierta,
                    enModal: true, grupo: vista, alEnfocar: () => { if (vista.panel != null) vista.Lista.ScrollTo(linea); });
                string nombre = f.Datos.Nombre;
                if (f.Datos.Huerfana)
                {
                    Boton(f.QuitarLinea, () => Textos.Formatear(Textos.T(ClavesTexto.PlanQuitarAnuncio), nombre), () => vista.Quitar(f.Indice));
                    continue;
                }
                if (f.Abierta)
                {
                    if (f.Campo != null)
                        accesibilidad.Boton(f.Campo, () => Textos.T(ClavesTexto.PlanNombreCampo), () => { if (f.Campo.enabledInHierarchy) f.Campo.Focus(); },
                            valor: () => f.Campo.value, enModal: true, grupo: vista,
                            alEnfocar: () => { if (vista.panel != null) vista.Lista.ScrollTo(f.Campo); });
                    foreach (var d in f.Desgloses) Texto(d);
                    foreach (var c in f.Casillas)
                    {
                        var casilla = c;
                        accesibilidad.Boton(casilla.boton, () => casilla.nombre, () => vista.PedirConceptoDe(f.Indice, casilla.id),
                            seleccionado: () => casilla.boton.ClassListContains(TarjetaPlan.ClaseMarcada), enModal: true, grupo: vista,
                            alEnfocar: () => { if (vista.panel != null) vista.Lista.ScrollTo(casilla.boton); });
                    }
                }
                // Subir, Bajar y Quitar son acciones de la parada («Subir Bar Pepe»), sin arrastrar
                if (f.Subir != null)
                {
                    int i = f.Indice;
                    if (f.Subir.enabledSelf) Boton(f.Subir, () => Textos.Formatear(Textos.T(ClavesTexto.PlanSubirAnuncio), nombre), () => vista.Subir(i));
                    if (f.Bajar.enabledSelf) Boton(f.Bajar, () => Textos.Formatear(Textos.T(ClavesTexto.PlanBajarAnuncio), nombre), () => vista.Bajar(i));
                    Boton(f.Quitar, () => Textos.Formatear(Textos.T(ClavesTexto.PlanQuitarAnuncio), nombre), () => vista.Quitar(i));
                }
            }
            // Gasto estimado: el total se lee entero («Gasto estimado entre 60 y 100 euros, para 4 personas») y cada aviso
            if (vista.TotalMostrado.HasValue)
                accesibilidad.Texto(vista.TotalImporte, () => vista.TotalMostrado.HasValue ? FormatoGasto.TotalHablado(vista.TotalMostrado.Value) : "",
                    enModal: true, grupo: vista, alEnfocar: () => { if (vista.panel != null) vista.Lista.ScrollTo(vista.CajaTotal); });
            foreach (var aviso in vista.Avisos) Texto(aviso);
            DeclararRecorrido(vista);
            if (vista.Plan.Cuenta > 0)
            {
                accesibilidad.Boton(vista.Vaciar, () => vista.Vaciar.text, vista.PreguntarVaciar, enModal: true, grupo: vista,
                    visible: () => vista.Vaciar.style.display != DisplayStyle.None);
                accesibilidad.Texto(vista.PreguntaVaciar, () => vista.PreguntaVaciar.text, () => vista.ConfirmandoVaciar, enModal: true, grupo: vista);
                accesibilidad.Boton(vista.VaciarNo, () => vista.VaciarNo.text, vista.NoVaciar, visible: () => vista.ConfirmandoVaciar, enModal: true, grupo: vista);
                accesibilidad.Boton(vista.VaciarSi, () => vista.VaciarSi.text, vista.SiVaciar, visible: () => vista.ConfirmandoVaciar, enModal: true, grupo: vista);
            }
            accesibilidad.Reconstruir();
            accesibilidad.RecuperarFoco();
        }

        // ───────────────────────── Números en el mapa ─────────────────────────

        /// <summary>Con la tarjeta abierta, cada marcador de una parada lleva su número; con ella cerrada, ninguno.</summary>
        void NumerarPlan()
        {
            if (capa == null) return;
            var plan = PlanVista != null ? servicioPlan.Plan : null;
            foreach (var marcador in capa.Marcadores)
            {
                int n = plan == null ? 0 : ReglaPlan.IndiceDeLugar(plan, marcador.Lugar.Id) + 1;
                if (marcador.NumeroParada == n) continue;
                marcador.PonerNumero(n);
                accesibilidad?.RefrescarEtiqueta(marcador.Cuerpo);
            }
            // Los puntos, en una chincheta con su número (una por punto)
            var puntos = plan == null ? new List<(int numero, Parada parada)>()
                : plan.Paradas.Select((p, i) => (numero: i + 1, parada: p)).Where(x => x.parada.EsPunto).ToList();
            var capaChincheta = raiz.Q("capa-chincheta");
            while (chinchetasPlan.Count < puntos.Count && capaChincheta != null)
            {
                var nueva = new ChinchetaPunto { name = "chincheta-plan-" + chinchetasPlan.Count };
                capaChincheta.Add(nueva);
                chinchetasPlan.Add(nueva);
            }
            for (int i = 0; i < chinchetasPlan.Count; i++)
            {
                if (i < puntos.Count) chinchetasPlan[i].PonerNumero(puntos[i].numero);
                else { chinchetasPlan[i].PonerNumero(null); chinchetasPlan[i].Actualizar(mapa, null, 1f); }
            }
            ActualizarChinchetasPlan(EscalaDp > 0f ? EscalaDp : ultimaEscala > 0f ? ultimaEscala : 1f);
        }

        /// <summary>Coloca las chinchetas numeradas de los puntos del plan (cada fotograma, con la cámara de ese momento).</summary>
        void ActualizarChinchetasPlan(float escala)
        {
            if (chinchetasPlan.Count == 0) return;
            var plan = PlanVista != null ? servicioPlan.Plan : null;
            int k = 0;
            if (plan != null)
                foreach (var parada in plan.Paradas)
                {
                    if (!parada.EsPunto) continue;
                    if (k < chinchetasPlan.Count) chinchetasPlan[k].Actualizar(mapa, parada.Posicion, escala);
                    k++;
                }
            for (; k < chinchetasPlan.Count; k++) chinchetasPlan[k].Actualizar(mapa, null, escala);
        }

        /// <summary>Las chinchetas numeradas del plan (para las pruebas).</summary>
        public IReadOnlyList<ChinchetaPunto> ChinchetasPlan => chinchetasPlan;

        void RepintarPlan()
        {
            foreach (var c in chinchetasPlan) c.Repintar();
        }
    }
}
