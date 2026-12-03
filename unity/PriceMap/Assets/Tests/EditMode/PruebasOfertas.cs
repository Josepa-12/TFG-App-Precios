using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 8.4: validación, fin del día y vigencia de las ofertas (Dominio), adaptador de Firestore (en memoria) y servicio.
    /// Cada fila de la matriz de entrada y salida del spec tiene su prueba; la pantalla, en <c>PruebasOfertasEnPanel</c>.
    /// </summary>
    public class PruebasOfertas
    {
        static readonly DateTime Ahora = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        static DateTime Hoy => Ahora.ToLocalTime().Date;

        static Oferta Una(string id = "abcdefghij0123456789", int? cent = null, double finDias = 5, double creadoDias = -1) =>
            new Oferta(id, "2x1 en cañas", cent, Ahora.AddDays(finDias), Ahora.AddDays(creadoDias));

        static Aviso Caducada(string ofertaId, double minutosDespues = 10, Oferta oferta = null, string lugar = "bar", TipoAviso tipo = TipoAviso.OfertaCaducada, string id = null) =>
            new Aviso(lugar, ReglaOferta.ConceptoAviso(ofertaId), tipo, 1, (oferta ?? Una(ofertaId)).Creado.AddMinutes(minutosDespues), id);

        static List<Aviso> Avisos(string ofertaId, int n) =>
            Enumerable.Range(0, n).Select(i => Caducada(ofertaId, 10 + i)).ToList();

        // ---- Validación

        [Test] public void Valida_SinPrecio_Y_ConPrecio()
        {
            Assert.IsEmpty(ReglaOferta.Validar("2x1 en cañas", null, Hoy.AddDays(5), Hoy));
            Assert.IsEmpty(ReglaOferta.Validar("Menú del día", 990, Hoy, Hoy));
        }

        [TestCase(0)] [TestCase(-5)] [TestCase(-1)]
        public void PrecioCeroONegativo_ErrorJuntoAlCampo(int cent) =>
            CollectionAssert.AreEqual(new[] { ErrorOferta.PrecioCero }, ReglaOferta.Validar("2x1 en cañas", cent, Hoy.AddDays(5), Hoy));

        [Test] public void PrecioEnorme_Error() =>
            CollectionAssert.AreEqual(new[] { ErrorOferta.PrecioAlto }, ReglaOferta.Validar("2x1 en cañas", ParametrosNegocio.AporteMaximoCent + 1, Hoy, Hoy));

        [Test] public void FinPasado_Error_HoyVale_Y_NoventaDiasVale_NoventaYUnoNo()
        {
            CollectionAssert.AreEqual(new[] { ErrorOferta.FinPasado }, ReglaOferta.Validar("2x1 en cañas", null, Hoy.AddDays(-1), Hoy));
            Assert.IsEmpty(ReglaOferta.Validar("2x1 en cañas", null, Hoy, Hoy));
            Assert.IsEmpty(ReglaOferta.Validar("2x1 en cañas", null, Hoy.AddDays(90), Hoy));
            CollectionAssert.AreEqual(new[] { ErrorOferta.FinLejano }, ReglaOferta.Validar("2x1 en cañas", null, Hoy.AddDays(91), Hoy));
        }

        [Test] public void Texto_CincoValeCuatroNo_CientoVeinteValeCientoVeintiunoNo()
        {
            CollectionAssert.AreEqual(new[] { ErrorOferta.TextoCorto }, ReglaOferta.Validar("abcd", null, Hoy, Hoy));
            CollectionAssert.AreEqual(new[] { ErrorOferta.TextoCorto }, ReglaOferta.Validar("  ab  ", null, Hoy, Hoy));
            CollectionAssert.AreEqual(new[] { ErrorOferta.TextoCorto }, ReglaOferta.Validar(null, null, Hoy, Hoy));
            Assert.IsEmpty(ReglaOferta.Validar("abcde", null, Hoy, Hoy));
            Assert.IsEmpty(ReglaOferta.Validar(new string('x', 120), null, Hoy, Hoy));
            CollectionAssert.AreEqual(new[] { ErrorOferta.TextoLargo }, ReglaOferta.Validar(new string('x', 121), null, Hoy, Hoy));
        }

        [Test] public void VariasCosasMal_SeDanTodasALaVez() =>
            CollectionAssert.AreEquivalent(new[] { ErrorOferta.TextoCorto, ErrorOferta.PrecioCero, ErrorOferta.FinPasado },
                ReglaOferta.Validar("a", -5, Hoy.AddDays(-2), Hoy));

        // ---- Fin del día, id y concepto del aviso

        [Test] public void FinDelDia_EsLaMedianocheLocalQueLoCierra_YElUltimoDiaVuelve()
        {
            var dia = new DateTime(2026, 11, 30);
            var fin = ReglaOferta.FinDelDia(dia);
            Assert.AreEqual(DateTimeKind.Utc, fin.Kind);
            Assert.AreEqual(new DateTime(2026, 12, 1, 0, 0, 0), fin.ToLocalTime());
            Assert.AreEqual(dia, ReglaOferta.UltimoDia(new Oferta("abcdefghij0123456789", "x", null, fin, Ahora)));
        }

        [Test] public void Id_VeinteMinusculasODigitos_Y_ElConceptoDelAvisoLoAdmiteAviso()
        {
            for (int i = 0; i < 20; i++) Assert.IsTrue(ReglaOferta.IdValido(ReglaOferta.NuevoId()));
            Assert.IsFalse(ReglaOferta.IdValido("corto")); Assert.IsFalse(ReglaOferta.IdValido("ABCDEFGHIJ0123456789")); Assert.IsFalse(ReglaOferta.IdValido(null));
            var a = new Aviso("bar", ReglaOferta.ConceptoAviso(ReglaOferta.NuevoId()), TipoAviso.OfertaCaducada, 1, Ahora);
            StringAssert.StartsWith("oferta-", a.ConceptoId);
        }

        // ---- Vigencia (matriz del spec)

        [Test] public void Caduca_AntesDelFinVale_ElFinYDespuesNo()
        {
            var o = Una();
            Assert.IsTrue(ReglaOferta.EsVigente(o, null, Ahora));
            Assert.IsTrue(ReglaOferta.EsVigente(o, null, o.Fin.AddTicks(-1)));
            Assert.IsFalse(ReglaOferta.EsVigente(o, null, o.Fin));
            Assert.IsFalse(ReglaOferta.EsVigente(o, null, o.Fin.AddHours(1)));
        }

        [Test] public void DosAvisos_Sigue_TresAvisos_Desaparece()
        {
            var o = Una();
            Assert.IsTrue(ReglaOferta.EsVigente(o, Avisos(o.Id, 2), Ahora));
            Assert.IsFalse(ReglaOferta.EsVigente(o, Avisos(o.Id, 3), Ahora));
            Assert.IsFalse(ReglaOferta.EsVigente(o, Avisos(o.Id, 4), Ahora));
        }

        [Test] public void SoloCuentanLosAvisosDeEsaOfertaDeEseMotivoPosterioresAEllaYAunque_SeanDeUnSoloUsuario()
        {
            var o = Una();
            var avisos = new List<Aviso>
            {
                Caducada(o.Id, 10, o), Caducada(o.Id, 20, o),
                Caducada("zzzzzzzzzz0123456789", 30, o),                 // de otra oferta
                Caducada(o.Id, 40, o, tipo: TipoAviso.PrecioCambiado),   // de otro motivo
                Caducada(o.Id, -30, o),                                  // anterior a la oferta
            };
            Assert.AreEqual(2, ReglaOferta.Caducadas(o, avisos));
            Assert.IsTrue(ReglaOferta.EsVigente(o, avisos, Ahora));
            avisos.Add(Caducada(o.Id, 50, o));
            Assert.IsFalse(ReglaOferta.EsVigente(o, avisos, Ahora));
        }

        [Test] public void Vigentes_FiltraYOrdenaLaMasRecientePrimero()
        {
            var vieja = Una("aaaaaaaaaaaaaaaaaaaa", creadoDias: -5); var nueva = Una("bbbbbbbbbbbbbbbbbbbb", creadoDias: -1);
            var caducada = Una("cccccccccccccccccccc", finDias: -1); var quitada = Una("dddddddddddddddddddd");
            var avisos = Avisos(quitada.Id, 3);
            CollectionAssert.AreEqual(new[] { nueva.Id, vieja.Id },
                ReglaOferta.Vigentes(new[] { vieja, nueva, caducada, quitada }, avisos, Ahora).Select(o => o.Id));
            Assert.IsEmpty(ReglaOferta.Vigentes(null, null, Ahora));
        }

        // ---- Adaptador de Firestore (en memoria)

        const string Coleccion = "lugares/bar/ofertas/";

        [Test] public async Task Adaptador_PublicaExactamenteLasClavesDeLasReglas_SinPrecioSinLaClave()
        {
            var almacen = new AlmacenEnMemoria(); var a = new OfertasFirestore(almacen);
            Assert.IsTrue((await a.Publicar("bar", Una("abcdefghij0123456789", 990))).Ok);
            Assert.IsTrue((await a.Publicar("bar", Una("klmnopqrst0123456789"))).Ok);
            var con = almacen.Escrituras.Single(e => e.ruta == Coleccion + "abcdefghij0123456789").campos;
            CollectionAssert.AreEquivalent(new[] { "texto", "precioCent", "fin", "creado" }, con.Keys);
            Assert.AreEqual(990, con["precioCent"]); Assert.IsInstanceOf<HoraServidor>(con["creado"]); Assert.IsInstanceOf<DateTime>(con["fin"]);
            CollectionAssert.AreEquivalent(new[] { "texto", "fin", "creado" }, almacen.Escrituras.Single(e => e.ruta == Coleccion + "klmnopqrst0123456789").campos.Keys);
        }

        [Test] public async Task Adaptador_Escucha_LeeLasValidas_E_IgnoraLasIlegibles()
        {
            var almacen = new AlmacenEnMemoria(); var a = new OfertasFirestore(almacen);
            await a.Publicar("bar", Una("abcdefghij0123456789", 990));
            almacen.Poner(Coleccion + "malmalmalmalmalmal12", new Dictionary<string, object> { ["texto"] = "ab", ["fin"] = Ahora, ["creado"] = Ahora });
            almacen.Poner(Coleccion + "preciopreciopreciop1", new Dictionary<string, object> { ["texto"] = "Con precio malo", ["precioCent"] = -5L, ["fin"] = Ahora, ["creado"] = Ahora });
            almacen.Poner(Coleccion + "sinfinsinfinsinfin12", new Dictionary<string, object> { ["texto"] = "Sin fin", ["creado"] = Ahora });
            almacen.Poner(Coleccion + "IDMALIDMALIDMALIDMAL", new Dictionary<string, object> { ["texto"] = "Id en mayúsculas", ["fin"] = Ahora, ["creado"] = Ahora });
            IReadOnlyList<Oferta> leidas = null;
            using (a.Escuchar("bar", r => { if (r.Ok) leidas = r.Valor; })) { }
            Assert.AreEqual(1, leidas.Count);
            Assert.AreEqual("abcdefghij0123456789", leidas[0].Id); Assert.AreEqual(990, leidas[0].PrecioCent); Assert.AreEqual("2x1 en cañas", leidas[0].Texto);
        }

        [Test] public async Task Adaptador_IdsOLugaresQueNoValen_NoLlegaAlAlmacen()
        {
            var almacen = new AlmacenEnMemoria(); var a = new OfertasFirestore(almacen);
            Assert.IsFalse((await a.Publicar("a/b", Una())).Ok); Assert.IsFalse((await a.Publicar("bar", Una("corto"))).Ok);
            Assert.IsFalse((await a.Borrar("bar", "../x")).Ok); Assert.IsEmpty(almacen.Escrituras);
        }

        // ---- Servicio

        sealed class PuertoFalso : IOfertas
        {
            public readonly List<(string lugar, Oferta o)> Publicadas = new List<(string, Oferta)>();
            public readonly List<(string lugar, string id)> Borradas = new List<(string, string)>();
            public readonly Dictionary<string, Action<Resultado<IReadOnlyList<Oferta>>>> Escuchas = new Dictionary<string, Action<Resultado<IReadOnlyList<Oferta>>>>();
            public int Altas, Bajas;
            public Func<Task<Resultado<bool>>> Responder = () => Task.FromResult(Resultado<bool>.Exito(true));
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<Oferta>>> alCambiar)
            { Altas++; Escuchas[lugarId] = alCambiar; return new Baja(this); }
            public Task<Resultado<bool>> Publicar(string lugarId, Oferta o) { Publicadas.Add((lugarId, o)); return Responder(); }
            public Task<Resultado<bool>> Borrar(string lugarId, string id) { Borradas.Add((lugarId, id)); return Responder(); }
            sealed class Baja : IDisposable { readonly PuertoFalso p; public Baja(PuertoFalso p) { this.p = p; } public void Dispose() { p.Bajas++; } }
        }

        sealed class AvisosFalsos : IAvisosPublicos
        {
            public readonly Dictionary<string, Action<Resultado<IReadOnlyList<Aviso>>>> Escuchas = new Dictionary<string, Action<Resultado<IReadOnlyList<Aviso>>>>();
            public int Altas, Bajas;
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<Aviso>>> alCambiar) { Altas++; Escuchas[lugarId] = alCambiar; return new Baja(this); }
            sealed class Baja : IDisposable { readonly AvisosFalsos p; public Baja(AvisosFalsos p) { this.p = p; } public void Dispose() { p.Bajas++; } }
        }

        PuertoFalso puerto; AvisosFalsos avisos; ServicioOfertas servicio; DateTime reloj;

        [SetUp] public void Preparar()
        {
            puerto = new PuertoFalso(); avisos = new AvisosFalsos(); reloj = Ahora;
            servicio = new ServicioOfertas(puerto, avisos, reloj: () => reloj, esperar: _ => Task.CompletedTask);
        }

        void Llegan(string lugar, params Oferta[] o) => puerto.Escuchas[lugar](Resultado<IReadOnlyList<Oferta>>.Exito(o));
        void LlegaAvisos(string lugar, IReadOnlyList<Aviso> a) => avisos.Escuchas[lugar](Resultado<IReadOnlyList<Aviso>>.Exito(a));

        void Cargado() { servicio.Fijar(new[] { "bar" }, 0); Llegan("bar"); }

        [Test] public async Task Publicar_ConTodoBien_EscribeConSuFinDelDia_YDevuelveElId()
        {
            Cargado();
            var r = await servicio.Publicar("bar", "  2x1 en cañas ", 990, Hoy.AddDays(5));
            Assert.AreEqual(EstadoOferta.Publicada, r.Estado);
            var (lugar, o) = puerto.Publicadas.Single();
            Assert.AreEqual("bar", lugar); Assert.AreEqual(r.Id, o.Id); Assert.IsTrue(ReglaOferta.IdValido(o.Id));
            Assert.AreEqual("2x1 en cañas", o.Texto); Assert.AreEqual(990, o.PrecioCent);
            Assert.AreEqual(ReglaOferta.FinDelDia(Hoy.AddDays(5)), o.Fin);
        }

        [Test] public async Task Publicar_PrecioNegativo_ErrorYNoLlegaAlPuerto()
        {
            var r = await servicio.Publicar("bar", "2x1 en cañas", -5, Hoy.AddDays(5));
            Assert.AreEqual(EstadoOferta.Invalida, r.Estado); CollectionAssert.AreEqual(new[] { ErrorOferta.PrecioCero }, r.Errores);
            Assert.IsEmpty(puerto.Publicadas);
        }

        [Test] public async Task Publicar_FinAyer_ErrorYNoLlegaAlPuerto()
        {
            var r = await servicio.Publicar("bar", "2x1 en cañas", null, Hoy.AddDays(-1));
            Assert.AreEqual(EstadoOferta.Invalida, r.Estado); CollectionAssert.AreEqual(new[] { ErrorOferta.FinPasado }, r.Errores);
            Assert.IsEmpty(puerto.Publicadas);
        }

        [Test] public async Task Publicar_ConTresVigentes_Rechaza_Y_ConDosVigentesYUnaCaducada_Deja()
        {
            servicio.Fijar(new[] { "bar" }, 0);
            Llegan("bar", Una("aaaaaaaaaaaaaaaaaaaa"), Una("bbbbbbbbbbbbbbbbbbbb"), Una("cccccccccccccccccccc"));
            Assert.AreEqual(EstadoOferta.Demasiadas, (await servicio.Publicar("bar", "2x1 en cañas", null, Hoy.AddDays(5))).Estado);
            Assert.IsEmpty(puerto.Publicadas);
            Llegan("bar", Una("aaaaaaaaaaaaaaaaaaaa"), Una("bbbbbbbbbbbbbbbbbbbb"), Una("cccccccccccccccccccc", finDias: -1));
            Assert.AreEqual(EstadoOferta.Publicada, (await servicio.Publicar("bar", "2x1 en cañas", null, Hoy.AddDays(5))).Estado);
        }

        [Test] public async Task Publicar_SinConfirmacion_QuedaEnCola_Y_SiLaRechazanDespues_Avisa()
        {
            Cargado();
            var tarea = new TaskCompletionSource<Resultado<bool>>(); puerto.Responder = () => tarea.Task;
            string error = null; servicio.Rechazada += e => error = e;
            var r = await servicio.Publicar("bar", "2x1 en cañas", null, Hoy.AddDays(5));
            Assert.AreEqual(EstadoOferta.EnCola, r.Estado); Assert.IsTrue(r.Ok);
            tarea.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await Task.Yield();
            Assert.AreEqual(ErroresServidor.SinPermiso, error);
        }

        [Test] public async Task Publicar_SinPermisoDelServidor_NoPermitido()
        {
            Cargado();
            puerto.Responder = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.AreEqual(EstadoOferta.NoPermitido, (await servicio.Publicar("bar", "2x1 en cañas", null, Hoy.AddDays(5))).Estado);
        }

        [Test] public async Task Publicar_SinLeerLasOfertas_NoEscribe_ParaNoSaltarseElTope()
        {
            // sin escuchar
            Assert.AreEqual(EstadoOferta.Fallo, (await servicio.Publicar("bar", "2x1 en cañas", null, Hoy.AddDays(5))).Estado);
            // cargando
            servicio.Fijar(new[] { "bar" }, 0);
            Assert.AreEqual(EstadoOferta.Fallo, (await servicio.Publicar("bar", "2x1 en cañas", null, Hoy.AddDays(5))).Estado);
            // fallida
            puerto.Escuchas["bar"](Resultado<IReadOnlyList<Oferta>>.Fallo(ErroresServidor.SinConexion));
            Assert.AreEqual(EstadoOferta.Fallo, (await servicio.Publicar("bar", "2x1 en cañas", null, Hoy.AddDays(5))).Estado);
            Assert.IsEmpty(puerto.Publicadas);
        }

        [Test] public void Refrescar_AvisaCuandoUnaOfertaCaducaSoloPorElTiempo_YNoDeMas()
        {
            var cambios = new List<string>(); servicio.Cambiado += cambios.Add;
            servicio.Fijar(new[] { "bar", "pelu" }, 0); Llegan("bar", Una()); Llegan("pelu");
            cambios.Clear();
            servicio.Refrescar(); CollectionAssert.IsEmpty(cambios);
            reloj = Una().Fin.AddMinutes(1);
            servicio.Refrescar(); CollectionAssert.AreEqual(new[] { "bar" }, cambios);
            servicio.Refrescar(); Assert.AreEqual(1, cambios.Count, "Solo avisa una vez por cambio.");
        }

        [Test] public void UnFalloDeAvisos_ConservaLosUltimosBuenos_Y_Reintenta()
        {
            servicio.Fijar(new[] { "bar" }, 0); var o = Una(); Llegan("bar", o);
            LlegaAvisos("bar", Avisos(o.Id, 3)); Assert.IsFalse(servicio.Hay("bar"));
            avisos.Escuchas["bar"](Resultado<IReadOnlyList<Aviso>>.Fallo(ErroresServidor.SinConexion));
            Assert.IsFalse(servicio.Hay("bar"), "La oferta quitada por tres avisos no reaparece.");
            Assert.AreEqual(1, avisos.Altas);
            servicio.Fijar(new[] { "bar" }, 1); Assert.AreEqual(1, avisos.Altas);
            servicio.Fijar(new[] { "bar" }, 1 + ParametrosNegocio.AportesSegundosReintento); Assert.AreEqual(2, avisos.Altas);
        }

        [Test] public async Task Adaptador_UnaOfertaPropiaEnCola_SinHoraDelServidor_SeLeeConLaHoraActual()
        {
            var almacen = new AlmacenEnMemoria(); var a = new OfertasFirestore(almacen);
            almacen.Poner("lugares/bar/ofertas/abcdefghij0123456789", new Dictionary<string, object>
                { ["texto"] = "En cola", ["fin"] = DateTime.UtcNow.AddDays(2), ["creado"] = null });
            IReadOnlyList<Oferta> leidas = null;
            using (a.Escuchar("bar", r => { if (r.Ok) leidas = r.Valor; })) { }
            await Task.Yield();
            Assert.AreEqual(1, leidas.Count);
            Assert.That((DateTime.UtcNow - leidas[0].Creado).TotalSeconds, Is.InRange(-5, 5));
        }

        [Test] public async Task Borrar_LlegaAlPuerto_Y_IdsMalosNo()
        {
            Assert.AreEqual(EstadoOferta.Publicada, (await servicio.Borrar("bar", "abcdefghij0123456789")).Estado);
            Assert.AreEqual(("bar", "abcdefghij0123456789"), puerto.Borradas.Single());
            Assert.AreEqual(EstadoOferta.Fallo, (await servicio.Borrar("bar", "../x")).Estado); Assert.AreEqual(1, puerto.Borradas.Count);
        }

        [TestCase("sinSesion", false)] [TestCase("cliente", false)] [TestCase("negocio", true)]
        public void SoloUnNegocioConSesionPuede(string caso, bool puede)
        {
            var almacen = new AlmacenEnMemoria(); var auth = new CuentasFalsas();
            var cuentas = new ServicioCuentas(auth, null, new PreferenciasMinimas(), Task.Delay, almacen);
            var s = new ServicioOfertas(puerto, avisos, cuentas);
            Assert.AreSame(s, cuentas.Ofertas);
            if (caso != "sinSesion")
            {
                almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = caso }); auth.Poner(CuentasFalsas.Ana);
            }
            Assert.AreEqual(puede, s.Puede);
        }

        sealed class PreferenciasMinimas : IPreferencias
        {
            readonly Dictionary<string, string> d = new Dictionary<string, string>();
            public string Leer(string c) => d.TryGetValue(c, out var v) ? v : null;
            public void Guardar(string c, string v) => d[c] = v;
            public void Borrar(string c) => d.Remove(c);
        }

        [Test] public void Escucha_LasOfertasLlegan_YSusAvisosSoloSiHayAlguna()
        {
            servicio.Fijar(new[] { "bar", "pelu" }, 0);
            Assert.AreEqual(2, puerto.Altas); Assert.AreEqual(0, avisos.Altas, "Sin ofertas no se escuchan los avisos.");
            Llegan("bar"); Assert.AreEqual(0, avisos.Altas);
            var o = Una(); Llegan("bar", o);
            Assert.AreEqual(1, avisos.Altas); Assert.IsTrue(servicio.Hay("bar")); Assert.IsFalse(servicio.Hay("pelu"));
            Llegan("bar", o, Una("kkkkkkkkkkkkkkkkkkkk")); Assert.AreEqual(1, avisos.Altas, "No se vuelve a escuchar.");
        }

        [Test] public void TresAvisos_QuitanLaOferta_DosNo_Y_AvisaDelCambio()
        {
            var cambios = new List<string>(); servicio.Cambiado += cambios.Add;
            servicio.Fijar(new[] { "bar" }, 0); var o = Una(); Llegan("bar", o);
            cambios.Clear();
            LlegaAvisos("bar", Avisos(o.Id, 2)); Assert.IsTrue(servicio.Hay("bar")); Assert.AreEqual(2, servicio.Caducadas("bar", o));
            LlegaAvisos("bar", Avisos(o.Id, 3)); Assert.IsFalse(servicio.Hay("bar")); CollectionAssert.Contains(cambios, "bar");
            Assert.AreEqual(1, servicio.Publicadas("bar").Count, "El dueño la sigue viendo para borrarla.");
        }

        [Test] public void LaOfertaCaducaConElReloj_SinNuevosDatos()
        {
            servicio.Fijar(new[] { "bar" }, 0); var o = Una(); Llegan("bar", o);
            Assert.IsTrue(servicio.Hay("bar"));
            reloj = o.Fin.AddMinutes(1);
            Assert.IsFalse(servicio.Hay("bar")); Assert.IsEmpty(servicio.Publicadas("bar"));
        }

        [Test] public void SalirDeLaLista_ParaDeEscucharOfertasYAvisos_Y_Olvida()
        {
            var cambios = new List<string>(); servicio.Cambiado += cambios.Add;
            servicio.Fijar(new[] { "bar" }, 0); Llegan("bar", Una()); cambios.Clear();
            servicio.Fijar(new string[0], 1);
            Assert.AreEqual(1, puerto.Bajas); Assert.AreEqual(1, avisos.Bajas); Assert.IsFalse(servicio.Hay("bar"));
            CollectionAssert.Contains(cambios, "bar");
        }

        [Test] public void Retener_MantieneElLugarAunqueLaListaNoLoPida()
        {
            servicio.Retener("bar"); servicio.Fijar(new string[0], 0);
            Assert.AreEqual(EstadoLectura.Cargando, servicio.Estado("bar")); Assert.AreEqual(0, puerto.Bajas);
            Llegan("bar"); Assert.AreEqual(EstadoLectura.Cargada, servicio.Estado("bar"));
            servicio.Retener(null); servicio.Fijar(new string[0], 1); Assert.AreEqual(EstadoLectura.NoEscuchada, servicio.Estado("bar"));
        }

        [Test] public void UnFalloDeLectura_DejaSinOfertas_Y_ReintentaPasadoElTiempo()
        {
            servicio.Fijar(new[] { "bar" }, 0); Llegan("bar", Una());
            puerto.Escuchas["bar"](Resultado<IReadOnlyList<Oferta>>.Fallo(ErroresServidor.SinConexion));
            Assert.AreEqual(EstadoLectura.Fallida, servicio.Estado("bar")); Assert.IsFalse(servicio.Hay("bar"));
            servicio.Fijar(new[] { "bar" }, 1); Assert.AreEqual(1, puerto.Altas);
            servicio.Fijar(new[] { "bar" }, 1 + ParametrosNegocio.AportesSegundosReintento); Assert.AreEqual(2, puerto.Altas);
        }

        [Test] public void Parar_DejaDeEscucharTodo()
        {
            servicio.Fijar(new[] { "bar" }, 0); Llegan("bar", Una()); servicio.Parar();
            Assert.AreEqual(1, puerto.Bajas); Assert.AreEqual(1, avisos.Bajas); Assert.IsFalse(servicio.Hay("bar"));
        }

        [Test] public void SeEscuchaConLosLugaresDeLosAportes_SalvoLosPublicos()
        {
            var lugares = new ServicioLugares(new RepositorioDos()); lugares.Cargar();
            var aportes = new ServicioAportesLugares(new AportesNinguno(), lugares, ofertas: servicio);
            aportes.Actualizar("bar", () => new[] { "parque" }, 0);
            CollectionAssert.AreEquivalent(new[] { "bar" }, puerto.Escuchas.Keys);
            var cambios = new List<string>(); aportes.Cambiado += cambios.Add;
            Llegan("bar", Una());
            CollectionAssert.Contains(cambios, "bar");
            aportes.Parar(); Assert.AreEqual(1, puerto.Bajas);
        }

        sealed class RepositorioDos : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[]
            {
                new Lugar("bar", "Bar", "Bar", Plantilla.Hosteleria, new Coordenada(0, 0)),
                new Lugar("parque", "Parque", "Parque", Plantilla.ServicioLocal, new Coordenada(0, 0), publico: true),
            });
        }

        sealed class AportesNinguno : IAportesPublicos
        {
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<AportePrecio>>> alCambiar) => null;
            public Task<Resultado<IReadOnlyList<AportePrecio>>> LeerDelServidor(string lugarId) =>
                Task.FromResult(Resultado<IReadOnlyList<AportePrecio>>.Exito(new AportePrecio[0]));
        }
    }
}
