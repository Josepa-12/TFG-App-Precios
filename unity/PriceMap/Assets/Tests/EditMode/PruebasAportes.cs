using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Adaptadores.Datos;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Historia 4.4, parte 1: confirmar lo que pagué (lógica).</summary>
    public partial class PruebasAportes
    {
        sealed class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }
        sealed class Gps : IUbicacion
        {
            public EstadoUbicacion Estado => EstadoUbicacion.Activa;
            public Coordenada? Posicion { get; private set; } = Punto(0);
            public float? Rumbo => null;
            public bool PuedePedirPermiso => true;
            public event Action Cambiado { add { } remove { } }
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
        sealed class Avisos : INotificaciones
        {
            public EstadoNotificaciones Estado { get; set; } = EstadoNotificaciones.Concedido;
            public event Action Cambiado { add { } remove { } }
            public void PedirPermiso() { }
            public readonly List<(string id, string titulo, string texto, DateTime cuando, string datos)> Programadas =
                new List<(string, string, string, DateTime, string)>();
            public readonly List<string> Canceladas = new List<string>();
            public string Abierta;
            public void Programar(string id, string titulo, string texto, DateTime cuando, string datos) =>
                Programadas.Add((id, titulo, texto, cuando, datos));
            public void Cancelar(string id) => Canceladas.Add(id);
            public int Todas;
            public void CancelarTodas() => Todas++;
            public string TomarAbierta() { var d = Abierta; Abierta = null; return d; }
        }

        static Coordenada Punto(double metros) => new Coordenada(metros / 111194.9266, 0);

        DateTime ahora;
        Preferencias prefs;
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioNavegacion nav;
        ServicioVisitas servicio;
        Avisos avisos;

        const string Uid = "falsa";
        string IdHoy => "clinica-areas_" + ahora.ToString("yyyyMMdd");
        string Ruta(string id) => "usuarios/" + Uid + "/visitas/" + id;

        [SetUp] public void Preparar()
        {
            // Los documentos que escribe el servicio llevan la hora real (HoraServidor en memoria): «ahora» parte de ella
            ahora = DateTime.UtcNow;
            prefs = new Preferencias(); almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas(); avisos = new Avisos();
            almacen.Poner("usuarios/" + Uid, new Dictionary<string, object> { ["tipo"] = "cliente" });
            cuentas = new ServicioCuentas(auth, null, prefs, Task.Delay, almacen);
            auth.Poner(CuentasFalsas.Ana);
            nav = new ServicioNavegacion(new ServicioUbicacion(new Gps(), prefs), new ServicioRutas(new Rutas(), null, Task.Delay),
                Task.Delay, () => ahora);
            Crear();
        }
        void Crear()
        {
            servicio?.Dispose();
            servicio = new ServicioVisitas(nav, cuentas, new VisitasAlmacen(almacen), prefs, () => ahora, avisos,
                lugar => "¿Qué tal en " + lugar + "?", () => "Cuéntanos cuánto pagaste y gana monedas.");
        }
        [TearDown] public void Cerrar() { aportes?.Dispose(); servicio.Dispose(); nav.Terminar(); }

        void Poner(string id, DateTime creado, string estado = "nueva", bool aporte = false, string uid = Uid) =>
            almacen.Poner("usuarios/" + uid + "/visitas/" + id, new Dictionary<string, object>
            {
                ["lugarId"] = id.Substring(0, id.LastIndexOf('_')), ["creado"] = creado,
                ["aporteHecho"] = aporte, ["estado"] = estado,
            });
        object Estado(string id) => almacen.Leer(Ruta(id)).Result.Valor.Campos["estado"];

        // ── Filas de la matriz ──

        ServicioAportes aportes;
        ServicioAportes Abrir(Lugar lugar, Func<int, Task> esperar = null, ICatalogoConceptos catalogo = null)
        {
            aportes = new ServicioAportes(cuentas, servicio, new AportesFirestore(almacen), _ => lugar, () => ahora, esperar, catalogo);
            Poner(IdHoy, ahora.AddHours(-2), "pendiente");
            Assert.True(servicio.AbrirPregunta(IdHoy));
            return aportes;
        }
        [Test] public async Task ConfirmarVariante_LoteAnonimoExacto_Eventos_YVisitaRespondida()
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto(variante: true)));
            int respondidas = 0, creados = 0; Aporte aporte = null;
            s.PreguntaRespondida += _ => respondidas++; s.AporteCreado += a => { creados++; aporte = a; };
            s.HasIdo(true); s.Elegir("sesion@con-bono"); await s.Confirmar(); await s.Confirmar();
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.IsNull(servicio.PreguntaAbierta);
            Assert.AreEqual(1, respondidas); Assert.AreEqual(1, creados); Assert.AreEqual("confirmacion", aporte.Tipo);
            Assert.AreEqual(4, almacen.Escrituras.Count);
            var publico = almacen.Escrituras[0]; var privado = almacen.Escrituras[1]; var visita = almacen.Escrituras[2];
            CollectionAssert.AreEquivalent(new[] { "lugarId", "conceptoId", "forma", "importeCent", "creado" }, publico.campos.Keys);
            Assert.AreEqual("sesion@con-bono", publico.campos["conceptoId"]); Assert.AreEqual(4000, publico.campos["importeCent"]);
            Assert.AreEqual("fijo", publico.campos["forma"]);
            Assert.AreSame(HoraServidor.Ahora, publico.campos["creado"]); Assert.AreEqual(IdHoy, privado.campos["visitaId"]);
            Assert.AreEqual(aporte.Id, visita.campos["aporteId"]); Assert.AreEqual("respondida", Estado(IdHoy));
        }
        [TestCase(true, "respondida", PasoPregunta.Gracias)] [TestCase(false, "descartada", PasoPregunta.GraciasNoFui)]
        public void SinConceptosONoFui_SinAporte(bool si, string estado, PasoPregunta paso)
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar()); s.HasIdo(si);
            Assert.AreEqual(estado, Estado(IdHoy)); Assert.AreEqual(paso, s.Flujo.Paso);
            Assert.AreEqual(1, almacen.Escrituras.Count); Assert.IsNull(servicio.PreguntaAbierta);
        }
        [Test] public void AtrasPrimero_Aplaza()
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar()); int eventos = 0; s.PreguntaAplazada += _ => eventos++;
            s.Atras(); Assert.AreEqual(1, eventos); Assert.IsNull(servicio.PreguntaAbierta); Assert.AreEqual("pendiente", Estado(IdHoy));
        }
        [TestCase(PasoPregunta.HasIdo)] [TestCase(PasoPregunta.QueUsaste)] [TestCase(PasoPregunta.TeCosto)] [TestCase(PasoPregunta.OtroPrecio)]
        public void MasTarde_CierraYPreservaPendiente(PasoPregunta paso)
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto(variante: true)));
            if (paso != PasoPregunta.HasIdo) s.HasIdo(true);
            if (paso == PasoPregunta.TeCosto || paso == PasoPregunta.OtroPrecio) s.Elegir("sesion");
            if (paso == PasoPregunta.OtroPrecio) s.OtroPrecio();
            s.MasTarde(); Assert.IsNull(servicio.PreguntaAbierta); Assert.IsNull(s.Flujo); Assert.AreEqual("pendiente", Estado(IdHoy));
        }
        [TestCase(ErroresServidor.SinPermiso)] [TestCase(ErroresServidor.CuotaAgotada)]
        public async Task Error_NoCreaAporte(string error)
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()));
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(error));
            s.HasIdo(true); await s.Confirmar();
            Assert.AreEqual(PasoPregunta.TeCosto, s.Flujo.Paso);
            Assert.AreEqual(error == ErroresServidor.SinPermiso ? ServicioAportes.VisitaSinRespuestas : error, s.Error);
            Assert.AreEqual(error == ErroresServidor.SinPermiso ? "descartada" : "pendiente", Estado(IdHoy));
            Assert.False(almacen.Escrituras.Any(e => e.ruta.Contains("/aportes/")));
        }
        [Test] public async Task SinRespuesta_GraciasALos8s_LoteSigueVivo()
        {
            var plazo = new TaskCompletionSource<bool>(); var respuesta = new TaskCompletionSource<Resultado<bool>>(); int msEspera = 0;
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()), ms => { msEspera = ms; return plazo.Task; });
            almacen.ResponderLote = () => respuesta.Task; s.HasIdo(true); var confirmar = s.Confirmar();
            Assert.False(confirmar.IsCompleted); Assert.AreEqual(8000, msEspera); plazo.SetResult(true); await confirmar;
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.False(respuesta.Task.IsCompleted);
            respuesta.SetResult(Resultado<bool>.Exito(true)); await Task.Yield();
            Assert.AreEqual("respondida", Estado(IdHoy)); Assert.AreEqual(4, almacen.Escrituras.Count);
        }
        [Test] public async Task LoteAtomico_NingunaEscuchaVeMedioLote()
        {
            var a = new Aporte("clinica-areas", "consulta", 4000); var v = new Visita("clinica-areas", ahora); bool vio = false;
            using (almacen.Escuchar("lugares/clinica-areas/aportes/" + a.Id, r => {
                if (!r.Valor.Existe) return; vio = true;
                var privada = almacen.Leer("usuarios/falsa/aportes/" + a.Id).Result.Valor;
                Assert.True(privada.Existe);
                Assert.AreEqual(r.Valor.Campos["creado"], privada.Campos["creado"]);
                Assert.AreEqual(a.Id, almacen.Leer(Ruta(v.Id)).Result.Valor.Campos["aporteId"]);
            })) await new AportesFirestore(almacen).Crear("falsa", v, a);
            Assert.True(vio);
        }
        [Test] public async Task CuentaNegocio_NoPuedeConfirmar()
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto())); s.HasIdo(true);
            auth.Poner(null);
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "negocio" });
            auth.Poner(CuentasFalsas.Ana); await s.Confirmar();
            Assert.False(almacen.Escrituras.Any(e => e.ruta.Contains("/aportes/")));
        }
        [Test] public async Task RechazoTrasPlazo_DescartaLaVisita()
        {
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()), _ => Task.CompletedTask);
            almacen.ResponderLote = () => respuesta.Task; s.HasIdo(true); await s.Confirmar();
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await Task.Yield();
            Assert.AreEqual("descartada", Estado(IdHoy)); Assert.AreEqual(ServicioAportes.VisitaSinRespuestas, s.Error);
        }
        // ── Historia 4.6: tramos de gasto en hostelería ──
        static Lugar Bar() => new Lugar("clinica-areas", "Bar Cachón", "Bar", Plantilla.Hosteleria, default,
            conceptos: new[] { PruebasFlujoPregunta.Concepto() });
        static Lugar Ocio() => new Lugar("parque-ocio", "Parque", "Ocio", Plantilla.Ocio, default,
            conceptos: new[] { PruebasFlujoPregunta.Concepto() });
        static Lugar Local() => new Lugar("clinica-local", "Clínica", "Local", Plantilla.ServicioLocal, default,
            conceptos: new[] { PruebasFlujoPregunta.Concepto() });
        async Task LlegarAValorar(ServicioAportes s)
        {
            s.HasIdo(true); await s.ElegirTramo(1); Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso);
        }
        static Dictionary<string, int> Puntuacion(int valor) => new Dictionary<string, int> { ["calidad"] = valor };
        [Test] public async Task ValoracionParcial_LoteExacto_GraciasYEvento()
        {
            var s = Abrir(Bar()); int valoradas = 0; Valoracion valoracion = null; s.Valorado += v => { valoradas++; valoracion = v; };
            await LlegarAValorar(s); int desde = almacen.Escrituras.Count; await s.Valorar(Puntuacion(4));
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.AreEqual(1, valoradas);
            var valoracionEscrituras = almacen.Escrituras.Skip(desde).ToList();
            Assert.AreEqual(4, valoracionEscrituras.Count);
            var publico = valoracionEscrituras[0]; var privado = valoracionEscrituras[1]; var visita = valoracionEscrituras[2];
            Assert.AreEqual("lugares/clinica-areas/valoraciones/" + valoracion.Id, publico.ruta);
            Assert.AreEqual("usuarios/" + Uid + "/valoraciones/" + valoracion.Id, privado.ruta);
            Assert.AreEqual(ServicioVisitas.Coleccion(Uid) + "/" + IdHoy, visita.ruta);
            CollectionAssert.AreEquivalent(new[] { "lugarId", "criterios", "creado" }, publico.campos.Keys);
            CollectionAssert.AreEquivalent(new[] { "lugarId", "criterios", "creado", "visitaId" }, privado.campos.Keys);
            CollectionAssert.AreEquivalent(new[] { "calidad" }, ((IReadOnlyDictionary<string, object>)publico.campos["criterios"]).Keys);
            Assert.AreEqual(4, ((IReadOnlyDictionary<string, object>)publico.campos["criterios"])["calidad"]);
            Assert.AreEqual(IdHoy, privado.campos["visitaId"]); Assert.AreEqual(valoracion.Id, visita.campos["valoracionId"]);
        }
        [TestCase("saltar")][TestCase("atras")][TestCase("mas-tarde")]
        public async Task Valoracion_SaltarAtrasMasTarde_NoEscribeNiValora(string accion)
        {
            var s = Abrir(Bar()); int valoradas = 0; s.Valorado += _ => valoradas++; await LlegarAValorar(s);
            if (accion == "saltar") s.Saltar(); else if (accion == "atras") s.Atras(); else s.MasTarde();
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo?.Paso); Assert.AreEqual(0, valoradas);
            Assert.False(almacen.Escrituras.Any(e => e.ruta.Contains("/valoraciones/")));
        }
        [TestCase(0)][TestCase(6)]
        public async Task Valoracion_ValorInvalido_NoValidoSinLote(int valor)
        {
            var s = Abrir(Bar()); await LlegarAValorar(s); await s.Valorar(Puntuacion(valor));
            Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso); Assert.AreEqual(ErroresServidor.NoValido, s.Error);
            Assert.False(almacen.Escrituras.Any(e => e.ruta.Contains("/valoraciones/")));
        }
        [Test] public async Task Valoracion_NingunaPuntuada_NoValidoSinLote()
        {
            var s = Abrir(Bar()); await LlegarAValorar(s); await s.Valorar(new Dictionary<string, int>());
            Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso); Assert.AreEqual(ErroresServidor.NoValido, s.Error);
            Assert.False(almacen.Escrituras.Any(e => e.ruta.Contains("/valoraciones/")));
        }
        [Test] public async Task Valoracion_FalloRed_SigueEnValorar_YLuegoSalta()
        {
            var s = Abrir(Bar()); await LlegarAValorar(s); almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinConexion));
            await s.Valorar(Puntuacion(4)); Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso); Assert.AreEqual(ErroresServidor.SinConexion, s.Error);
            s.Saltar(); Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso);
        }
        [Test] public async Task Valoracion_SinPermiso_GraciasSinGuardarNiEvento()
        {
            var s = Abrir(Bar()); int valoradas = 0; s.Valorado += _ => valoradas++; await LlegarAValorar(s); almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            await s.Valorar(Puntuacion(4)); Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.AreEqual(0, valoradas);
            Assert.False(almacen.Escrituras.Any(e => e.ruta.Contains("/valoraciones/")));
        }
        [Test] public async Task Valoracion_SinRespuesta_GraciasALos8s_YEventoUnaVez()
        {
            var plazo = new TaskCompletionSource<bool>(); var respuesta = new TaskCompletionSource<Resultado<bool>>(); int msEspera = 0;
            var s = Abrir(Bar(), ms => { msEspera = ms; return plazo.Task; });
            await LlegarAValorar(s); int valoradas = 0; s.Valorado += _ => valoradas++;
            almacen.ResponderLote = () => respuesta.Task;
            var envio = s.Valorar(Puntuacion(4));
            Assert.False(envio.IsCompleted); Assert.True(s.Enviando); Assert.AreEqual(8000, msEspera);
            plazo.SetResult(true); await envio;
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.AreEqual(1, valoradas); Assert.False(s.Enviando);
            respuesta.SetResult(Resultado<bool>.Exito(true)); await Task.Yield(); await s.Valorar(Puntuacion(4));
            Assert.AreEqual(1, valoradas); Assert.False(s.Enviando);
        }
        [TestCase(true)] [TestCase(false)]
        public async Task Valoracion_Excepcion_LiberaEnvio(bool sincrona)
        {
            var s = Abrir(Bar()); await LlegarAValorar(s);
            almacen.ResponderLote = () => sincrona ? throw new InvalidOperationException() : Task.FromException<Resultado<bool>>(new InvalidOperationException());
            await s.Valorar(Puntuacion(4));
            Assert.AreEqual(ErroresServidor.Desconocido, s.Error); Assert.False(s.Enviando);
            Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso);
        }
        [TestCase("saltar")] [TestCase("exito")] [TestCase("sin-permiso")]
        public async Task Valoracion_OtraPregunta_ConservaValoracionYLuegoSigue(string salida)
        {
            var s = Abrir(Bar()); var otra = "otro_" + ahora.ToString("yyyyMMdd");
            Poner(otra, ahora.AddHours(-1), "pendiente");
            s.AporteCreado += _ => Assert.True(servicio.AbrirPregunta(otra));
            await LlegarAValorar(s);
            Assert.AreEqual(otra, servicio.PreguntaAbierta.Id);
            if (salida == "saltar") s.Saltar();
            else
            {
                if (salida == "sin-permiso") almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
                await s.Valorar(Puntuacion(4));
            }
            Assert.AreEqual(PasoPregunta.HasIdo, s.Flujo.Paso); Assert.AreEqual(otra, servicio.PreguntaAbierta.Id);
        }
        [Test] public async Task Valoracion_ClaveDeOtraPlantilla_NoValidoSinLote()
        {
            var s = Abrir(Bar()); await LlegarAValorar(s); int cambios = 0; s.Cambiado += () => cambios++;
            await s.Valorar(new Dictionary<string, int> { ["instalaciones"] = 4 });
            Assert.AreEqual(ErroresServidor.NoValido, s.Error); Assert.AreEqual(1, cambios);
            Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso);
            Assert.False(almacen.Escrituras.Any(e => e.ruta.Contains("/valoraciones/")));
        }
        [TestCase(true)] [TestCase(false)]
        public async Task Valoracion_Borrando_NoEnvia_PeroAtrasOMasTardeCierran(bool atras)
        {
            var s = Abrir(Bar()); await LlegarAValorar(s);
            var confirmacion = new TaskCompletionSource<Resultado<bool>>();
            auth.ResponderConfirmar = (_, __) => confirmacion.Task;
            var borrado = cuentas.BorrarCuenta("clave"); Assert.True(cuentas.Borrando);
            await s.Valorar(Puntuacion(4)); Assert.False(s.Enviando);
            if (atras) s.Atras(); else s.MasTarde();
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso);
            Assert.False(almacen.Escrituras.Any(e => e.ruta.Contains("/valoraciones/")));
            confirmacion.SetResult(Resultado<bool>.Fallo(ErroresCuenta.Cancelado)); await borrado;
        }
        [Test] public async Task Valoracion_DejaDeSerClienteDuranteEnvio_NoEmiteEvento()
        {
            var s = Abrir(Bar()); await LlegarAValorar(s); int valoradas = 0; s.Valorado += _ => valoradas++;
            var respuesta = new TaskCompletionSource<Resultado<bool>>(); almacen.ResponderLote = () => respuesta.Task;
            var envio = s.Valorar(Puntuacion(4));
            auth.Poner(null);
            almacen.Poner("usuarios/" + Uid, new Dictionary<string, object> { ["tipo"] = "negocio" });
            auth.Poner(CuentasFalsas.Ana);
            Assert.False(cuentas.EsCliente);
            respuesta.SetResult(Resultado<bool>.Exito(true)); await envio;
            Assert.AreEqual(0, valoradas); Assert.False(s.Enviando);
        }
        [Test] public async Task Pionero_Ocio_EnviarSugerido_PideValoracion()
        {
            var s = Abrir(Sitio("Tipo inventado", Plantilla.Ocio), catalogo: Real());
            s.HasIdo(true); s.ElegirSugerido("entrada"); await s.EnviarOtro(1400);
            Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso);
            CollectionAssert.AreEquivalent(new[] { "instalaciones", "atencion", "calidad-precio" }, s.Flujo.Criterios);
        }
        [Test] public async Task Ocio_ConConceptos_PideCriteriosDeOcio()
        {
            var s = Abrir(Ocio()); s.HasIdo(true); await s.Confirmar(); Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso);
            CollectionAssert.AreEquivalent(new[] { "instalaciones", "atencion", "calidad-precio" }, s.Flujo.Criterios);
        }
        [Test] public async Task ServicioLocal_NoPideValoracion()
        {
            var s = Abrir(Local()); s.HasIdo(true); await s.Confirmar(); Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso);
        }
        [TestCase(0, 0, 1000)] [TestCase(2, 2000, 3000)] [TestCase(4, 5000, null)]
        public async Task Tramo_LoteConFormaTramo_YVisitaRespondida(int indice, int min, int? max)
        {
            var s = Abrir(Bar()); Aporte aporte = null; int respondidas = 0;
            s.AporteCreado += a => aporte = a; s.PreguntaRespondida += _ => respondidas++;
            s.HasIdo(true); Assert.AreEqual(PasoPregunta.Tramo, s.Flujo.Paso);
            await s.ElegirTramo(indice); await s.ElegirTramo(indice);
            Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso); s.Saltar(); Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.IsNull(servicio.PreguntaAbierta); Assert.AreEqual(1, respondidas);
            Assert.AreEqual("tramo", aporte.Tipo); Assert.AreEqual(4, almacen.Escrituras.Count);
            var publico = almacen.Escrituras[0]; var privado = almacen.Escrituras[1]; var visita = almacen.Escrituras[2];
            CollectionAssert.AreEquivalent(new[] { "lugarId", "conceptoId", "forma", "minCent", "maxCent", "creado" }, publico.campos.Keys);
            Assert.AreEqual("tramo", publico.campos["forma"]); Assert.AreEqual("gasto-persona", publico.campos["conceptoId"]);
            Assert.AreEqual(min, publico.campos["minCent"]); Assert.AreEqual(max, publico.campos["maxCent"]);
            CollectionAssert.AreEquivalent(new[] { "lugarId", "conceptoId", "forma", "minCent", "maxCent", "creado", "visitaId" }, privado.campos.Keys);
            Assert.AreEqual(IdHoy, privado.campos["visitaId"]); Assert.AreEqual(aporte.Id, visita.campos["aporteId"]);
            Assert.AreEqual("respondida", Estado(IdHoy));
        }
        [Test] public async Task Tramo_Enviando_TodoBloqueado_LuegoGracias()
        {
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = Abrir(Bar(), _ => new TaskCompletionSource<bool>().Task);
            almacen.ResponderLote = () => respuesta.Task; s.HasIdo(true);
            var envio = s.ElegirTramo(1);
            Assert.True(s.Enviando); Assert.AreSame(TramoGasto.Todos[1], s.Flujo.TramoElegido);
            s.Atras(); s.MasTarde(); await s.ElegirTramo(3);
            Assert.AreEqual(PasoPregunta.Tramo, s.Flujo.Paso); Assert.AreSame(TramoGasto.Todos[1], s.Flujo.TramoElegido);
            respuesta.SetResult(Resultado<bool>.Exito(true)); await envio;
            Assert.False(s.Enviando); Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso); s.Saltar(); Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso);
        }
        [TestCase(ErroresServidor.SinPermiso)] [TestCase(ErroresServidor.CuotaAgotada)]
        public async Task Tramo_Error_SigueEnTramo(string error)
        {
            var s = Abrir(Bar());
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(error));
            s.HasIdo(true); await s.ElegirTramo(2);
            Assert.AreEqual(PasoPregunta.Tramo, s.Flujo.Paso); Assert.False(s.Enviando);
            Assert.AreEqual(error == ErroresServidor.SinPermiso ? ServicioAportes.VisitaSinRespuestas : error, s.Error);
            Assert.AreEqual(error == ErroresServidor.SinPermiso ? "descartada" : "pendiente", Estado(IdHoy));
            if (error != ErroresServidor.SinPermiso)
            {
                almacen.ResponderLote = null; await s.ElegirTramo(2);
                Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso); s.Saltar(); Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.IsNull(s.Error);
            }
        }
        [Test] public void Tramo_AtrasVuelveAHasIdo_YFueraDePasoNoEnvia()
        {
            var s = Abrir(Bar()); _ = s.ElegirTramo(0); Assert.AreEqual(PasoPregunta.HasIdo, s.Flujo.Paso);
            s.HasIdo(true); s.Atras(); Assert.AreEqual(PasoPregunta.HasIdo, s.Flujo.Paso);
            Assert.False(almacen.Escrituras.Any(e => e.ruta.Contains("/aportes/")));
        }
        [Test] public void OtraPlantilla_SiguePorQueUsaste()
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto(), PruebasFlujoPregunta.Concepto("consulta")));
            s.HasIdo(true); Assert.AreEqual(PasoPregunta.QueUsaste, s.Flujo.Paso);
        }
        [Test] public async Task RespuestaDeSesionAnterior_NoAfectaPreguntaNueva()
        {
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()));
            almacen.ResponderLote = () => respuesta.Task; s.HasIdo(true); var envio = s.Confirmar();
            auth.Poner(null); auth.Poner(CuentasFalsas.Ana); Assert.True(servicio.AbrirPregunta(IdHoy));
            var nueva = s.Flujo;
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await envio;
            Assert.AreSame(nueva, s.Flujo); Assert.AreEqual(PasoPregunta.HasIdo, s.Flujo.Paso); Assert.IsNull(s.Error);
        }
        [Test] public async Task LoteInvalido_NoEscribeNada()
        {
            var r = await almacen.EscribirLote(new (string, IReadOnlyDictionary<string, object>)[] {
                ("usuarios/falsa", new Dictionary<string, object> { ["nombre"] = "otro" }),
                ("invalida", new Dictionary<string, object> { ["a"] = 1 }) });
            Assert.False(r.Ok); Assert.IsEmpty(almacen.Escrituras);
            Assert.False((await almacen.Leer("usuarios/falsa")).Valor.Campos.ContainsKey("nombre"));
        }
        [Test] public async Task CuotaTrasPlazo_RestauraPendienteYError()
        {
            var plazo = new TaskCompletionSource<bool>();
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()), _ => plazo.Task);
            almacen.ResponderLote = () => respuesta.Task;
            s.HasIdo(true); var envio = s.Confirmar();
            plazo.SetResult(true); await envio;
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.IsEmpty(servicio.Pendientes);
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.CuotaAgotada)); await Task.Yield();
            Assert.AreEqual(ErroresServidor.CuotaAgotada, s.Error);
            var pendiente = servicio.Pendientes.Single();
            Assert.AreEqual(IdHoy, pendiente.Id); Assert.AreEqual(EstadoVisita.Pendiente, pendiente.Estado);
            Assert.False(pendiente.AporteHecho); Assert.IsNull(pendiente.AporteId);
        }
        [Test] public async Task MasTarde_Enviando_NoAplaza()
        {
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()));
            almacen.ResponderLote = () => respuesta.Task;
            int aplazadas = 0; s.PreguntaAplazada += _ => aplazadas++;
            s.HasIdo(true); var envio = s.Confirmar(); s.MasTarde();
            Assert.True(s.Enviando); Assert.IsNotNull(servicio.PreguntaAbierta);
            Assert.AreEqual(PasoPregunta.TeCosto, s.Flujo.Paso); Assert.AreEqual(0, aplazadas);
            respuesta.SetResult(Resultado<bool>.Exito(true)); await envio;
        }
        [TestCase(true, true)] [TestCase(true, false)] [TestCase(false, true)] [TestCase(false, false)]
        public void Gracias_AtrasOMasTarde_SoloLimpia(bool si, bool atras)
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar()); s.HasIdo(si);
            int aplazadas = 0, cambios = 0; s.PreguntaAplazada += _ => aplazadas++; s.Cambiado += () => cambios++;
            int escrituras = almacen.Escrituras.Count;
            if (atras) s.Atras(); else s.MasTarde();
            Assert.IsNull(s.Flujo); Assert.IsNull(s.Error); Assert.AreEqual(1, cambios);
            Assert.AreEqual(0, aplazadas); Assert.AreEqual(escrituras, almacen.Escrituras.Count);
            s.MasTarde(); Assert.AreEqual(1, cambios); Assert.AreEqual(0, aplazadas);
        }
        [Test] public void LugarDesconocido_SePuedeAplazar()
        {
            var s = Abrir(null); int aplazadas = 0; s.PreguntaAplazada += _ => aplazadas++;
            Assert.IsNull(s.Flujo); Assert.AreEqual(ErroresServidor.NoEncontrado, s.Error);
            s.MasTarde(); Assert.IsNull(servicio.PreguntaAbierta); Assert.IsNull(s.Error);
            Assert.AreEqual(1, aplazadas); Assert.AreEqual(IdHoy, servicio.Pendientes.Single().Id);
        }
        [Test] public void NoFui_VisitaCaducada_NoAvanzaSiNoSeDescarta()
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar());
            ahora = ahora.AddDays(8);
            int respondidas = 0; s.PreguntaRespondida += _ => respondidas++;
            s.HasIdo(false);
            Assert.AreEqual(PasoPregunta.HasIdo, s.Flujo.Paso);
            Assert.AreEqual(ServicioAportes.VisitaSinRespuestas, s.Error);
            Assert.IsNotNull(servicio.PreguntaAbierta); Assert.AreEqual(0, respondidas);
        }
        [TestCase(ErroresServidor.SinPermiso)] [TestCase(ErroresServidor.CuotaAgotada)]
        public async Task Otro_Error_NoCreaAporte(string error)
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()));
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(error));
            s.HasIdo(true); s.OtroPrecio(); await s.EnviarOtro(1450);
            Assert.AreEqual(PasoPregunta.OtroPrecio, s.Flujo.Paso);
            Assert.AreEqual(error == ErroresServidor.SinPermiso ? ServicioAportes.VisitaSinRespuestas : error, s.Error);
            Assert.AreEqual(error == ErroresServidor.SinPermiso ? "descartada" : "pendiente", Estado(IdHoy));
            Assert.False(almacen.Escrituras.Any(e => e.ruta.Contains("/aportes/")));
        }
        [Test] public async Task Otro_SinRespuesta_GraciasALos8s_LoteSigueVivo()
        {
            var plazo = new TaskCompletionSource<bool>(); var respuesta = new TaskCompletionSource<Resultado<bool>>(); int msEspera = 0;
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()), ms => { msEspera = ms; return plazo.Task; });
            almacen.ResponderLote = () => respuesta.Task; s.HasIdo(true); s.OtroPrecio(); var confirmar = s.EnviarOtro(1450);
            Assert.False(confirmar.IsCompleted); Assert.AreEqual(8000, msEspera); plazo.SetResult(true); await confirmar;
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.False(respuesta.Task.IsCompleted);
            respuesta.SetResult(Resultado<bool>.Exito(true)); await Task.Yield();
            Assert.AreEqual("respondida", Estado(IdHoy)); Assert.AreEqual(4, almacen.Escrituras.Count);
        }
        [Test] public async Task Otro_RechazoTrasPlazo_DescartaLaVisita()
        {
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()), _ => Task.CompletedTask);
            almacen.ResponderLote = () => respuesta.Task; s.HasIdo(true); s.OtroPrecio(); await s.EnviarOtro(1450);
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await Task.Yield();
            Assert.AreEqual("descartada", Estado(IdHoy)); Assert.AreEqual(ServicioAportes.VisitaSinRespuestas, s.Error);
        }
        [Test] public async Task Otro_RespuestaDeSesionAnterior_NoAfectaPreguntaNueva()
        {
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()));
            almacen.ResponderLote = () => respuesta.Task; s.HasIdo(true); s.OtroPrecio(); var envio = s.EnviarOtro(1450);
            auth.Poner(null); auth.Poner(CuentasFalsas.Ana); Assert.True(servicio.AbrirPregunta(IdHoy));
            var nueva = s.Flujo;
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await envio;
            Assert.AreSame(nueva, s.Flujo); Assert.AreEqual(PasoPregunta.HasIdo, s.Flujo.Paso); Assert.IsNull(s.Error);
        }
        [Test] public async Task Otro_CuotaTrasPlazo_RestauraPendienteYError()
        {
            var plazo = new TaskCompletionSource<bool>();
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()), _ => plazo.Task);
            almacen.ResponderLote = () => respuesta.Task;
            s.HasIdo(true); s.OtroPrecio(); var envio = s.EnviarOtro(1450);
            plazo.SetResult(true); await envio;
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.IsEmpty(servicio.Pendientes);
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.CuotaAgotada)); await Task.Yield();
            Assert.AreEqual(ErroresServidor.CuotaAgotada, s.Error);
            var pendiente = servicio.Pendientes.Single();
            Assert.AreEqual(IdHoy, pendiente.Id); Assert.AreEqual(EstadoVisita.Pendiente, pendiente.Estado);
            Assert.False(pendiente.AporteHecho); Assert.IsNull(pendiente.AporteId);
        }
        [Test] public async Task Otro_MasTarde_Enviando_NoAplaza()
        {
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()));
            almacen.ResponderLote = () => respuesta.Task;
            int aplazadas = 0; s.PreguntaAplazada += _ => aplazadas++;
            s.HasIdo(true); s.OtroPrecio(); var envio = s.EnviarOtro(1450); s.MasTarde();
            Assert.True(s.Enviando); Assert.IsNotNull(servicio.PreguntaAbierta);
            Assert.AreEqual(PasoPregunta.OtroPrecio, s.Flujo.Paso); Assert.AreEqual(0, aplazadas);
            respuesta.SetResult(Resultado<bool>.Exito(true)); await envio;
        }
        [TestCase(1450, "distinto")] [TestCase(4000, "confirmacion")]
        public async Task Otro_LoteYEventos(int cent, string tipo)
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto(valor: ValorPrecio.Fijo(4000))));
            int respondidas = 0, creados = 0; Aporte aporte = null;
            s.PreguntaRespondida += _ => respondidas++;
            s.AporteCreado += a => { creados++; aporte = a; };
            s.HasIdo(true); s.OtroPrecio(); await s.EnviarOtro(cent); await s.EnviarOtro(cent);
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso);
            Assert.AreEqual(1, respondidas); Assert.AreEqual(1, creados); Assert.AreEqual(tipo, aporte.Tipo);
            Assert.AreEqual(4, almacen.Escrituras.Count);
            Assert.AreEqual(cent, almacen.Escrituras[0].campos["importeCent"]); Assert.AreEqual("fijo", almacen.Escrituras[0].campos["forma"]);
            CollectionAssert.AreEquivalent(new[] { "lugarId", "conceptoId", "forma", "importeCent", "creado" }, almacen.Escrituras[0].campos.Keys);
            Assert.AreEqual(tipo, almacen.Escrituras[1].campos["tipo"]); // 6.1: solo en la copia privada
            Assert.False(almacen.Escrituras[0].campos.ContainsKey("tipo"));
            Assert.AreEqual("respondida", Estado(IdHoy)); Assert.IsNull(servicio.PreguntaAbierta);
        }
        [Test] public async Task Otro_RangoSinX_CreaAporteDistinto()
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto(),
                PruebasFlujoPregunta.Concepto("consulta", ValorPrecio.Rango(1500, 2500))));
            Aporte aporte = null;
            s.AporteCreado += a => aporte = a;
            s.HasIdo(true);
            Assert.AreEqual(PasoPregunta.QueUsaste, s.Flujo.Paso);
            s.Elegir("consulta");
            Assert.IsNull(s.Flujo.ImporteCent);
            await s.EnviarOtro(1500);
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso);
            Assert.IsNotNull(aporte);
            Assert.AreEqual("distinto", aporte.Tipo);
            Assert.AreEqual("consulta", almacen.Escrituras[0].campos["conceptoId"]);
        }
        [TestCase(0)] [TestCase(-1)] [TestCase(10000001)]
        public async Task Otro_InvalidoSinLote(int cent)
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()));
            s.HasIdo(true); s.OtroPrecio(); await s.EnviarOtro(cent);
            Assert.AreEqual(PasoPregunta.OtroPrecio, s.Flujo.Paso);
            Assert.AreEqual(ErroresServidor.NoValido, s.Error); Assert.IsEmpty(almacen.Escrituras);
            await s.EnviarOtro(1450); Assert.IsNull(s.Error); Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso);
        }
        [Test] public async Task Otro_FueraDePasoSinLote()
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()));
            await s.EnviarOtro(1450); s.HasIdo(true); await s.EnviarOtro(1450);
            Assert.AreEqual(PasoPregunta.TeCosto, s.Flujo.Paso); Assert.IsNull(s.Error); Assert.IsEmpty(almacen.Escrituras);
        }
        [Test] public void ElegirIdDesconocido_NoLanzaNiAvanza()
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto(variante: true))); s.HasIdo(true);
            Assert.DoesNotThrow(() => s.Elegir("desconocido"));
            Assert.AreEqual(ErroresServidor.NoValido, s.Error); Assert.AreEqual(PasoPregunta.QueUsaste, s.Flujo.Paso);
            s.Elegir("sesion"); Assert.IsNull(s.Error); Assert.AreEqual(PasoPregunta.TeCosto, s.Flujo.Paso);
        }
        // ── Historia 4.7, parte 1: ser el primero en dar un precio ──
        static Lugar Sitio(string tipo, Plantilla plantilla, params Concepto[] conceptos) =>
            new Lugar("clinica-areas", "ChemaBarber", tipo, plantilla, default, conceptos: conceptos);
        static CatalogoConceptosJson Real() => new CatalogoConceptosJson();
        [Test] public void Pionero_Barberia_SugeridosDelCatalogoReal()
        {
            var s = Abrir(Sitio("Barbería", Plantilla.ServicioLocal), catalogo: Real());
            s.HasIdo(true);
            Assert.AreEqual(PasoPregunta.Pionero, s.Flujo.Paso); Assert.True(s.Flujo.EsPionero);
            CollectionAssert.AreEqual(new[] { "Corte de pelo", "Arreglo de barba", "Corte y barba" }, s.Flujo.Sugeridos.Select(c => c.Nombre));
            Assert.IsNotNull(servicio.PreguntaAbierta); Assert.AreEqual("pendiente", Estado(IdHoy));
        }
        [TestCase(Plantilla.ServicioLocal, "servicio", "Servicio", "servicio")]
        [TestCase(Plantilla.Ocio, "entrada", "Entrada", "persona")]
        public void Pionero_TipoSinCatalogo_GrupoPorDefecto(Plantilla plantilla, string id, string nombre, string unidad)
        {
            var s = Abrir(Sitio("Tipo inventado", plantilla), catalogo: Real());
            s.HasIdo(true); Assert.AreEqual(PasoPregunta.Pionero, s.Flujo.Paso);
            var unico = s.Flujo.Sugeridos.Single();
            Assert.AreEqual(id, unico.Id); Assert.AreEqual(nombre, unico.Nombre); Assert.AreEqual(unidad, unico.Unidad);
        }
        [TestCase("{roto")] [TestCase("")]
        [TestCase("{\"porDefecto\":[{\"plantilla\":\"servicio\",\"conceptos\":[{\"id\":\"a\",\"nombre\":\"A\",\"unidad\":\"u\"}]},{\"plantilla\":\"servicio\",\"conceptos\":[{\"id\":\"b\",\"nombre\":\"B\",\"unidad\":\"u\"}]}],\"tipos\":[{\"tipo\":\"Barbería\",\"conceptos\":[{\"id\":\"corte\",\"nombre\":\"Corte\",\"unidad\":\"servicio\"}]}]}")]
