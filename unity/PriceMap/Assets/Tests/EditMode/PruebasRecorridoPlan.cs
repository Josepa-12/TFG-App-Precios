using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 9.3: recorrer el plan parada a parada. <see cref="RecorridoPlan"/> con un ServicioPlan y un ServicioNavegacion
    /// reales sobre falsos (GPS, rutas, almacén en memoria): una prueba por fila de la matriz (la tarjeta «entre paradas» se
    /// descartó: tras llegar solo hay un aviso y el plan queda en pausa), y la integración con ServicioVisitas (4.2).
    /// </summary>
    public class PruebasRecorridoPlan
    {
        sealed class Preferencias : IPreferencias
        {
            public readonly Dictionary<string, string> Datos = new Dictionary<string, string>();
            public string Leer(string clave) => Datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => Datos[clave] = valor;
            public void Borrar(string clave) => Datos.Remove(clave);
        }

        sealed class Gps : IUbicacion
        {
            public EstadoUbicacion Estado => EstadoUbicacion.Activa;
            public Coordenada? Posicion { get; private set; } = Punto(0);
            public float? Rumbo => null;
            public bool PuedePedirPermiso => true;
            public event Action Cambiado;
            public void Mover(double metros) { Posicion = Punto(metros); Cambiado?.Invoke(); }
            public void PedirPermiso() { }
            public void Iniciar() { }
            public void Detener() { }
            public void AbrirAjustes() { }
            public bool RutaActiva => false;
            public bool RutaSoloPrimerPlano => false;
            public Resultado<bool> IniciarRuta(string texto) => Resultado<bool>.Exito(false);
            public void ActualizarNotificacion(string texto) { }
            public void TerminarRuta() { }
        }

        sealed class Rutas : IRutas
        {
            public Task<Resultado<Ruta>> Calcular(Coordenada origen, Coordenada destino, ModoViaje modo, CancellationToken ct) =>
                Task.FromResult(Resultado<Ruta>.Exito(new Ruta(new[] { origen, destino }, 600, 120, null)));
        }

        // Todo en una línea norte-sur: a los 600, 1200 y 1800 m del origen
        static Coordenada Punto(double metros) => new Coordenada(metros / 111194.9266, 0);
        static readonly Lugar A = new Lugar("a", "Bar A", "Bar", default, Punto(600));
        static readonly Lugar B = new Lugar("b", "Cueva B", "Ocio", default, Punto(1200));
        static readonly Lugar C = new Lugar("c", "Pistas C", "Ocio", default, Punto(1800));
        static readonly Parada Mirador = Parada.DePunto("m".PadRight(20, 'm'), "Mirador", Punto(2400));

        DateTime ahora;
        Preferencias prefs;
        Gps gps;
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioNavegacion nav;
        ServicioPlan plan;
        RecorridoPlan recorrido;
        readonly List<string> avisos = new List<string>();
        int terminados = -1, cambios;

        [SetUp]
        public void Preparar()
        {
            ahora = new DateTime(2026, 12, 3, 18, 0, 0, DateTimeKind.Utc);
            prefs = new Preferencias(); gps = new Gps(); almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            avisos.Clear(); terminados = -1; cambios = 0;
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente" });
            cuentas = new ServicioCuentas(auth, null, prefs, Task.Delay, almacen);
            auth.Poner(CuentasFalsas.Ana);
            nav = new ServicioNavegacion(new ServicioUbicacion(gps, prefs), new ServicioRutas(new Rutas(), null, Task.Delay), Task.Delay, () => ahora);
            plan = new ServicioPlan(cuentas, new PlanFirestore(almacen));
            recorrido = Crear();
        }

        RecorridoPlan Crear()
        {
            var r = new RecorridoPlan(plan, cuentas, nav, prefs);
            r.ParadaHecha += (n, id) => avisos.Add("hecha " + n + " " + id);
            r.Terminado += n => terminados = n;
            r.Retomado += (n, t) => avisos.Add("retomado " + n + "/" + t);
            r.Cambiado += () => cambios++;
            r.Iniciar();
            return r;
        }

        [TearDown]
        public void Cerrar()
        {
            nav.Terminar();
            recorrido.Dispose();
            plan.Dispose();
        }

        void ConParadas(params Parada[] paradas) { foreach (var p in paradas) plan.Anadir(p); }
        static Parada L(Lugar l) => Parada.DeLugar(l.Id);

        void Navegar(Lugar lugar, double segundos = 600) =>
            nav.Empezar(new Ruta(new[] { gps.Posicion.Value, lugar.Posicion }, 600, segundos, null), lugar.Posicion, lugar.Nombre, ModoViaje.Coche, lugar);

        void NavegarAPunto(Parada p) =>
            nav.Empezar(new Ruta(new[] { gps.Posicion.Value, p.Posicion }, 600, 600, null), p.Posicion, p.Nombre, ModoViaje.Coche);

        void LlegarY(double metros) { gps.Mover(metros); Assert.IsTrue(nav.Llegado); }

        // ───────────────────────── Matriz ─────────────────────────

        [Test]
        public void Empezar_PlanDeTres_LaPrimeraEsLaActual()
        {
            ConParadas(L(A), L(B), L(C));
            Assert.IsFalse(recorrido.Activo);
            Assert.IsTrue(recorrido.Empezar());
            Assert.IsTrue(recorrido.Activo);
            Assert.AreEqual("a", recorrido.Siguiente.Id);
            Assert.AreEqual(1, recorrido.NumeroSiguiente);
            Assert.AreEqual(EstadoParada.Ahora, recorrido.EstadoDe("a"));
            Assert.AreEqual(EstadoParada.Pendiente, recorrido.EstadoDe("b"));
            Navegar(A);
            Assert.IsTrue(recorrido.Navegando, "Una ruta al lugar de la actual es la de la parada.");
        }

        [Test]
        public void Empezar_SinParadasOConUnNegocio_NoEmpieza()
        {
            Assert.IsFalse(recorrido.Empezar());
            ConParadas(L(A));
            auth.Poner(null);
            Assert.IsFalse(recorrido.Empezar(), "Sin sesión no hay plan.");
            Assert.IsFalse(recorrido.Activo);
        }

        [Test]
        public void Llegar_Finalizar_ParadaHecha_YElPlanQuedaEnPausa()
        {
            ConParadas(L(A), L(B), L(C));
            recorrido.Empezar();
            Navegar(A);
            LlegarY(600);
            CollectionAssert.IsEmpty(avisos, "Aún no: hasta «Finalizar ruta».");
            nav.Finalizar();
            CollectionAssert.AreEqual(new[] { "hecha 1 a" }, avisos);
            Assert.AreEqual(EstadoParada.Hecha, recorrido.EstadoDe("a"));
            Assert.AreEqual("b", recorrido.Siguiente.Id);
            Assert.AreEqual(2, recorrido.NumeroSiguiente);
            Assert.IsFalse(nav.Activa, "No arranca sola la siguiente.");
            Assert.IsTrue(recorrido.Activo);
        }

        [Test]
        public void Continuar_NavegarALaSegunda_Y_Saltar_PasaALaTercera()
        {
            ConParadas(L(A), L(B), L(C));
            recorrido.Empezar();
            Navegar(A); LlegarY(600); nav.Finalizar();
            Navegar(B);
            Assert.IsTrue(recorrido.Navegando);
            nav.Terminar(); // sale antes de llegar
            Assert.AreEqual("b", recorrido.Siguiente.Id, "Salir antes de llegar no la da por hecha.");
            recorrido.Saltar();
            Assert.AreEqual(EstadoParada.Saltada, recorrido.EstadoDe("b"));
            Assert.AreEqual("c", recorrido.Siguiente.Id);
            Assert.AreEqual(3, recorrido.NumeroSiguiente);
            Assert.IsFalse(recorrido.HayMasPendientes, "Solo queda la última: no se puede saltar.");
        }

        [Test]
        public void Ultima_Termina_ConLasHechasContadas_YElPlanSeConserva()
        {
            ConParadas(L(A), L(B), L(C));
            recorrido.Empezar();
            Navegar(A); LlegarY(600); nav.Finalizar();
            recorrido.Saltar(); // B
            Navegar(C); LlegarY(1800); nav.Finalizar();
            Assert.AreEqual(2, terminados, "Las saltadas no cuentan.");
            Assert.IsFalse(recorrido.Activo);
            Assert.AreEqual(3, plan.Cuenta, "El plan se conserva.");
            CollectionAssert.AreEqual(new[] { "hecha 1 a" }, avisos, "La última no da «Parada N hecha»: sale «¡Plan terminado!».");
            Assert.IsNull(prefs.Leer(RecorridoPlan.Clave));
        }

        [Test]
        public void SaltarLaUltimaPendiente_Termina()
        {
            ConParadas(L(A));
            recorrido.Empezar();
            recorrido.Saltar();
            Assert.AreEqual(-1, terminados, "Sin ninguna hecha no hay «¡Plan terminado!».");
            Assert.IsFalse(recorrido.Activo);
        }

        [Test]
        public void QuitarLaUltimaPendiente_ConElRestoSaltado_AcabaSinPlanTerminado()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            recorrido.Saltar(); // A
            plan.Quitar("b");
            Assert.IsFalse(recorrido.Activo);
            Assert.AreEqual(-1, terminados);
            Assert.IsNull(prefs.Leer(RecorridoPlan.Clave));
        }

        [Test]
        public void QuitarLoQueQuedaPorHacer_AunConAlgunaHecha_NoDisparaPlanTerminado()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            Navegar(A); LlegarY(600); nav.Finalizar();
            plan.Quitar("b");
            Assert.IsFalse(recorrido.Activo);
            Assert.AreEqual(-1, terminados, "Quitar a mano no es recorrer la última.");
        }

        [Test]
        public void CerrarLaApp_EntreParadas_AlAbrirRetomaLaDosDeTres()
        {
            ConParadas(L(A), L(B), L(C));
            recorrido.Empezar();
            Navegar(A); LlegarY(600); nav.Finalizar();
            recorrido.Dispose();
            plan.Dispose();
            avisos.Clear();
            plan = new ServicioPlan(cuentas, new PlanFirestore(almacen)); // la app se abre otra vez
            recorrido = Crear();
            Assert.IsTrue(recorrido.Activo);
            CollectionAssert.AreEqual(new[] { "retomado 2/3" }, avisos);
            Assert.AreEqual("b", recorrido.Siguiente.Id);
            Assert.AreEqual(EstadoParada.Hecha, recorrido.EstadoDe("a"));
            Assert.IsFalse(nav.Activa, "No navega sola.");
            plan.Personas(3); // otro cambio del plan: no se vuelve a avisar
            Assert.AreEqual(1, avisos.Count);
        }

        [Test]
        public void AlArrancar_ConElPlanSinLeer_NoSeDescartaNada()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            recorrido.Dispose(); plan.Dispose();
            auth.Poner(null);
            plan = new ServicioPlan(cuentas, new PlanFirestore(almacen));
            recorrido = Crear();
            Assert.IsTrue(recorrido.Activo, "El recorrido guardado espera a que llegue el plan.");
            Assert.IsNotNull(prefs.Leer(RecorridoPlan.Clave));
            auth.Poner(CuentasFalsas.Ana); // llega la sesión y, con ella, el plan
            Assert.IsTrue(recorrido.Activo);
            CollectionAssert.AreEqual(new[] { "retomado 1/2" }, avisos);
        }

        [Test]
        public void CerrarSesion_Y_VaciarElPlan_Descartan()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            auth.Poner(null);
            Assert.IsFalse(recorrido.Activo, "Cerrar sesión descarta el recorrido.");
            Assert.IsNull(prefs.Leer(RecorridoPlan.Clave));
            auth.Poner(CuentasFalsas.Ana);
            Assert.IsTrue(recorrido.Empezar());
            plan.Vaciar();
            Assert.IsFalse(recorrido.Activo, "Sin paradas no hay recorrido.");
            Assert.IsNull(prefs.Leer(RecorridoPlan.Clave));
        }

        [Test]
        public void OtraCuenta_NoHeredaElRecorridoGuardado()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            recorrido.Dispose(); plan.Dispose();
            auth.Poner(null);
            almacen.Poner("usuarios/otra", new Dictionary<string, object> { ["tipo"] = "cliente", ["plan"] = new Dictionary<string, object>
                { ["personas"] = 1L, ["paradas"] = new List<object> { new Dictionary<string, object> { ["lugarId"] = "a", ["conceptos"] = new List<object>() } } } });
            plan = new ServicioPlan(cuentas, new PlanFirestore(almacen));
            recorrido = Crear();
            Assert.IsTrue(recorrido.Activo, "Aún no se sabe de quién es el plan.");
            auth.Poner(new UsuarioCuenta("otra", "Otra", "otra@example.com"));
            Assert.AreEqual(1, plan.Cuenta);
            Assert.IsFalse(recorrido.Activo);
            Assert.IsNull(prefs.Leer(RecorridoPlan.Clave));
            CollectionAssert.IsEmpty(avisos);
        }

        // ───────────────────────── El plan cambia a mitad ─────────────────────────

        [Test]
        public void QuitarLaActual_LaSiguientePendienteEsLaActual()
        {
            ConParadas(L(A), L(B), L(C));
            recorrido.Empezar();
            plan.Quitar("a");
            Assert.AreEqual("b", recorrido.Siguiente.Id);
            Assert.AreEqual(1, recorrido.NumeroSiguiente, "Cuenta por la posición en el plan de ahora.");
            Assert.AreEqual(2, recorrido.Total);
        }

        [Test]
        public void QuitarUnaHecha_SeOlvida_YQuitarLoQueQuedaPorHacer_Termina()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            Navegar(A); LlegarY(600); nav.Finalizar();
            plan.Quitar("a");
            Assert.AreEqual(0, recorrido.Hechas);
            Assert.IsTrue(recorrido.Activo);
            plan.Quitar("b");
            Assert.IsFalse(recorrido.Activo);
            Assert.AreEqual(-1, terminados);
        }

        [Test]
        public void ReordenarYAnadir_NoRompenElRecorrido()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            Navegar(A); LlegarY(600); nav.Finalizar();
            plan.Anadir(L(C));
            plan.Subir("c"); // c pasa a ser la 2.ª: [a, c, b]
            Assert.AreEqual("c", recorrido.Siguiente.Id);
            Assert.AreEqual(2, recorrido.NumeroSiguiente);
            Assert.AreEqual(EstadoParada.Hecha, recorrido.EstadoDe("a"));
        }

        [Test]
        public void RutaAOtroLugar_NoCuentaComoLaDeLaParada()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            Navegar(B); LlegarY(1200); nav.Finalizar();
            Assert.IsEmpty(avisos);
            Assert.AreEqual("a", recorrido.Siguiente.Id);
        }

        [Test]
        public void LlegadaQueSeCierraSola_ALosSesentaSegundos_CuentaComoHecha()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            Navegar(A); LlegarY(600);
            ahora = ahora.AddSeconds(ParametrosNegocio.LlegadaCierreSegundos + 1);
            nav.Comprobar();
            Assert.IsFalse(nav.Activa);
            CollectionAssert.AreEqual(new[] { "hecha 1 a" }, avisos);
        }

        [Test]
        public void IniciarOtraRutaTrasLlegar_LaParadaYaEstabaHecha()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            Navegar(A); LlegarY(600);
            Navegar(B); // termina la de A como Manual, pero ya había llegado
            CollectionAssert.AreEqual(new[] { "hecha 1 a" }, avisos);
            Assert.IsTrue(recorrido.Navegando, "La nueva es la de la actual (B).");
        }

        [Test]
        public void ParadaDePunto_SeNavegaASuCoordenada()
        {
            ConParadas(Mirador, L(A));
            recorrido.Empezar();
            NavegarAPunto(Mirador);
            Assert.IsTrue(recorrido.Navegando);
            gps.Mover(2400); Assert.IsTrue(nav.Llegado); nav.Finalizar();
            CollectionAssert.AreEqual(new[] { "hecha 1 " + Mirador.Id }, avisos);
            Assert.AreEqual("a", recorrido.Siguiente.Id);
        }

        // ───────────────────────── Modo y guardado ─────────────────────────

        [Test]
        public void Modo_SeGuardaYSeRecuerda()
        {
            Assert.AreEqual(ModoViaje.Coche, recorrido.Modo);
            recorrido.Modo = ModoViaje.APie;
            Assert.AreEqual("apie", prefs.Leer(RecorridoPlan.ClaveModo));
            recorrido.Dispose();
            recorrido = Crear();
            Assert.AreEqual(ModoViaje.APie, recorrido.Modo);
        }

        [Test]
        public void Terminar_AcabaSinTocarElPlan_YBorraLoGuardado()
        {
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            Assert.IsNotNull(prefs.Leer(RecorridoPlan.Clave));
            recorrido.Terminar();
            Assert.IsFalse(recorrido.Activo);
            Assert.AreEqual(2, plan.Cuenta);
            Assert.IsNull(prefs.Leer(RecorridoPlan.Clave));
            Assert.AreEqual(-1, terminados, "Terminar a mano no es «¡Plan terminado!».");
        }

        [Test]
        public void GuardadoIlegible_SeIgnoraYSeBorra()
        {
            prefs.Guardar(RecorridoPlan.Clave, "basura");
            recorrido.Dispose();
            recorrido = Crear();
            Assert.IsFalse(recorrido.Activo);
            Assert.IsNull(prefs.Leer(RecorridoPlan.Clave));
        }

        // ───────────────────────── Visitas (4.2) ─────────────────────────

        string RutaVisita(string lugar) => "usuarios/falsa/visitas/" + lugar + "_20261203";
        int Visitas => almacen.Escrituras.Count(e => e.ruta.Contains("/visitas/"));
        // Una visita puede escribirse dos veces (se crea y luego cambia de estado): cuentan los documentos
        int VisitasDistintas => almacen.Escrituras.Where(e => e.ruta.Contains("/visitas/")).Select(e => e.ruta).Distinct().Count();

        [Test]
        public void Visita_ParadaConPrecios_RestanteDeCincoMinutos_CreaSuVisita()
        {
            using var visitas = new ServicioVisitas(nav, cuentas, new VisitasAlmacen(almacen), prefs, () => ahora);
            ConParadas(L(A), L(B));
            recorrido.Empezar();
            Navegar(A, 600);
            Assert.AreEqual(0, Visitas);
            gps.Mover(301); // quedan ~299 m: bajo los 5 minutos
            Assert.AreEqual(1, VisitasDistintas);
            Assert.AreEqual(RutaVisita("a"), almacen.Escrituras.Last(e => e.ruta.Contains("/visitas/")).ruta);
            gps.Mover(600); nav.Finalizar();
            Assert.AreEqual(1, VisitasDistintas, "Sin código especial: una sola visita, la de la ruta de la parada.");
            Assert.AreEqual("b", recorrido.Siguiente.Id);
        }

        [Test]
        public void Visita_ParadaDePunto_NoCreaVisita()
        {
            using var visitas = new ServicioVisitas(nav, cuentas, new VisitasAlmacen(almacen), prefs, () => ahora);
            ConParadas(Mirador, L(A));
            recorrido.Empezar();
            NavegarAPunto(Mirador);
            gps.Mover(2300); gps.Mover(2400);
            Assert.IsTrue(nav.Llegado);
            Assert.AreEqual(0, Visitas);
            nav.Finalizar();
            Assert.AreEqual("a", recorrido.Siguiente.Id);
        }
    }
}
