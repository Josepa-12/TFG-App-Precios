using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.Adaptadores.Firebase;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Historia 4.9, parte 2: aportes en cola tras reiniciar. Parcial de <see cref="PruebasAportes"/>.</summary>
    public partial class PruebasAportes
    {
        const string IdCola = "a1b2c3d4e5f6g7h8i9j0";
        static string RutaCopia(string id, string uid = Uid) => "usuarios/" + uid + "/aportes/" + id;

        static Dictionary<string, object> CopiaFija(int importe = 1450) => new Dictionary<string, object>
        {
            ["lugarId"] = "clinica-areas", ["conceptoId"] = "consulta", ["forma"] = "fijo", ["importeCent"] = importe,
            ["creado"] = DateTime.UtcNow, ["visitaId"] = "clinica-areas_20261201",
        };
        static Dictionary<string, object> CopiaTramo(int min, int? max) => new Dictionary<string, object>
        {
            ["lugarId"] = "bar-pepe", ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = min,
            ["maxCent"] = max, ["creado"] = DateTime.UtcNow, ["visitaId"] = "bar-pepe_20261201",
        };

        // La app vuelve a abrirse: el servicio nace con lo que haya en la copia del móvil
        (ServicioAportes s, Avisos49 avisos) Reiniciar(IAportes cola = null)
        {
            aportes = new ServicioAportes(cuentas, servicio, cola ?? new AportesFirestore(almacen),
                _ => PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()), () => ahora);
            return (aportes, new Avisos49(aportes));
        }

        [Test] public void Reinicio_AbrirConCola_SinAvisoYEnPendientes()
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija());
            var (s, a) = Reiniciar();
            Assert.AreEqual(IdCola, s.Pendientes.Single().Id);
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count);
        }

        [Test] public void Reinicio_SePublica_UnAvisoConElAporteRehecho()
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija(1450));
            var (s, a) = Reiniciar();
            almacen.Confirmar(RutaCopia(IdCola));
            var aporte = a.Publicados.Single();
            Assert.AreEqual(IdCola, aporte.Id); Assert.AreEqual("clinica-areas", aporte.LugarId);
            Assert.AreEqual("consulta", aporte.ConceptoId); Assert.AreEqual(1450, aporte.ImporteCent);
            Assert.False(aporte.EsTramo); Assert.AreEqual("", aporte.Tipo);
            Assert.AreEqual(0, s.Pendientes.Count); Assert.AreEqual(0, a.Rechazados.Count);
            // Otra foto con el mismo documento: ningún aviso más
            almacen.Poner(RutaCopia(IdCola), CopiaFija(1450));
            Assert.AreEqual(1, a.Publicados.Count);
        }

        [Test] public void Reinicio_SeRechaza_AvisoSinTocarLaVisita()
        {
            Poner(IdHoy, ahora.AddHours(-2), "pendiente");
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija());
            var (s, a) = Reiniciar();
            int escrituras = almacen.Escrituras.Count;
            almacen.Poner(RutaCopia(IdCola), null);
            Assert.AreEqual(IdCola, a.Rechazados.Single().aporte.Id);
            Assert.AreEqual(ErroresServidor.Desconocido, a.Rechazados.Single().error);
            Assert.AreEqual(0, a.Publicados.Count); Assert.AreEqual(0, s.Pendientes.Count);
            Assert.AreEqual(escrituras, almacen.Escrituras.Count); Assert.AreEqual("pendiente", Estado(IdHoy));
        }

        [TestCase(false)] [TestCase(true)]
        public void Reinicio_YaConfirmadosOSinConexion_NingunAviso(bool soloCopia)
        {
            // Sin conexión toda la lectura viene de la copia (DelMovil), pero ninguno está por enviar
            almacen.SoloCopia = soloCopia;
            almacen.Poner(RutaCopia(IdCola), CopiaFija());
            almacen.Poner(RutaCopia("b1b2c3d4e5f6g7h8i9j0"), CopiaFija(900));
            var (s, a) = Reiniciar();
            Assert.AreEqual(0, s.Pendientes.Count);
            almacen.Poner(RutaCopia(IdCola), null);
            almacen.Confirmar(RutaCopia("b1b2c3d4e5f6g7h8i9j0"));
            almacen.Poner(RutaCopia("b1b2c3d4e5f6g7h8i9j0"), CopiaFija(900));
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count); Assert.AreEqual(0, s.Pendientes.Count);
        }

        [TestCase(true)] [TestCase(false)]
        public async Task Reinicio_MismaSesion_UnSoloAviso(bool publicado)
        {
            var (s, respuesta, a) = SinConexion();
            s.HasIdo(true); await s.Confirmar(); var aporte = s.Pendientes.Single();
            // La escucha ve la copia por enviar del mismo aporte: no lo toma
            almacen.PonerPendiente(RutaCopia(aporte.Id), CopiaFija(aporte.ImporteCent));
            Assert.AreSame(aporte, s.Pendientes.Single());
            respuesta.SetResult(publicado ? Resultado<bool>.Exito(true) : Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            await Task.Yield(); await Task.Yield();
            // Firestore confirma o deshace después, y aún llega otra foto con él por enviar
            if (publicado) { almacen.PonerPendiente(RutaCopia(aporte.Id), CopiaFija(aporte.ImporteCent)); almacen.Confirmar(RutaCopia(aporte.Id)); }
            else { almacen.PonerPendiente(RutaCopia(aporte.Id), CopiaFija(aporte.ImporteCent)); almacen.Poner(RutaCopia(aporte.Id), null); }
            Assert.AreEqual(publicado ? 1 : 0, a.Publicados.Count); Assert.AreEqual(publicado ? 0 : 1, a.Rechazados.Count);
            Assert.AreEqual(0, s.Pendientes.Count);
        }

        [TestCase(2000, 3000)] [TestCase(5000, null)]
        public void Reinicio_Tramo_ElEventoLlevaElTramo(int min, int? max)
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaTramo(min, max));
            var (_, a) = Reiniciar();
            almacen.Confirmar(RutaCopia(IdCola));
            var aporte = a.Publicados.Single();
            Assert.True(aporte.EsTramo); Assert.AreEqual(min, aporte.MinCent); Assert.AreEqual(max, aporte.MaxCent);
            Assert.AreEqual("bar-pepe", aporte.LugarId); Assert.AreEqual(TramoGasto.ConceptoGasto, aporte.ConceptoId);
        }

        [Test] public void Reinicio_CambioDeCuenta_EscuchaParadaSinAvisos()
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija());
            var (s, a) = Reiniciar();
            int escuchando = almacen.Escuchando;
            auth.Poner(null);
            Assert.AreEqual(0, s.Pendientes.Count); Assert.Less(almacen.Escuchando, escuchando);
            var otra = new UsuarioCuenta("otra", "Bea", "bea@example.com", conGoogle: true);
            almacen.Poner("usuarios/otra", new Dictionary<string, object> { ["tipo"] = "cliente" });
            auth.Poner(otra);
            Assert.True(cuentas.EsCliente); Assert.AreEqual(0, s.Pendientes.Count);
            almacen.Confirmar(RutaCopia(IdCola));
            almacen.Poner(RutaCopia(IdCola), null);
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count);
        }

        [Test] public void Reinicio_SinSerCliente_NoEscucha()
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija());
            auth.Poner(null);
            almacen.Poner("usuarios/" + Uid, new Dictionary<string, object> { ["tipo"] = "negocio" });
            auth.Poner(CuentasFalsas.Ana);
            var (s, a) = Reiniciar();
            Assert.False(cuentas.EsCliente); Assert.AreEqual(0, s.Pendientes.Count);
            almacen.Confirmar(RutaCopia(IdCola));
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count);
        }

        [Test] public void Reinicio_Dispose_SueltaLaEscucha()
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija());
            var (s, a) = Reiniciar();
            int escuchando = almacen.Escuchando;
            s.Dispose(); aportes = null;
            Assert.AreEqual(escuchando - 1, almacen.Escuchando);
            almacen.Confirmar(RutaCopia(IdCola));
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count);
        }

        /// <summary>IAportes que escucha de verdad y deja provocar un fallo de la escucha.</summary>
        sealed class ColaQueFalla : IAportes
        {
            readonly AportesFirestore interior;
            public bool FallarAlEmpezar;
            public int Escuchas;
            public Aporte Ultimo;
            Action<Resultado<IReadOnlyList<CopiaAporte>>> aviso;
            public ColaQueFalla(IAlmacen almacen) { interior = new AportesFirestore(almacen); }
            public Task<Resultado<bool>> Crear(string uid, Visita visita, Aporte aporte) { Ultimo = aporte; return interior.Crear(uid, visita, aporte); }
            public Task<Resultado<bool>> Valorar(string uid, Visita visita, Valoracion valoracion) => interior.Valorar(uid, visita, valoracion);
            public IDisposable EscucharPendientes(string uid, Action<Resultado<IReadOnlyList<CopiaAporte>>> alCambiar)
            {
                aviso = alCambiar; Escuchas++;
                if (FallarAlEmpezar) { alCambiar(Resultado<IReadOnlyList<CopiaAporte>>.Fallo(ErroresServidor.SinPermiso)); return null; }
                return interior.EscucharPendientes(uid, alCambiar);
            }
            public void Fallar() => aviso(Resultado<IReadOnlyList<CopiaAporte>>.Fallo(ErroresServidor.Desconocido));
        }

        [Test] public void Reinicio_FalloDeEscucha_SinAvisosNiErrores()
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija());
            var cola = new ColaQueFalla(almacen);
            var (s, a) = Reiniciar(cola);
            Assert.AreEqual(1, s.Pendientes.Count);
            cola.Fallar();
            Assert.AreEqual(0, s.Pendientes.Count);
            almacen.Confirmar(RutaCopia(IdCola));
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count);
            Assert.IsNull(s.Error);
        }

        [Test] public void Reinicio_TrasElFallo_OtraSesionVuelveAEscuchar()
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija());
            var cola = new ColaQueFalla(almacen);
            var (s, a) = Reiniciar(cola);
            cola.Fallar(); Assert.AreEqual(0, s.Pendientes.Count);
            auth.Poner(CuentasFalsas.Ana); // misma cuenta: otro aviso de sesión
            Assert.AreEqual(2, cola.Escuchas); Assert.AreEqual(IdCola, s.Pendientes.Single().Id);
            almacen.Confirmar(RutaCopia(IdCola));
            Assert.AreEqual(1, a.Publicados.Count);
        }

        [Test] public void Reinicio_MismaCuentaOtraVez_SiguenEnPendientes()
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija());
            var (s, a) = Reiniciar();
            var vistos = new List<int>(); s.Cambiado += () => vistos.Add(s.Pendientes.Count);
            auth.Poner(CuentasFalsas.Ana);
            Assert.AreEqual(IdCola, s.Pendientes.Single().Id);
            Assert.IsNotEmpty(vistos); Assert.AreEqual(1, vistos.Last(), "El último Cambiado ya ve el aporte repuesto.");
            almacen.Confirmar(RutaCopia(IdCola));
            Assert.AreEqual(1, a.Publicados.Count); Assert.AreEqual(0, a.Rechazados.Count);
        }

        // Pregunta abierta con un IAportes que deja ver el aporte que se envía
        (ServicioAportes s, ColaQueFalla cola, Avisos49 avisos) AbrirConCola(Func<int, Task> esperar)
        {
            var cola = new ColaQueFalla(almacen);
            aportes = new ServicioAportes(cuentas, servicio, cola, _ => PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()),
                () => ahora, esperar);
            Poner(IdHoy, ahora.AddHours(-2), "pendiente");
            Assert.True(servicio.AbrirPregunta(IdHoy));
            return (aportes, cola, new Avisos49(aportes));
        }

        [Test] public async Task Reinicio_EnvioEnLaEspera_NoLoTomaLaCola()
        {
            // La espera no vence nunca: el envío responde dentro de ella
            var (s, cola, a) = AbrirConCola(_ => new TaskCompletionSource<bool>().Task);
            almacen.ResponderLote = () =>
            {
                almacen.PonerPendiente(RutaCopia(cola.Ultimo.Id), CopiaFija(cola.Ultimo.ImporteCent));
                return Task.FromResult(Resultado<bool>.Exito(true));
            };
            s.HasIdo(true); await s.Confirmar();
            var id = cola.Ultimo.Id;
            Assert.AreEqual(0, s.Pendientes.Count);
            // Foto atrasada con la copia aún por enviar, y luego la confirmación
            almacen.PonerPendiente(RutaCopia(id), CopiaFija(cola.Ultimo.ImporteCent));
            Assert.AreEqual(0, s.Pendientes.Count);
            almacen.Confirmar(RutaCopia(id));
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count); Assert.AreEqual(0, s.Pendientes.Count);
        }

        [Test] public async Task Reinicio_EsperaVencidaConLaCopiaVista_UnAviso()
        {
            var (s, cola, a) = AbrirConCola(_ => Task.CompletedTask);
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderLote = () =>
            {
                almacen.PonerPendiente(RutaCopia(cola.Ultimo.Id), CopiaFija(cola.Ultimo.ImporteCent));
                return respuesta.Task;
            };
            s.HasIdo(true); await s.Confirmar();
            var id = cola.Ultimo.Id;
            Assert.AreEqual(id, s.Pendientes.Single().Id);
            respuesta.SetResult(Resultado<bool>.Exito(true)); await Task.Yield(); await Task.Yield();
            almacen.Confirmar(RutaCopia(id));
            Assert.AreEqual(1, a.Publicados.Count); Assert.AreEqual(0, a.Rechazados.Count); Assert.AreEqual(0, s.Pendientes.Count);
        }

        [TestCase(true)] [TestCase(false)]
        public async Task Reinicio_BorrandoCuenta_SinAvisos(bool confirmada)
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija());
            var (s, a) = Reiniciar();
            Assert.AreEqual(1, s.Pendientes.Count);
            var confirmacion = new TaskCompletionSource<Resultado<bool>>();
            auth.ResponderConfirmar = (_, __) => confirmacion.Task;
            var borrado = cuentas.BorrarCuenta("clave"); Assert.True(cuentas.Borrando);
            if (confirmada) almacen.Confirmar(RutaCopia(IdCola)); else almacen.Poner(RutaCopia(IdCola), null);
            Assert.AreEqual(0, a.Publicados.Count); Assert.AreEqual(0, a.Rechazados.Count);
            confirmacion.SetResult(Resultado<bool>.Fallo(ErroresCuenta.Cancelado)); await borrado;
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count);
        }

        [Test] public void Reinicio_TramoAbiertoSinClaveMax_Avisa()
        {
            var copia = CopiaTramo(5000, null); copia.Remove("maxCent");
            almacen.PonerPendiente(RutaCopia(IdCola), copia);
            var (_, a) = Reiniciar();
            almacen.Confirmar(RutaCopia(IdCola));
            var aporte = a.Publicados.Single();
            Assert.True(aporte.EsTramo); Assert.AreEqual(5000, aporte.MinCent); Assert.IsNull(aporte.MaxCent);
        }

        [Test] public void Reinicio_FalloAlEmpezar_NadaSeRompe()
        {
            almacen.PonerPendiente(RutaCopia(IdCola), CopiaFija());
            var (s, a) = Reiniciar(new ColaQueFalla(almacen) { FallarAlEmpezar = true });
            Assert.AreEqual(0, s.Pendientes.Count);
            almacen.Confirmar(RutaCopia(IdCola));
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count);
        }

        [Test] public void Reinicio_CopiaIlegible_NoEntra()
        {
            var rara = CopiaFija(); rara["forma"] = "rango";
            almacen.PonerPendiente(RutaCopia(IdCola), rara);
            var (s, a) = Reiniciar();
            Assert.AreEqual(0, s.Pendientes.Count);
            almacen.Poner(RutaCopia(IdCola), null);
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count);
        }
    }
}
