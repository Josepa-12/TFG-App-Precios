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
    /// Tipo de cuenta, cliente o negocio (historia 3.4, parte 1): cada fila de la matriz con cuentas falsas y un almacén en
    /// memoria o uno que contesta cuando se le dice, la acción que espera al tipo, Salir de los adaptadores y la composición.
    /// </summary>
    public partial class PruebasCuentas
    {
        static readonly UsuarioCuenta Bea = new UsuarioCuenta("otra", "Bea López", "bea@example.com");
        static string RutaAna => ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid);

        /// <summary>Almacén que avisa solo cuando se le dice (copia del móvil, servidor o fallo) y no acaba de escribir nunca (sin conexión).</summary>
        class AlmacenGuion : IAlmacen
        {
            public readonly List<(string ruta, Action<Resultado<Documento>> alCambiar)> escuchas = new List<(string, Action<Resultado<Documento>>)>();
            public readonly List<(string ruta, IReadOnlyDictionary<string, object> campos)> escrituras = new List<(string, IReadOnlyDictionary<string, object>)>();
            public int soltadas;

            public IDisposable EscucharColeccion(string ruta, Action<Resultado<IReadOnlyList<DocumentoConId>>> alCambiar) => new Soltar(() => {});

            public Task<Resultado<Documento>> Leer(string ruta) => throw new NotSupportedException();

            public Task<Resultado<bool>> Escribir(string ruta, IReadOnlyDictionary<string, object> campos)
            {
                escrituras.Add((ruta, campos));
                return new TaskCompletionSource<Resultado<bool>>().Task; // en la cola, sin confirmar
            }

            public IDisposable Escuchar(string ruta, Action<Resultado<Documento>> alCambiar)
            {
                var escucha = (ruta, alCambiar);
                escuchas.Add(escucha);
                return new Soltar(() => { soltadas++; escuchas.Remove(escucha); });
            }

            public void Avisar(bool delMovil, IReadOnlyDictionary<string, object> campos)
            {
                foreach (var e in escuchas.ToArray())
                    e.alCambiar(Resultado<Documento>.Exito(new Documento(campos != null, campos, delMovil)));
            }

            public readonly List<string> borrados = new List<string>();
            public int copiasOlvidadas;
            /// <summary>Lo que contesta al borrar (por defecto, bien al momento).</summary>
            public Func<string, Task<Resultado<bool>>> alBorrar = _ => Task.FromResult(Resultado<bool>.Exito(true));

            public Task<Resultado<bool>> Borrar(string ruta)
            {
                borrados.Add(ruta);
                return alBorrar(ruta);
            }

            public Task<Resultado<bool>> OlvidarCopia()
            {
                copiasOlvidadas++;
                return Task.FromResult(Resultado<bool>.Exito(true));
            }

            public void Fallar(string error)
            {
                foreach (var e in escuchas.ToArray()) e.alCambiar(Resultado<Documento>.Fallo(error));
            }

            sealed class Soltar : IDisposable
            {
                Action accion;
                public Soltar(Action accion) => this.accion = accion;
                public void Dispose() { accion?.Invoke(); accion = null; }
            }
        }

        readonly List<string> registro = new List<string>();
        int cambiosTipo;
        bool pasoPorEligiendo;

        ServicioCuentas ConAlmacen(IAlmacen almacen)
        {
            registro.Clear();
            cambiosTipo = 0;
            pasoPorEligiendo = false;
            var servicio = new ServicioCuentas(google, null, prefs, (_, __) => Task.CompletedTask, almacen, registro.Add);
            servicio.TipoCambiado += () =>
            {
                cambiosTipo++;
                pasoPorEligiendo |= servicio.Eligiendo;
            };
            return cuentas = servicio;
        }

        static Dictionary<string, object> Campos(params (string clave, object valor)[] pares) =>
            pares.ToDictionary(p => p.clave, p => p.valor);

        // ───────────────────────── Matriz ─────────────────────────

        [Test]
        public void Tipo_PrimerInicio_SinDocumento_Eligiendo()
        {
            var almacen = new AlmacenEnMemoria();
            ConAlmacen(almacen);
            Assert.IsNull(cuentas.Tipo);
            Assert.IsFalse(cuentas.Eligiendo, "Sin sesión no se pregunta.");
            google.Poner(CuentasFalsas.Ana);
            Assert.IsTrue(cuentas.Eligiendo);
            Assert.IsNull(cuentas.Tipo);
            Assert.IsFalse(cuentas.EsCliente);
            Assert.AreEqual(1, cambiosTipo);
            Assert.AreEqual(1, almacen.Escuchando);
            Assert.IsEmpty(almacen.Escrituras, "Solo se escribe al elegir.");
        }

        [Test]
        public void Tipo_ElegirCliente_GuardaTipoCreadoMonedasYXp()
        {
            var almacen = new AlmacenEnMemoria();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            cuentas.Elegir(TipoCuenta.Cliente);

            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
            Assert.IsTrue(cuentas.EsCliente);
            Assert.IsFalse(cuentas.Eligiendo);
            Assert.AreEqual(1, almacen.Escrituras.Count);
            var (ruta, campos) = almacen.Escrituras[0];
            Assert.AreEqual("usuarios/falsa", ruta);
            CollectionAssert.AreEquivalent(new[] { "tipo", "creado", "monedas", "xp" }, campos.Keys);
            Assert.AreEqual("cliente", campos["tipo"]);
            Assert.AreSame(HoraServidor.Ahora, campos["creado"]);
            Assert.AreEqual(0, Convert.ToInt64(campos["monedas"]));
            Assert.AreEqual(0, Convert.ToInt64(campos["xp"]));

            var guardado = almacen.Leer(RutaAna).Result.Valor;
            Assert.IsInstanceOf<DateTime>(guardado.Campos["creado"]);
            Assert.AreEqual(0L, guardado.Campos["monedas"]);
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo, "El aviso de la escritura no cambia nada.");
        }

        [Test]
        public void Tipo_ElegirNegocio_SinMonedasYNoEsCliente()
        {
            var almacen = new AlmacenEnMemoria();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            cuentas.Elegir(TipoCuenta.Negocio);

            Assert.AreEqual(TipoCuenta.Negocio, cuentas.Tipo);
            Assert.IsFalse(cuentas.EsCliente);
            Assert.IsFalse(cuentas.Eligiendo);
            var campos = almacen.Escrituras.Single().campos;
            CollectionAssert.AreEquivalent(new[] { "tipo", "creado" }, campos.Keys);
            Assert.AreEqual("negocio", campos["tipo"]);
        }

        [TestCase("cliente", TipoCuenta.Cliente)]
        [TestCase("negocio", TipoCuenta.Negocio)]
        public void Tipo_SegundoMovil_DocumentoConTipo_NoSePregunta(string guardado, TipoCuenta esperado)
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, Campos(("tipo", guardado), ("creado", DateTime.UtcNow)));
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            Assert.AreEqual(esperado, cuentas.Tipo);
            Assert.AreEqual(esperado == TipoCuenta.Cliente, cuentas.EsCliente);
            Assert.IsFalse(pasoPorEligiendo);
            Assert.IsEmpty(almacen.Escrituras);
            cuentas.Elegir(TipoCuenta.Cliente);
            Assert.IsEmpty(almacen.Escrituras, "Sin elegir, Elegir no hace nada: el tipo no cambia.");
            Assert.AreEqual(esperado, cuentas.Tipo);
        }

        [Test]
        public void Tipo_AtrasEnLaEleccion_CierraLaSesionYSigueSinCuenta()
        {
            var almacen = new AlmacenEnMemoria();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            Assert.IsTrue(cuentas.Eligiendo);
            cuentas.CancelarEleccion();

            Assert.IsNull(cuentas.Usuario);
            Assert.AreEqual(1, google.Salidas);
            Assert.IsFalse(cuentas.Eligiendo);
            Assert.IsNull(cuentas.Tipo);
            Assert.AreEqual(0, almacen.Escuchando, "Sin sesión no se escucha nada.");
            Assert.IsEmpty(almacen.Escrituras);
            Assert.AreEqual(EntradaCuenta.Cerrada, cuentas.Entrada);

            cuentas.CancelarEleccion();
            Assert.AreEqual(1, google.Salidas, "Sin elegir nada, CancelarEleccion no hace nada.");
        }

        [Test]
        public void Tipo_CopiaDelMovilSinTipo_LlegaElServidorConTipo_NoSePregunta()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            Assert.AreEqual(RutaAna, almacen.escuchas.Single().ruta);

            almacen.Avisar(delMovil: true, campos: null);
            almacen.Avisar(delMovil: true, campos: Campos(("nombre", "Ana")));
            Assert.IsFalse(cuentas.Eligiendo, "La copia del móvil sin tipo no basta para preguntar.");
            Assert.IsNull(cuentas.Tipo);

            almacen.Avisar(delMovil: false, campos: Campos(("tipo", "negocio")));
            Assert.AreEqual(TipoCuenta.Negocio, cuentas.Tipo);
            Assert.IsFalse(pasoPorEligiendo);
        }

        [Test]
        public void Tipo_ServidorSinTipoTrasLaCopia_Eligiendo()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            almacen.Avisar(delMovil: true, campos: null);
            almacen.Avisar(delMovil: false, campos: null);
            Assert.IsTrue(cuentas.Eligiendo);
            almacen.Avisar(delMovil: false, campos: null);
            Assert.AreEqual(1, cambiosTipo, "Lo mismo otra vez no avisa.");
        }

        [Test]
        public void Tipo_OtroMovilEligeMientrasSePregunta_SeQuitaLaPregunta()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            almacen.Avisar(delMovil: false, campos: null);
            Assert.IsTrue(cuentas.Eligiendo);
            almacen.Avisar(delMovil: false, campos: Campos(("tipo", "cliente")));
            Assert.IsFalse(cuentas.Eligiendo);
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
            Assert.IsEmpty(almacen.escrituras);
        }

        [Test]
        public void Tipo_SinConexion_LaEscrituraEnLaColaYLaAppSigueConElTipo()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            almacen.Avisar(delMovil: false, campos: null);
            int hechas = 0;
            cuentas.ExigirCuenta(() => hechas++);
            Assert.AreEqual(0, hechas, "Con sesión pero sin tipo, la acción espera.");

            cuentas.Elegir(TipoCuenta.Cliente); // la escritura no acaba nunca
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
            Assert.AreEqual(1, hechas);
            Assert.AreEqual(1, almacen.escrituras.Count);

            almacen.Avisar(delMovil: true, campos: Campos(("tipo", "cliente")));
            almacen.Avisar(delMovil: true, campos: null); // aunque llegara así, en la sesión el tipo no cambia
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
            Assert.AreEqual(1, hechas);
        }

        [Test]
        public void Tipo_AccionQueExigeCuenta_PrimeraVez_SigueSoloTrasElegir()
        {
            var almacen = new AlmacenEnMemoria();
            ConAlmacen(almacen);
            int hechas = 0;
            cuentas.ExigirCuenta(() => hechas++);
            Assert.AreEqual(EntradaCuenta.Hoja, cuentas.Entrada);
            int saludos = 0;
            cuentas.HaEntrado += _ => saludos++;
            cuentas.EntrarConGoogle().Wait();

            Assert.AreSame(CuentasFalsas.Ana, cuentas.Usuario);
            Assert.AreEqual(EntradaCuenta.Cerrada, cuentas.Entrada);
            Assert.AreEqual(1, saludos);
            Assert.IsTrue(cuentas.Eligiendo);
            Assert.AreEqual(0, hechas, "Sin tipo aún no se hace.");

            cuentas.Elegir(TipoCuenta.Negocio);
            Assert.AreEqual(1, hechas);
            cuentas.ExigirCuenta(() => hechas++);
            Assert.AreEqual(2, hechas, "Con tipo, al momento.");
        }

        [Test]
        public void Tipo_AccionQueExigeCuenta_ConTipoGuardado_SigueAlEntrar()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, Campos(("tipo", "cliente")));
            ConAlmacen(almacen);
            int hechas = 0;
            cuentas.ExigirCuenta(() => hechas++);
            cuentas.EntrarConGoogle().Wait();
            Assert.AreEqual(1, hechas);
            Assert.IsFalse(pasoPorEligiendo);
        }

        [Test]
        public void Tipo_AccionQueExigeCuenta_CancelarLaEleccionLaTira()
        {
            var almacen = new AlmacenEnMemoria();
            ConAlmacen(almacen);
            int hechas = 0;
            cuentas.ExigirCuenta(() => hechas++);
            cuentas.EntrarConGoogle().Wait();
            cuentas.CancelarEleccion();
            Assert.IsNull(cuentas.Usuario);

            cuentas.Abrir();
            cuentas.EntrarConGoogle().Wait();
            cuentas.Elegir(TipoCuenta.Cliente);
            Assert.AreEqual(0, hechas, "La acción de antes ya no se hace.");
        }

        [Test]
        public void Tipo_CambioDeSesion_DejaDeEscucharLaAnteriorYEmpiezaDeNuevo()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            var deAna = almacen.escuchas.Single().alCambiar;
            almacen.Avisar(delMovil: false, campos: Campos(("tipo", "cliente")));
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
            int hechas = 0;

            google.Poner(Bea);
            Assert.AreEqual(1, almacen.soltadas);
            Assert.AreEqual("usuarios/otra", almacen.escuchas.Single().ruta);
            Assert.IsNull(cuentas.Tipo, "La nueva sesión empieza sin tipo.");
            cuentas.ExigirCuenta(() => hechas++);

            deAna(Resultado<Documento>.Exito(new Documento(true, Campos(("tipo", "negocio")), false)));
            Assert.IsNull(cuentas.Tipo, "Lo que llega de la sesión anterior no cuenta.");

            google.Poner(null);
            Assert.AreEqual(2, almacen.soltadas);
            Assert.IsEmpty(almacen.escuchas);
            google.Poner(Bea);
            almacen.Avisar(delMovil: false, campos: Campos(("tipo", "cliente")));
            Assert.AreEqual(0, hechas, "La acción que esperaba era de otra sesión.");
        }

        [Test]
        public void Tipo_MismaSesionOtraVez_NoVuelveAEscuchar()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            almacen.Avisar(delMovil: false, campos: Campos(("tipo", "cliente")));
            google.Poner(new UsuarioCuenta(CuentasFalsas.Ana.Uid, "Ana G.", null)); // otro nombre, mismo uid
            Assert.AreEqual(0, almacen.soltadas);
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
        }

        [TestCase("mixta")]
        [TestCase("Cliente")]
        [TestCase(7L)]
        public void Tipo_QueNoSeEntiende_CuentaComoSinTipoYSeRegistraSinUid(object guardado)
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, Campos(("tipo", guardado)));
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            Assert.IsNull(cuentas.Tipo);
            Assert.IsTrue(cuentas.Eligiendo);
            Assert.AreEqual(1, registro.Count);
            StringAssert.Contains("tipo-desconocido", registro[0]);
            StringAssert.DoesNotContain(CuentasFalsas.Ana.Uid, registro[0]);
            StringAssert.DoesNotContain(guardado.ToString(), registro[0]);
        }

        [Test]
        public void Tipo_FalloAlLeer_NiTipoNiPreguntaYSeRegistraElCodigo()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            almacen.Fallar(ErroresServidor.SinConexion);
            Assert.IsNull(cuentas.Tipo);
            Assert.IsFalse(cuentas.Eligiendo);
            Assert.AreEqual(0, cambiosTipo);
            StringAssert.Contains(ErroresServidor.SinConexion, registro.Single());
            StringAssert.DoesNotContain(CuentasFalsas.Ana.Uid, registro.Single());
        }

        [Test]
        public void Tipo_FalloAlLeer_LaAccionQueEsperabaSeTiraYNoSeAparcanMas()
        {
            var almacen = new AlmacenGuion();
            ConAlmacen(almacen);
            int hechas = 0;
            cuentas.ExigirCuenta(() => hechas++);
            cuentas.EntrarConGoogle().Wait();
            cuentas.ExigirCuenta(() => hechas++); // con sesión y sin tipo: espera
            almacen.Fallar(ErroresServidor.SinConexion);
            cuentas.ExigirCuenta(() => hechas++); // tras el fallo: no se aparca

            cuentas.Elegir(TipoCuenta.Cliente); // sin Eligiendo: nada
            almacen.Avisar(delMovil: false, campos: Campos(("tipo", "cliente")));
            google.Poner(Bea);
            almacen.Avisar(delMovil: false, campos: Campos(("tipo", "cliente")));
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo, "La sesión nueva empieza de nuevo.");
            Assert.AreEqual(0, hechas, "Ninguna acción de la sesión con el fallo se hace luego.");
            cuentas.ExigirCuenta(() => hechas++);
            Assert.AreEqual(1, hechas);
        }

        [Test]
        public void Arranque_LasCuentasSiguenElTipoConYSinFirebase()
        {
            Assert.IsTrue(Arranque.Arranque.CrearCuentas(new ServidorNulo(), prefs).SigueTipo);
            servidor.Estado = EstadoServidor.NoDisponible;
            Assert.IsTrue(Arranque.Arranque.CrearCuentas(servidor, prefs).SigueTipo);
            Assert.IsFalse(new ServicioCuentas(google, null, prefs, (_, __) => Task.CompletedTask).SigueTipo);
        }

        [Test]
        public void Tipo_FalloAlGuardar_SeRegistraElCodigoSinUid()
        {
            var almacen = new AlmacenGuionQueFalla();
            ConAlmacen(almacen);
            google.Poner(CuentasFalsas.Ana);
            almacen.Avisar(delMovil: false, campos: null);
            cuentas.Elegir(TipoCuenta.Cliente);
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
            StringAssert.Contains(ErroresServidor.SinPermiso, registro.Single());
            StringAssert.DoesNotContain(CuentasFalsas.Ana.Uid, registro.Single());
        }

        class AlmacenGuionQueFalla : AlmacenGuion, IAlmacen
        {
            Task<Resultado<bool>> IAlmacen.Escribir(string ruta, IReadOnlyDictionary<string, object> campos) =>
                Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
        }

        [Test]
        public void Tipo_SesionGuardadaAlCrearElServicio_SeEscuchaYa()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, Campos(("tipo", "negocio")));
            google.Poner(CuentasFalsas.Ana);
            ConAlmacen(almacen);
            Assert.AreEqual(TipoCuenta.Negocio, cuentas.Tipo);
        }

        [Test]
        public void Tipo_SinAlmacen_ComoAntes()
        {
            int hechas = 0;
            cuentas.ExigirCuenta(() => hechas++);
            servidor.Estado = EstadoServidor.Listo;
            google.Poner(CuentasFalsas.Ana); // la guardada llega con la hoja abierta
            Assert.AreEqual(1, hechas);
            Assert.IsNull(cuentas.Tipo);
            Assert.IsFalse(cuentas.Eligiendo);
            cuentas.Elegir(TipoCuenta.Cliente);
            Assert.IsNull(cuentas.Tipo);
        }

        // ───────────────────────── Dominio y adaptadores ─────────────────────────

        [Test]
        public void TiposCuenta_TextoYLectura()
        {
            Assert.AreEqual("cliente", TiposCuenta.Texto(TipoCuenta.Cliente));
            Assert.AreEqual("negocio", TiposCuenta.Texto(TipoCuenta.Negocio));
            foreach (TipoCuenta tipo in Enum.GetValues(typeof(TipoCuenta)))
            {
                Assert.IsTrue(TiposCuenta.Leer(TiposCuenta.Texto(tipo), out var leido));
                Assert.AreEqual(tipo, leido);
            }
            foreach (var malo in new[] { null, "", "Cliente", " cliente", "negocios", "mixta" })
                Assert.IsFalse(TiposCuenta.Leer(malo, out _), malo ?? "null");
            Assert.Throws<ArgumentOutOfRangeException>(() => TiposCuenta.Texto((TipoCuenta)9));
        }

        [Test]
        public void CuentasFalsas_Salir()
        {
            int avisos = 0;
            google.Cambiado += () => avisos++;
            google.Salir();
            Assert.AreEqual(0, avisos, "Sin sesión no avisa.");
            google.Poner(CuentasFalsas.Ana);
            google.Salir();
            Assert.IsNull(google.Usuario);
            Assert.AreEqual(2, avisos);
        }

        [Test]
        public void Firebase_Salir_CierraLaSesion()
        {
            auth = new AuthFalso { guardado = CuentasFalsas.Ana };
            var f = Firebase();
            Assert.AreSame(CuentasFalsas.Ana, f.Usuario);
            int avisos = 0;
            f.Cambiado += () => avisos++;
            f.Salir();
            Assert.IsNull(f.Usuario);
            Assert.AreEqual((1, 1), (auth.salidas, avisos));
            f.Salir();
            Assert.AreEqual(1, auth.salidas, "Sin sesión, nada.");
        }

        [Test]
        public void AlmacenEnMemoria_JuntaCamposYAvisa()
        {
            var almacen = new AlmacenEnMemoria();
            var avisos = new List<Documento>();
            var escucha = almacen.Escuchar("usuarios/x", r => avisos.Add(r.Valor));
            Assert.AreEqual(1, avisos.Count);
            Assert.IsFalse(avisos[0].Existe);
            Assert.IsFalse(avisos[0].DelMovil);

            almacen.Escribir("usuarios/x", Campos(("a", 1), ("mapa", Campos(("b", 2))), ("hora", HoraServidor.Ahora))).Wait();
            almacen.Escribir("usuarios/x", Campos(("c", "tres"), ("mapa", Campos(("d", 4.5f))))).Wait();
            Assert.AreEqual(3, avisos.Count);
            var campos = avisos[2].Campos;
            Assert.AreEqual(1L, campos["a"]);
            Assert.AreEqual("tres", campos["c"]);
            Assert.IsInstanceOf<DateTime>(campos["hora"]);
            var mapa = (IReadOnlyDictionary<string, object>)campos["mapa"];
            Assert.AreEqual(2L, mapa["b"]);
            Assert.AreEqual(4.5, mapa["d"]);

            escucha.Dispose();
            almacen.Escribir("usuarios/x", Campos(("a", 2))).Wait();
            Assert.AreEqual(3, avisos.Count, "Soltada, ya no avisa.");
            Assert.AreEqual(0, almacen.Escuchando);
            Assert.IsFalse(almacen.Escribir("usuarios", Campos(("a", 1))).Result.Ok, "Ruta de colección.");
            Assert.IsFalse(almacen.Escribir("usuarios/x", Campos()).Result.Ok, "Sin campos.");
        }

        [Test]
        public void Arranque_SinFirebase_ElTipoSeGuardaEnMemoria()
        {
            var falsas = Arranque.Arranque.CrearCuentas(new ServidorNulo(), prefs);
            falsas.Abrir();
            falsas.EntrarConGoogle().Wait();
            Assert.IsTrue(falsas.Eligiendo, "Con almacén: la cuenta nueva pregunta el tipo.");
            falsas.Elegir(TipoCuenta.Negocio);
            Assert.IsFalse(falsas.EsCliente);

            var captura = Arranque.CapturaPruebas.CuentasFalsas();
            captura.Abrir();
            captura.EntrarConGoogle().Wait();
            Assert.IsTrue(captura.Eligiendo);
        }
    }
}
