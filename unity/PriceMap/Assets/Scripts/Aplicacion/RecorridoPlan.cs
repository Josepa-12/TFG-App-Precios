using System;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Dominio;

namespace PriceMap.Aplicacion
{
    /// <summary>Cómo está una parada durante el recorrido del plan (historia 9.3).</summary>
    public enum EstadoParada { Pendiente, Ahora, Hecha, Saltada }

    /// <summary>
    /// Recorrido del plan parada a parada (historia 9.3; FR56). Solo guarda qué paradas están hechas o saltadas (por id); la
    /// parada actual es siempre la primera del plan que no lo está, así que quitar, mover o añadir paradas no deja un número
    /// inválido: quitada la actual, pasa a ser la siguiente pendiente; si no queda ninguna, el recorrido termina. Se guarda
    /// en el móvil (<see cref="IPreferencias"/>, nunca en la nube) con el uid de la cuenta, para retomarlo al reabrir la app, y
    /// se descarta al cambiar de cuenta, cerrar sesión, vaciar el plan o dejar de ser cliente. Mientras el plan no se ha leído
    /// del servidor no se toca nada (el plan guardado aún no ha llegado).
    ///
    /// Con <see cref="ServicioNavegacion"/>: una ruta cuyo destino es la parada actual (su lugar, o a 5 m de su punto) es la de
    /// esa parada, la inicie «Continuar plan» o una ficha; si se llega (HaLlegado) y la ruta acaba (Finalizar, 60 s o iniciar
    /// otra), la parada queda hecha; si se sale antes de llegar, no. Nunca arranca sola la siguiente: la persona va a comer, etc.
    /// Las visitas (4.2) no se tocan: salen de <c>ServicioNavegacion.Empezar(…, Lugar)</c> como en cualquier ruta.
    /// </summary>
    public sealed class RecorridoPlan : IDisposable
    {
        public const string Clave = "plan.recorrido";
        public const string ClaveModo = "plan.modo";
        /// <summary>A cuántos metros de una parada de punto cuenta una ruta como suya (los 5 m con los que el plan junta puntos).</summary>
        public const double MetrosPunto = 5.0;

        readonly ServicioPlan plan;
        readonly ServicioCuentas cuentas;
        readonly ServicioNavegacion navegacion;
        readonly List<string> hechas = new List<string>();
        readonly List<string> saltadas = new List<string>();
        IPreferencias preferencias;
        string uid;
        bool porRetomar;
        string navegandoId;
        bool llegado;
        ModoViaje modo = ModoViaje.Coche;

        /// <summary>Hay un recorrido en marcha (entre paradas, en pausa, o navegando a una).</summary>
        public bool Activo { get; private set; }

        /// <summary>Cambia el recorrido, el modo o el plan visto desde él: se repinta.</summary>
        public event Action Cambiado;
        /// <summary>Se acabó de recorrer una parada (no la última): su número (1…) y su id. El plan queda en pausa.</summary>
        public event Action<int, string> ParadaHecha;
        /// <summary>
        /// Se recorrió o saltó la última parada y se hizo alguna: cuántas se hicieron (las saltadas no cuentan). El plan se
        /// conserva. No avisa si se acaba por quitar paradas del plan ni si todas se saltaron.
        /// </summary>
        public event Action<int> Terminado;
        /// <summary>Recorrido de una sesión anterior, reabierto al leerse el plan: número de la parada actual y total (una vez).</summary>
        public event Action<int, int> Retomado;

