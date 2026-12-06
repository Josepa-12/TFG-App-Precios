using System;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Recorrer el plan parada a parada (historia 9.3, parte de la pantalla): «Empezar ruta» y «Continuar plan» de la tarjeta
    /// abren «Cómo llegar» a la parada que toca (la ficha del lugar o del punto, y «Ir», como cualquier ruta); al acabar la
    /// ruta de una parada, un toast «Parada N hecha» y el plan en pausa (no se ofrece la siguiente: se sigue desde el chip
    /// «Plan · parada N de M»); tras la última, «¡Plan terminado!». Lo guardado y la regla son de <see cref="RecorridoPlan"/>.
    /// </summary>
    public partial class PantallaMapa
    {
        RecorridoPlan recorrido;
        bool comoLlegarDePlan;
        object exclusivoAntesTerminado;

        /// <summary>Hay conexión a internet (se cambia en las pruebas); sin ella, la tarjeta avisa de la ruta aproximada.</summary>
        public Func<bool> SinConexionPlan { get; set; } = () => Application.internetReachability == NetworkReachability.NotReachable;

        public RecorridoPlan Recorrido => recorrido;
        /// <summary>«¡Plan terminado!» a la vista; null si no.</summary>
        public HojaPlanTerminado PlanTerminadoVista { get; private set; }
        public bool PlanTerminadoAbierto => PlanTerminadoVista != null;

        // Sin navegación no hay ruta que seguir ni parada que dar por hecha: la tarjeta no ofrece recorrido
        bool PuedeNavegarPlan => navegacion != null && hojaComoLlegar != null && rutas != null;

        void CrearRecorrido()
        {
            if (servicioPlan == null || cuentas == null) return;
            recorrido = new RecorridoPlan(servicioPlan, cuentas, navegacion, preferenciasPlan);
            recorrido.Cambiado += AlCambiarRecorrido;
            recorrido.ParadaHecha += AlHacerParada;
            recorrido.Terminado += AlTerminarRecorrido;
            recorrido.Retomado += AlRetomarRecorrido;
            recorrido.Iniciar();
        }

        void OlvidarRecorrido()
        {
            terminadoPendiente = -1;
            CerrarPlanTerminado(false);
            if (recorrido == null) return;
            recorrido.Cambiado -= AlCambiarRecorrido;
            recorrido.ParadaHecha -= AlHacerParada;
            recorrido.Terminado -= AlTerminarRecorrido;
            recorrido.Retomado -= AlRetomarRecorrido;
            recorrido.Dispose();
            recorrido = null;
        }

        // Los locales dados de alta llegan del servidor: hasta su primera lectura, un lugar que falta puede no estar aún
        bool CargandoLugares => cuentas?.Sitios != null && !cuentas.Sitios.EsperarLectura().IsCompleted;

        bool EsHuerfana(Parada p) => !p.EsPunto && !CargandoLugares && lugaresPreguntas?.BuscarConAportes(p.Id) == null;

        void PonerRecorridoEnTarjeta()
        {
            string nombre = "";
            if (recorrido != null && recorrido.Activo)
            {
                var p = recorrido.Pendientes().FirstOrDefault(x => !EsHuerfana(x)) ?? recorrido.Siguiente;
                if (p != null) nombre = DatosPlan(p).Nombre;
            }
            PlanVista.PonerRecorrido(recorrido, SinConexionPlan?.Invoke() ?? false, nombre, PuedeNavegarPlan);
        }

        void AlCambiarRecorrido()
        {
            ActualizarBotonPlan();
            if (PlanVista != null) PintarPlan();
        }

        void ConectarRecorrido(TarjetaPlan vista)
        {
            vista.PedirEmpezar += EmpezarRecorrido;
            vista.PedirContinuar += ContinuarRecorrido;
            vista.PedirSaltar += () => recorrido?.Saltar();
            vista.PedirTerminar += () =>
            {
                if (recorrido == null || !recorrido.Activo) return;
                recorrido.Terminar();
                if (PlanVista != null) accesibilidad?.PedirFoco(PlanVista.Titulo); // los botones de ruta cambian: el foco, al título
                AccesibilidadPantalla.Anunciar(Textos.T(ClavesTexto.PlanRecorridoTerminado));
            };
            vista.PedirModo += modo => { if (recorrido != null) recorrido.Modo = modo; };
        }

        // ───────────────────────── Empezar y continuar ─────────────────────────

        /// <summary>«Empezar ruta»: empieza el recorrido por la primera parada y abre «Cómo llegar» a ella.</summary>
        public void EmpezarRecorrido()
        {
            if (recorrido == null || !PuedeNavegarPlan || !recorrido.Empezar()) return;
            IrALaParadaQueToca();
        }

        /// <summary>«Continuar plan»: abre «Cómo llegar» a la parada que toca.</summary>
        public void ContinuarRecorrido()
        {
            if (recorrido == null || !PuedeNavegarPlan || !recorrido.Activo) return;
            IrALaParadaQueToca();
        }

        // Una parada cuyo lugar ya no existe se salta sola (con aviso): no hay a dónde ir. Si no queda ninguna, el recorrido
        // termina y sale «¡Plan terminado!».
        void IrALaParadaQueToca()
        {
            int saltadas = 0;
            Parada p = null;
            while (recorrido.Activo)
            {
                p = recorrido.Siguiente;
                if (p == null || !EsHuerfana(p)) break;
                recorrido.Saltar();
                saltadas++;
                p = null;
            }
            if (!recorrido.Activo || p == null) return;
            Lugar lugar = p.EsPunto ? null : lugaresPreguntas?.BuscarConAportes(p.Id);
            if (!p.EsPunto && lugar == null) return; // aún cargando los lugares: no se hace nada, se vuelve a pulsar
            CerrarPlan(false);
            if (p.EsPunto) AbrirPunto(p.Posicion);
            else AbrirFicha(lugar);
            if (!FichaAbierta) return;
            ficha.Acciones.Elegir(recorrido.Modo);
            comoLlegarDePlan = true;
            Ir();
            if (!EligiendoRuta) comoLlegarDePlan = false; // sin posición: Ir pidió el permiso; la ficha queda abierta
            if (saltadas > 0) MostrarToast(Textos.T(ClavesTexto.PlanSaltadaHuerfana));
        }

        // ───────────────────────── Avisos ─────────────────────────

        // La ruta termina por QuitarRuta, que oculta el toast al acabar: el aviso se repite al final de ella (MostrarAvisoRecorrido)
        string avisoRecorrido;

        void AlHacerParada(int numero, string id)
        {
            string texto = Textos.Formatear(Textos.T(ClavesTexto.PlanParadaHecha), numero);
            // Solo se guarda si la ruta termina dentro de QuitarRuta (que oculta el toast). Si ya terminó (cierre automático a
            // los 60 s), el aviso se muestra ahora y no queda pendiente para otra ruta
            avisoRecorrido = rutaActiva ? texto : null;
            MostrarToast(texto);
        }

        void MostrarAvisoRecorrido()
        {
            if (avisoRecorrido == null) return;
            string texto = avisoRecorrido;
            avisoRecorrido = null;
            MostrarToast(texto);
        }

        void AlRetomarRecorrido(int numero, int total) =>
            MostrarToastPlan(Textos.Formatear(Textos.T(ClavesTexto.PlanRetomar), numero, total), Textos.T(ClavesTexto.PlanVer), () => AbrirPlan());

        // ───────────────────────── «¡Plan terminado!» ─────────────────────────

        // Si se está eligiendo o siguiendo otra ruta (p. ej. «Iniciar» una ruta nueva terminó la anterior al llegar), la hoja
        // espera a que esa ruta acabe: no se abre a mitad de empezarla
        int terminadoPendiente = -1;

        void AlTerminarRecorrido(int hechas)
        {
            if (EligiendoRuta || rutaActiva) { terminadoPendiente = hechas; return; }
            MostrarPlanTerminado(hechas);
        }

        void MostrarTerminadoPendiente()
        {
            if (terminadoPendiente < 0 || EligiendoRuta || rutaActiva) return;
            int n = terminadoPendiente;
            terminadoPendiente = -1;
            MostrarPlanTerminado(n);
        }

        /// <summary>«¡Plan terminado!» con el resumen; el plan se conserva (se puede vaciar desde aquí).</summary>
        public void MostrarPlanTerminado(int hechas)
        {
            if (accesibilidad == null) return;
            CerrarPlan(false);
            CerrarPlanTerminado(false);
            string resumen = hechas == 1 ? Textos.T(ClavesTexto.PlanTerminadoResumenUna) : Textos.Formatear(Textos.T(ClavesTexto.PlanTerminadoResumen), hechas);
            var gasto = servicioPlan != null ? GastoActual() : null;
            if (gasto != null && gasto.HayPrecio)
            {
                string total = FormatoGasto.Total(gasto.Total);
                if (total.Length > 0) total = char.ToLowerInvariant(total[0]) + total.Substring(1);
                resumen = Textos.Formatear(Textos.T(ClavesTexto.PlanTerminadoGasto), resumen, total);
            }
            var hueco = raiz.Q("hueco-plan") ?? raiz.Q("zona-segura-toast")?.parent ?? raiz;
            exclusivoAntesTerminado = accesibilidad.Exclusivo;
            toast?.Ocultar();
            var vista = PlanTerminadoVista = new HojaPlanTerminado(resumen);
            vista.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(vista, EscalaFuente.Sistema));
            hueco.Add(vista);
            vista.PedirCerrar += () => CerrarPlanTerminado();
            vista.PedirVaciar += () =>
            {
                servicioPlan?.Vaciar();
                CerrarPlanTerminado(false);
                MostrarToast(Textos.T(ClavesTexto.PlanVaciado));
            };
            accesibilidad.Exclusivo = vista; ModalNuevo();
            accesibilidad.Texto(vista.Titulo, () => vista.Titulo.text, enModal: true, grupo: vista);
            accesibilidad.Texto(vista.Resumen, () => vista.Resumen.text, enModal: true, grupo: vista);
            accesibilidad.Boton(vista.Cerrar, () => vista.Cerrar.text, () => CerrarPlanTerminado(), enModal: true, grupo: vista);
            accesibilidad.Boton(vista.Vaciar, () => vista.Vaciar.text, vista.PulsarVaciar, enModal: true, grupo: vista);
            accesibilidad.Texto(vista.Nota, () => vista.Nota.text, enModal: true, grupo: vista);
            accesibilidad.Reconstruir();
            ActualizarBotonPlan();
            accesibilidad.PedirFoco(vista.Titulo);
        }

        public void CerrarPlanTerminado() => CerrarPlanTerminado(true);

        void CerrarPlanTerminado(bool enfocar)
        {
            var vista = PlanTerminadoVista;
            if (vista == null) return;
            PlanTerminadoVista = null;
            EscalaFuente.Olvidar(vista);
            vista.RemoveFromHierarchy();
            if (accesibilidad != null)
            {
                accesibilidad.QuitarControles(vista);
                accesibilidad.Exclusivo = exclusivoAntesTerminado;
                exclusivoAntesTerminado = null;
                accesibilidad.Modal = ModalUbicacionAbierta || FichaAbierta || BuscadorAbierto || MenuAbierto;
                accesibilidad.Reconstruir();
            }
            ActualizarBotonPlan();
            if (enfocar && accesibilidad != null) accesibilidad.PedirFoco(botonPlan != null && botonPlan.Visible ? botonPlan : null);
        }

        // ───────────────────────── TalkBack de la tarjeta ─────────────────────────

        // Aviso sin conexión, modo de viaje (dos botones, el elegido seleccionado), «Siguiente: …» y los botones de ruta
        void DeclararRecorrido(TarjetaPlan vista)
        {
            bool Ve(VisualElement e) => e.style.display.value != DisplayStyle.None;
            void Alinear(VisualElement e) { if (vista.panel != null) vista.Lista.ScrollTo(e); }
            void Texto(Label t, VisualElement caja) =>
                accesibilidad.Texto(t, () => t.text, () => Ve(caja), enModal: true, grupo: vista, alEnfocar: () => Alinear(t));
            void Boton(Button b, Func<string> etiqueta, Action accion) =>
                accesibilidad.Boton(b, etiqueta, accion, visible: () => Ve(b), enModal: true, grupo: vista, alEnfocar: () => Alinear(b));
            Texto(vista.AvisoConexion, vista.CajaConexion);
            foreach (var m in new[] { vista.ModoCoche, vista.ModoAPie })
            {
                var modo = m;
                accesibilidad.Boton(modo, () => modo.Nombre.text, modo.Pulsar, visible: () => Ve(vista.CajaModo),
                    seleccionado: () => modo.Elegido, enModal: true, grupo: vista, alEnfocar: () => Alinear(modo));
            }
            Texto(vista.Siguiente, vista.Siguiente);
            Boton(vista.Empezar, () => vista.Empezar.text, vista.PulsarEmpezar);
            Boton(vista.Continuar, () => vista.SiguienteNombre.Length > 0
                ? Textos.Formatear(Textos.T(ClavesTexto.PlanContinuarA), vista.SiguienteNombre) : vista.Continuar.text, vista.PulsarContinuar);
            Boton(vista.Saltar, () => vista.Saltar.text, vista.PulsarSaltar);
            Boton(vista.Terminar, () => vista.Terminar.text, vista.PulsarTerminar);
        }
    }
}