[TestCase("{\"tipos\":[{\"tipo\":\"Barbería\",\"conceptos\":[{\"id\":\"Mal Id\",\"nombre\":\"x\",\"unidad\":\"y\"}]}]}")]
        public void Pionero_CatalogoRoto_SoloElGrupoPorDefecto(string json)
        {
            var catalogo = new CatalogoConceptosJson(json);
            Assert.AreEqual("servicio", catalogo.Sugeridos("Barbería", Plantilla.ServicioLocal).Single().Id);
            Assert.AreEqual("entrada", catalogo.Sugeridos("Monumento", Plantilla.Ocio).Single().Id);
            Assert.False(catalogo.Leido);
            Assert.AreEqual("servicio", new CatalogoConceptosJson("no-existe", true).Sugeridos("Barbería", Plantilla.ServicioLocal).Single().Id);
        }
        [Test] public async Task Pionero_ElegirYEnviar_LoteFijoTipoPionero()
        {
            var s = Abrir(Sitio("Barbería", Plantilla.ServicioLocal), catalogo: Real());
            int respondidas = 0, creados = 0; Aporte aporte = null;
            s.PreguntaRespondida += _ => respondidas++; s.AporteCreado += a => { creados++; aporte = a; };
            s.HasIdo(true); s.ElegirSugerido("corte-de-pelo");
            Assert.AreEqual(PasoPregunta.OtroPrecio, s.Flujo.Paso); Assert.AreEqual(1000, s.Flujo.ImporteInicial);
            Assert.AreEqual("Corte de pelo", s.Flujo.SugeridoElegido.Nombre); Assert.AreEqual("servicio", s.Flujo.SugeridoElegido.Unidad);
            await s.EnviarOtro(1400); await s.EnviarOtro(1400);
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.AreEqual(1, respondidas); Assert.AreEqual(1, creados);
            Assert.AreEqual("pionero", aporte.Tipo); Assert.AreEqual(4, almacen.Escrituras.Count);
            var publico = almacen.Escrituras[0];
            CollectionAssert.AreEquivalent(new[] { "lugarId", "conceptoId", "forma", "importeCent", "creado" }, publico.campos.Keys);
            Assert.AreEqual("fijo", publico.campos["forma"]); Assert.AreEqual("corte-de-pelo", publico.campos["conceptoId"]);
            Assert.AreEqual(1400, publico.campos["importeCent"]);
            Assert.AreEqual(IdHoy, almacen.Escrituras[1].campos["visitaId"]); Assert.AreEqual(aporte.Id, almacen.Escrituras[2].campos["aporteId"]);
            Assert.AreEqual("respondida", Estado(IdHoy)); Assert.IsNull(servicio.PreguntaAbierta);
        }
        [Test] public void Pionero_ElegirMal_SigueEnPionero_ConNoValido()
        {
            var s = Abrir(Sitio("Barbería", Plantilla.ServicioLocal), catalogo: Real()); s.HasIdo(true);
            Assert.DoesNotThrow(() => s.ElegirSugerido("tinte"));
            Assert.AreEqual(PasoPregunta.Pionero, s.Flujo.Paso); Assert.AreEqual(ErroresServidor.NoValido, s.Error);
            s.ElegirSugerido("corte-y-barba"); Assert.IsNull(s.Error); Assert.AreEqual(PasoPregunta.OtroPrecio, s.Flujo.Paso);
        }
        [Test] public void Pionero_Atras_PasoAPaso()
        {
            var s = Abrir(Sitio("Barbería", Plantilla.ServicioLocal), catalogo: Real());
            int aplazadas = 0; s.PreguntaAplazada += _ => aplazadas++;
            s.HasIdo(true); s.ElegirSugerido("corte-de-pelo");
            s.Atras(); Assert.AreEqual(PasoPregunta.Pionero, s.Flujo.Paso);
            s.Atras(); Assert.AreEqual(PasoPregunta.HasIdo, s.Flujo.Paso); Assert.AreEqual(0, aplazadas);
            Assert.IsEmpty(almacen.Escrituras.Where(e => e.ruta.Contains("/aportes/")));
        }
        [Test] public void Pionero_MasTarde_PreservaPendiente()
        {
            var s = Abrir(Sitio("Barbería", Plantilla.ServicioLocal), catalogo: Real()); s.HasIdo(true);
            s.MasTarde(); Assert.IsNull(s.Flujo); Assert.AreEqual("pendiente", Estado(IdHoy));
        }
        [Test] public async Task Pionero_Error_SigueEnOtroPrecio()
        {
            var s = Abrir(Sitio("Barbería", Plantilla.ServicioLocal), catalogo: Real());
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.CuotaAgotada));
            s.HasIdo(true); s.ElegirSugerido("corte-de-pelo"); await s.EnviarOtro(1400);
            Assert.AreEqual(PasoPregunta.OtroPrecio, s.Flujo.Paso); Assert.AreEqual(ErroresServidor.CuotaAgotada, s.Error);
            Assert.AreEqual("pendiente", Estado(IdHoy));
        }
        [Test] public void Pionero_HosteleriaSinConceptos_VaATramo()
        {
            var s = Abrir(Sitio("Bar", Plantilla.Hosteleria), catalogo: Real());
            s.HasIdo(true); Assert.AreEqual(PasoPregunta.Tramo, s.Flujo.Paso); Assert.False(s.Flujo.EsPionero);
        }
        [Test] public void Pionero_ConConceptos_IgualQueHoy()
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto(), PruebasFlujoPregunta.Concepto("consulta")), catalogo: Real());
            s.HasIdo(true); Assert.AreEqual(PasoPregunta.QueUsaste, s.Flujo.Paso); Assert.False(s.Flujo.EsPionero);
        }
        [Test] public void CatalogoReal_CubreLosTiposDeLugares_YLosIdsCumplenElPatron()
        {
            var catalogo = Real(); Assert.True(catalogo.Leido);
            var lugares = new PriceMap.Adaptadores.Datos.RepositorioLugaresJson().Cargar();
            Assert.True(lugares.Ok);
            var tipos = lugares.Valor.Where(l => l.Plantilla != Plantilla.Hosteleria).Select(l => (l.Tipo, l.Plantilla)).Distinct().ToList();
            Assert.IsNotEmpty(tipos);
            foreach (var (tipo, plantilla) in tipos)
            {
                var sugeridos = catalogo.Sugeridos(tipo, plantilla);
                Assert.IsNotEmpty(sugeridos, tipo);
                // Cada tipo real tiene su propio grupo: un tipo mal escrito caería en el de la plantilla
                Assert.AreNotSame(catalogo.Sugeridos("Tipo inexistente", plantilla), sugeridos, tipo + " no tiene grupo propio");
                foreach (var c in sugeridos) StringAssert.IsMatch("^[a-z0-9-]{1,60}$", c.Id, tipo);
                Assert.AreEqual(sugeridos.Count, sugeridos.Select(c => c.Id).Distinct().Count(), tipo);
            }
            Assert.IsEmpty(catalogo.Sugeridos("Bar", Plantilla.Hosteleria));
            CollectionAssert.AreEqual(new[] { "corte-de-pelo", "arreglo-de-barba", "corte-y-barba" }, catalogo.Sugeridos("Barbería", Plantilla.ServicioLocal).Select(c => c.Id));
        }
    }
}