        public RecorridoPlan(ServicioPlan plan, ServicioCuentas cuentas, ServicioNavegacion navegacion = null, IPreferencias preferencias = null)
        {
            this.plan = plan ?? throw new ArgumentNullException(nameof(plan));
            this.cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));
            this.navegacion = navegacion;
            this.preferencias = preferencias;
            plan.Cambiado += AlCambiarPlan;
            cuentas.SesionCambiada += AlCambiarSesion;
            cuentas.TipoCambiado += AlCambiarSesion;
            if (navegacion != null)
            {
                navegacion.RutaIniciada += AlIniciarRuta;
                navegacion.HaLlegado += AlLlegar;
                navegacion.RutaTerminada += AlTerminarRuta;
            }
            Cargar();
        }

        /// <summary>Tras suscribirse a los eventos: si el plan ya está leído, lo reconcilia (puede avisar de que se retoma).</summary>
        public void Iniciar()
        {
            if (plan.Leido) AlCambiarPlan();
        }

        /// <summary>Preferencias del móvil donde se guarda el recorrido (null: solo en memoria); relee lo que hubiera.</summary>
        public void UsarPreferencias(IPreferencias nuevas)
        {
            preferencias = nuevas;
            if (!Activo) Cargar();
            LeerModo();
            if (plan.Leido) AlCambiarPlan();
        }

        /// <summary>Modo de viaje de todo el recorrido (el de la fila de acciones); se cambia en cada «Cómo llegar».</summary>
        public ModoViaje Modo
        {
            get => modo;
            set
            {
                if (modo == value) return;
                modo = value;
                preferencias?.Guardar(ClaveModo, value == ModoViaje.APie ? "apie" : "coche");
                Cambiado?.Invoke();
            }
        }

        /// <summary>Paradas hechas (no las saltadas).</summary>
        public int Hechas => hechas.Count;
        public int Total => plan.Plan.Cuenta;

        /// <summary>La parada que toca ahora (la primera sin hacer ni saltar); null sin recorrido.</summary>
        public Parada Siguiente => Activo ? Pendientes().FirstOrDefault() : null;

        /// <summary>Su número en el plan (1…); 0 sin recorrido.</summary>
        public int NumeroSiguiente
        {
            get
            {
                var s = Siguiente;
                return s == null ? 0 : ReglaPlan.IndiceDe(plan.Plan, s.Id) + 1;
            }
        }

        /// <summary>Hay otra parada pendiente además de la actual (si no, «Saltar» no tiene sentido: la saltaría y terminaría).</summary>
        public bool HayMasPendientes => Activo && Pendientes().Skip(1).Any();

        /// <summary>Una ruta del recorrido está en marcha, hacia la parada actual.</summary>
        public bool Navegando => navegandoId != null;

        public EstadoParada EstadoDe(string id)
        {
            if (!Activo) return EstadoParada.Pendiente;
            if (hechas.Contains(id)) return EstadoParada.Hecha;
            if (saltadas.Contains(id)) return EstadoParada.Saltada;
            return Siguiente?.Id == id ? EstadoParada.Ahora : EstadoParada.Pendiente;
        }

        /// <summary>Las paradas por hacer, en el orden del plan (la primera es la actual).</summary>
        public IEnumerable<Parada> Pendientes() => plan.Plan.Paradas.Where(p => !hechas.Contains(p.Id) && !saltadas.Contains(p.Id));

        // ───────────────────────── Operaciones ─────────────────────────

        /// <summary>
        /// «Empezar ruta»: empieza el recorrido por la primera parada. Hace falta un plan leído con paradas y una cuenta de
        /// cliente; ya en marcha, no cambia nada. Devuelve si hay recorrido.
        /// </summary>
        public bool Empezar()
        {
            if (Activo) return true;
            if (!plan.Activo || !plan.Leido || !plan.Hay || cuentas.Usuario == null) return false;
            uid = cuentas.Usuario.Uid;
            hechas.Clear();
            saltadas.Clear();
            porRetomar = false;
            Activo = true;
            Guardar();
            Cambiado?.Invoke();
            return true;
        }

        /// <summary>«Saltar esta parada»: la actual no se hace y pasa la siguiente; si era la última, termina el recorrido.</summary>
        public void Saltar()
        {
            var actual = Siguiente;
            if (actual == null) return;
            saltadas.Add(actual.Id);
            if (navegandoId == actual.Id) navegandoId = null;
            Avanzar();
        }

        /// <summary>«Terminar el plan»: se acaba el recorrido sin más; el plan se conserva. Sin confirmación (solo se pierde lo hecho).</summary>
        public void Terminar()
        {
            if (!Activo) return;
            Descartar();
        }

        // Tras hacer o saltar una parada: guarda y avisa; sin pendientes, el recorrido termina
        void Avanzar(int numeroHecha = 0, string idHecha = null)
        {
            if (!Pendientes().Any())
            {
                int n = hechas.Count;
                Descartar(avisar: false);
                if (n > 0) Terminado?.Invoke(n); // sin ninguna hecha (todas saltadas) no hay nada que celebrar
                Cambiado?.Invoke();
                return;
            }
            Guardar();
            if (idHecha != null) ParadaHecha?.Invoke(numeroHecha, idHecha);
            Cambiado?.Invoke();
        }

        void Descartar(bool avisar = true)
        {
            bool habia = Activo;
            Activo = false;
            hechas.Clear();
            saltadas.Clear();
            navegandoId = null;
            llegado = false;
            porRetomar = false;
            uid = null;
            preferencias?.Borrar(Clave);
            if (avisar && habia) Cambiado?.Invoke();
        }

        // ───────────────────────── El plan y la cuenta ─────────────────────────

        void AlCambiarSesion()
        {
            if (!Activo) return;
            string actual = cuentas.Usuario?.Uid;
            // Sin sesión (cerrar sesión), otra cuenta o una de negocio: el recorrido era de otra persona. Al arrancar, el tipo
            // aún puede ser desconocido: eso no descarta nada
            if (actual == null || actual != uid || cuentas.Tipo == TipoCuenta.Negocio) Descartar();
        }

        void AlCambiarPlan()
        {
            if (!Activo)
            {
                Cambiado?.Invoke(); // el chip y la tarjeta leen Total
                return;
            }
            if (!plan.Leido) return; // cambia de cuenta o espera la lectura: sin plan que mirar aún
            if (cuentas.Usuario?.Uid != uid || !plan.Activo || plan.Plan.EstaVacio) { Descartar(); return; }
            var ids = new HashSet<string>(plan.Plan.Paradas.Select(p => p.Id));
            int quitadas = hechas.RemoveAll(i => !ids.Contains(i)) + saltadas.RemoveAll(i => !ids.Contains(i));
            if (navegandoId != null && !ids.Contains(navegandoId)) navegandoId = null;
            if (!Pendientes().Any())
            {
                // Se quitó (a mano o desde otro móvil) lo que quedaba por hacer: el recorrido se acaba sin «¡Plan terminado!»,
                // que es solo para cuando se recorre la última parada
                Descartar();
                return;
            }
            if (quitadas > 0) Guardar();
            Cambiado?.Invoke();
            if (porRetomar)
            {
                porRetomar = false;
                Retomado?.Invoke(NumeroSiguiente, Total);
            }
        }

        // ───────────────────────── La navegación ─────────────────────────

        bool EsDeLaActual(Parada actual)
        {
            if (actual == null || navegacion == null) return false;
            if (!actual.EsPunto) return navegacion.LugarDestino != null && navegacion.LugarDestino.Id == actual.Id;
            return navegacion.LugarDestino == null && navegacion.PuntoDestino.HasValue
                && navegacion.PuntoDestino.Value.DistanciaMetros(actual.Posicion) <= MetrosPunto;
        }

        void AlIniciarRuta(string destino)
        {
            navegandoId = null;
            llegado = false;
            var actual = Siguiente;
            if (EsDeLaActual(actual)) { navegandoId = actual.Id; Cambiado?.Invoke(); }
        }

        void AlLlegar(string destino)
        {
            if (navegandoId != null) llegado = true;
        }

        void AlTerminarRuta(MotivoFinRuta motivo)
        {
            string id = navegandoId;
            bool llego = llegado;
            navegandoId = null;
            llegado = false;
            if (!Activo || id == null) return;
            if (!llego) { Cambiado?.Invoke(); return; } // salió antes de llegar: la parada sigue pendiente
            DarPorHecha(id);
        }

        /// <summary>
        /// Da por hecha esa parada (ya se llegó): la que llega por la navegación, o la que el usuario marca. Avisa con
        /// <see cref="ParadaHecha"/> o, si era la última, con <see cref="Terminado"/>. False si no hay recorrido o no es una
        /// parada pendiente del plan.
        /// </summary>
        public bool DarPorHecha(string id)
        {
            if (!Activo || hechas.Contains(id) || !plan.Plan.Paradas.Any(p => p.Id == id)) return false;
            int numero = ReglaPlan.IndiceDe(plan.Plan, id) + 1;
            saltadas.Remove(id);
            hechas.Add(id);
            Avanzar(numero, id);
            return true;
        }

        // ───────────────────────── Guardado en el móvil ─────────────────────────

        static string Esc(string id) => Uri.EscapeDataString(id ?? "");

        void Guardar()
        {
            if (preferencias == null) return;
            if (!Activo) { preferencias.Borrar(Clave); return; }
            preferencias.Guardar(Clave, "1|" + Esc(uid) + "|" + string.Join(",", hechas.Select(Esc)) + "|" + string.Join(",", saltadas.Select(Esc)));
        }

        void Cargar()
        {
            LeerModo();
            string texto = preferencias?.Leer(Clave);
            if (string.IsNullOrEmpty(texto)) return;
            var trozos = texto.Split('|');
            if (trozos.Length != 4 || trozos[0] != "1" || trozos[1].Length == 0) { preferencias.Borrar(Clave); return; }
            try
            {
                uid = Uri.UnescapeDataString(trozos[1]);
                hechas.Clear(); saltadas.Clear();
                hechas.AddRange(trozos[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString));
                saltadas.AddRange(trozos[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString));
                Activo = true;
                porRetomar = true;
            }
            catch (UriFormatException)
            {
                preferencias.Borrar(Clave);
            }
        }

        void LeerModo()
        {
            string m = preferencias?.Leer(ClaveModo);
            if (m == "apie") modo = ModoViaje.APie; else if (m == "coche") modo = ModoViaje.Coche;
        }

        public void Dispose()
        {
            plan.Cambiado -= AlCambiarPlan;
            cuentas.SesionCambiada -= AlCambiarSesion;
            cuentas.TipoCambiado -= AlCambiarSesion;
            if (navegacion == null) return;
            navegacion.RutaIniciada -= AlIniciarRuta;
            navegacion.HaLlegado -= AlLlegar;
            navegacion.RutaTerminada -= AlTerminarRuta;
        }
    }
}
