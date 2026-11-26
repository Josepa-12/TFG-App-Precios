using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.EditorTools;
using PriceMap.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Ajustes en la nube (historia 3.6, parte 3): cada fila de la matriz con cuentas falsas y un almacén en memoria o uno
    /// que contesta cuando se le dice, el borrado que falla y la composición con el panel (entrar pone el mapa en oscuro).
    /// </summary>
    public partial class PruebasCuentas
    {
        sealed class VozCallada : IVoz
        {
            public void Hablar(string texto) { }
            public void Parar() { }
        }

        ServicioTema temaNube;
        ServicioVoz vozNube;
        ServicioAjustes ajustesNube;
        ServicioAjustesNube nube;

        /// <summary>Cuentas con ese almacén, los tres servicios de ajustes sobre las mismas preferencias y la nube encima.</summary>
        ServicioAjustesNube ConNube(IAlmacen almacen)
        {
            ConAlmacen(almacen);
            temaNube = new ServicioTema(prefs, new SistemaClaro());
            temaNube.Iniciar();
            Task Nunca(TimeSpan t, CancellationToken ct) => new TaskCompletionSource<bool>().Task;
            var navegacion = new ServicioNavegacion(new ServicioUbicacion(new UbicacionFalsa(), prefs),
                new ServicioRutas(new RutasFalsas(), null, Nunca), Nunca);
            vozNube = new ServicioVoz(navegacion, new VozCallada(), prefs);
            ajustesNube = new ServicioAjustes(prefs);
            return nube = new ServicioAjustesNube(cuentas, temaNube, vozNube, ajustesNube, registro.Add);
        }

        static IReadOnlyDictionary<string, object> Ajustes(IReadOnlyDictionary<string, object> campos) =>
            campos.TryGetValue(ServicioAjustesNube.Campo, out var a) ? a as IReadOnlyDictionary<string, object> : null;

        static Dictionary<string, object> DocumentoCon(string tipo, Dictionary<string, object> ajustes)
        {
            var campos = Campos(("tipo", tipo), ("creado", DateTime.UtcNow));
            if (ajustes != null) campos["ajustes"] = ajustes;
            return campos;
        }

        static readonly Dictionary<string, object> TodosLosAjustes = new Dictionary<string, object>
        {
            ["tema"] = "sistema", ["voz"] = "todo", ["viajeModo"] = "coche", ["animacionesReducir"] = "sistema",
        };

        static Dictionary<string, object> Todos(params (string clave, object valor)[] cambios)
        {
            var todos = new Dictionary<string, object>(TodosLosAjustes);
            foreach (var (clave, valor) in cambios) todos[clave] = valor;
            return todos;
        }

        // ───────────────────────── Matriz ─────────────────────────

        [Test]
        public void Nube_CambiarConSesion_EscribeSoloEsaClave()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, DocumentoCon("cliente", TodosLosAjustes));
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);
            Assert.IsTrue(nube.Siguiendo);
            Assert.IsEmpty(almacen.Escrituras, "Con todo en la nube no se sube nada al entrar.");

            temaNube.Elegir(PreferenciaTema.Oscuro);

            Assert.AreEqual(1, almacen.Escrituras.Count);
            var (ruta, campos) = almacen.Escrituras[0];
            Assert.AreEqual(RutaAna, ruta);
            CollectionAssert.AreEqual(new[] { "ajustes" }, campos.Keys, "Ni el tipo ni otros campos.");
            var ajustes = Ajustes(campos);
            CollectionAssert.AreEqual(new[] { "tema" }, ajustes.Keys, "Solo la clave que cambia, nunca el mapa entero.");
            Assert.AreEqual("oscuro", ajustes["tema"]);
            var guardado = Ajustes(almacen.Leer(RutaAna).Result.Valor.Campos);
            Assert.AreEqual("oscuro", guardado["tema"]);
            Assert.AreEqual("todo", guardado["voz"], "Las otras claves se quedan como estaban.");
            Assert.AreEqual("cliente", almacen.Leer(RutaAna).Result.Valor.Campos["tipo"]);
            Assert.AreEqual(Tema.Oscuro, temaNube.Actual, "Lo que llega de vuelta no lo cambia.");
            Assert.AreEqual(1, almacen.Escrituras.Count, "Lo aplicado no se vuelve a subir.");
        }

        [Test]
        public void Nube_CadaAjuste_SuClaveYSuValor()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, DocumentoCon("negocio", TodosLosAjustes));
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);

            vozNube.Elegir(ModoVoz.Importante);
            ajustesNube.ElegirModoViaje(ModoViaje.APie);
            ajustesNube.ElegirReducir(ReducirAnimaciones.Si);
            temaNube.Alternar();

            var subidas = almacen.Escrituras.Select(e => Ajustes(e.campos).Single()).ToList();
            CollectionAssert.AreEqual(new[]
            {
                new KeyValuePair<string, object>("voz", "importante"),
                new KeyValuePair<string, object>("viajeModo", "pie"),
                new KeyValuePair<string, object>("animacionesReducir", "si"),
                new KeyValuePair<string, object>("tema", "oscuro"),
            }, subidas);
        }

        [Test]
        public void Nube_FalloAlEscribir_ElCambioSeQuedaEnElMovil()
        {
            var falla = new AlmacenQueFalla(new AlmacenGuion());
            ConNube(falla);
            google.Poner(CuentasFalsas.Ana);
            falla.interior.Avisar(delMovil: false, DocumentoCon("cliente", TodosLosAjustes));
            Assert.IsTrue(nube.Siguiendo);

            vozNube.Elegir(ModoVoz.Nada);

            Assert.AreEqual(ModoVoz.Nada, vozNube.Modo);
            Assert.AreEqual("nada", prefs.Leer(ServicioVoz.ClavePreferencia));
            Assert.IsTrue(registro.Any(r => r.Contains("ajustes") && r.Contains(ErroresServidor.SinPermiso)), string.Join("\n", registro));
        }

        /// <summary>Como el de guion, pero escribir falla al momento.</summary>
        sealed class AlmacenQueFalla : IAlmacen
        {
            public readonly AlmacenGuion interior;
            public AlmacenQueFalla(AlmacenGuion interior) => this.interior = interior;
            public Task<Resultado<Documento>> Leer(string ruta) => interior.Leer(ruta);
            public IDisposable EscucharColeccion(string ruta, Action<Resultado<IReadOnlyList<DocumentoConId>>> alCambiar) =>
                interior.EscucharColeccion(ruta, alCambiar);
            public Task<Resultado<bool>> Escribir(string ruta, IReadOnlyDictionary<string, object> campos) =>
                Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            public IDisposable Escuchar(string ruta, Action<Resultado<Documento>> alCambiar) => interior.Escuchar(ruta, alCambiar);
            public Task<Resultado<bool>> Borrar(string ruta) => interior.Borrar(ruta);
            public Task<Resultado<bool>> OlvidarCopia() => interior.OlvidarCopia();
        }

        [Test]
        public void Nube_OtroMovil_LaNubeMandaAlMomentoYNoSeEscribe()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, DocumentoCon("cliente", Todos(("voz", "nada"), ("tema", "oscuro"))));
            ConNube(almacen);
            Assert.AreEqual(ModoVoz.Todo, vozNube.Modo, "Este móvil, en «todo».");

            google.Poner(CuentasFalsas.Ana);

            Assert.AreEqual(ModoVoz.Nada, vozNube.Modo);
            Assert.AreEqual("nada", prefs.Leer(ServicioVoz.ClavePreferencia), "Guardada en el móvil.");
            Assert.AreEqual(Tema.Oscuro, temaNube.Actual);
            Assert.AreEqual(PreferenciaTema.Oscuro, temaNube.Preferencia);
            Assert.AreEqual("oscuro", prefs.Leer(ServicioTema.ClavePreferencia));
            Assert.IsEmpty(almacen.Escrituras, "Lo que llega de la nube no se vuelve a subir.");
        }

        [Test]
        public void Nube_CambioDesdeOtroMovil_ModoDeViajeAPie()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, DocumentoCon("cliente", TodosLosAjustes));
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);
            int cambios = 0;
            ajustesNube.Cambiado += () => cambios++;

            almacen.Poner(RutaAna, DocumentoCon("cliente", Todos(("viajeModo", "pie"), ("animacionesReducir", "no"))));

            Assert.AreEqual(ModoViaje.APie, ajustesNube.ModoViaje);
            Assert.AreEqual(ReducirAnimaciones.No, ajustesNube.Reducir);
            Assert.AreEqual("pie", prefs.Leer(ServicioAjustes.ClaveModoViaje));
            Assert.AreEqual("no", prefs.Leer(ServicioAjustes.ClaveReducirAnimaciones));
            Assert.AreEqual(2, cambios, "La ficha y «Cómo llegar» se enteran por Cambiado.");
            Assert.IsEmpty(almacen.Escrituras);
        }

        [TestCase("tema", "rosa")]
        [TestCase("voz", "alta")]
        [TestCase("viajeModo", "bici")]
        [TestCase("animacionesReducir", "quizas")]
        [TestCase("tema", 3L)]
        public void Nube_ValorRaro_SeIgnora(string clave, object valor)
        {
            var almacen = new AlmacenEnMemoria();
            ConNube(almacen);
            temaNube.Elegir(PreferenciaTema.Claro);
            vozNube.Elegir(ModoVoz.Importante);
            ajustesNube.ElegirModoViaje(ModoViaje.APie);
            ajustesNube.ElegirReducir(ReducirAnimaciones.Si);
            var antes = new Dictionary<string, string>
            {
                ["tema"] = prefs.Leer(ServicioTema.ClavePreferencia), ["voz"] = prefs.Leer(ServicioVoz.ClavePreferencia),
                ["viaje"] = prefs.Leer(ServicioAjustes.ClaveModoViaje), ["reducir"] = prefs.Leer(ServicioAjustes.ClaveReducirAnimaciones),
            };
            almacen.Poner(RutaAna, DocumentoCon("cliente", new Dictionary<string, object> { [clave] = valor, ["color"] = "rojo" }));

            google.Poner(CuentasFalsas.Ana);

            Assert.AreEqual(PreferenciaTema.Claro, temaNube.Preferencia);
            Assert.AreEqual(ModoVoz.Importante, vozNube.Modo);
            Assert.AreEqual(ModoViaje.APie, ajustesNube.ModoViaje);
            Assert.AreEqual(ReducirAnimaciones.Si, ajustesNube.Reducir);
            Assert.AreEqual(antes["tema"], prefs.Leer(ServicioTema.ClavePreferencia));
            Assert.AreEqual(antes["voz"], prefs.Leer(ServicioVoz.ClavePreferencia));
            Assert.AreEqual(antes["viaje"], prefs.Leer(ServicioAjustes.ClaveModoViaje));
            Assert.AreEqual(antes["reducir"], prefs.Leer(ServicioAjustes.ClaveReducirAnimaciones));
        }

        [Test]
        public void Nube_AjustesQueNoSonUnMapa_SeIgnoranYSeSubenLosDelMovil()
        {
            var almacen = new AlmacenEnMemoria();
            ConNube(almacen);
            vozNube.Elegir(ModoVoz.Importante);
            almacen.Poner(RutaAna, Campos(("tipo", "cliente"), ("ajustes", "oscuro")));
            google.Poner(CuentasFalsas.Ana);
            Assert.AreEqual(ModoVoz.Importante, vozNube.Modo);
            Assert.AreEqual(PreferenciaTema.Sistema, temaNube.Preferencia);
            Assert.AreEqual(1, almacen.Escrituras.Count);
            var subidas = Ajustes(almacen.Escrituras[0].campos);
            CollectionAssert.AreEquivalent(TodosLosAjustes.Keys, subidas.Keys);
            Assert.AreEqual("importante", subidas["voz"]);
        }

        [Test]
        public void Nube_FaltanClaves_SeSubenLasDelMovilSinTocarLasQueHay()
        {
            var almacen = new AlmacenEnMemoria();
            ConNube(almacen);
            ajustesNube.ElegirModoViaje(ModoViaje.APie);
            almacen.Poner(RutaAna, DocumentoCon("cliente", new Dictionary<string, object> { ["voz"] = "nada" }));

            google.Poner(CuentasFalsas.Ana);

            Assert.AreEqual(1, almacen.Escrituras.Count);
            var subidas = Ajustes(almacen.Escrituras[0].campos);
            CollectionAssert.AreEquivalent(new[] { "tema", "viajeModo", "animacionesReducir" }, subidas.Keys, "La voz ya estaba en la nube.");
            Assert.AreEqual("pie", subidas["viajeModo"]);
            Assert.AreEqual("sistema", subidas["tema"]);
            Assert.AreEqual(ModoVoz.Nada, vozNube.Modo, "La voz de la nube manda.");
            var guardado = Ajustes(almacen.Leer(RutaAna).Result.Valor.Campos);
            CollectionAssert.AreEquivalent(TodosLosAjustes.Keys, guardado.Keys);
            Assert.AreEqual("nada", guardado["voz"]);
        }

        [Test]
        public void Nube_AntesDelTipo_SoloEnElMovilYSeSubeAlElegir()
        {
            var almacen = new AlmacenEnMemoria();
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);
            Assert.IsTrue(cuentas.Eligiendo);
            Assert.IsFalse(nube.Siguiendo, "Sin tipo no se escucha.");

            temaNube.Elegir(PreferenciaTema.Oscuro);
            Assert.IsEmpty(almacen.Escrituras, "Antes del tipo, solo en el móvil: las reglas rechazarían crear el documento sin tipo.");
            Assert.AreEqual("oscuro", prefs.Leer(ServicioTema.ClavePreferencia));

            cuentas.Elegir(TipoCuenta.Cliente);

            Assert.IsTrue(nube.Siguiendo);
            Assert.AreEqual(2, almacen.Escrituras.Count, "Primero el tipo, luego los ajustes.");
            Assert.IsTrue(almacen.Escrituras[0].campos.ContainsKey("tipo"));
            Assert.IsFalse(almacen.Escrituras[0].campos.ContainsKey("ajustes"));
            var subidas = Ajustes(almacen.Escrituras[1].campos);
            CollectionAssert.AreEquivalent(TodosLosAjustes.Keys, subidas.Keys);
            Assert.AreEqual("oscuro", subidas["tema"]);
            Assert.AreEqual(Tema.Oscuro, temaNube.Actual);
        }

        [Test]
        public void Nube_CopiaDelMovil_AplicaPeroNoSubeLoQueFalta()
        {
            var almacen = new AlmacenGuion();
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);
            almacen.Avisar(delMovil: true, DocumentoCon("cliente", new Dictionary<string, object> { ["tema"] = "oscuro" }));
            Assert.AreEqual(TipoCuenta.Cliente, cuentas.Tipo);
            Assert.IsTrue(nube.Siguiendo);
            almacen.Avisar(delMovil: true, DocumentoCon("cliente", new Dictionary<string, object> { ["tema"] = "oscuro" }));
            Assert.AreEqual(Tema.Oscuro, temaNube.Actual, "La copia del móvil también se aplica.");
            Assert.IsEmpty(almacen.escrituras, "La copia no dice qué falta en el servidor.");

            almacen.Avisar(delMovil: false, DocumentoCon("cliente", new Dictionary<string, object> { ["tema"] = "oscuro" }));
            Assert.AreEqual(1, almacen.escrituras.Count, "El servidor sí.");
            CollectionAssert.AreEquivalent(new[] { "voz", "viajeModo", "animacionesReducir" }, Ajustes(almacen.escrituras[0].campos).Keys);
        }

        [Test]
        public void Nube_SinTipoEnElServidor_NoSubeNada()
        {
            var almacen = new AlmacenGuion();
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);
            almacen.Avisar(delMovil: false, DocumentoCon("cliente", TodosLosAjustes));
            Assert.IsTrue(nube.Siguiendo, "La escucha ya está activa.");
            almacen.Avisar(delMovil: false, Campos(("nombre", "Ana")));                  // existe, sin tipo
            almacen.Avisar(delMovil: false, Campos(("tipo", "mixta"), ("nombre", "Ana"))); // tipo que no existe
            almacen.Avisar(delMovil: false, null);                                        // borrado desde otro sitio
            Assert.IsTrue(nube.Siguiendo);
            Assert.IsEmpty(almacen.escrituras.Where(e => e.campos.ContainsKey("ajustes")));
        }

        [Test]
        public void Nube_ElServidorRechazaLoQueFalta_NoSeInsiste()
        {
            var almacen = new AlmacenGuion();
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);
            var sinAjustes = DocumentoCon("cliente", null);
            almacen.Avisar(delMovil: false, sinAjustes); // el tipo: empieza a escuchar
            almacen.Avisar(delMovil: false, sinAjustes);
            Assert.AreEqual(1, almacen.escrituras.Count);
            // Rechazada: Firestore vuelve a avisar con la foto del servidor, aún sin ellas
            almacen.Avisar(delMovil: true, sinAjustes);
            almacen.Avisar(delMovil: false, sinAjustes);
            almacen.Avisar(delMovil: false, sinAjustes);
            Assert.AreEqual(1, almacen.escrituras.Count, "Una sola escritura en la sesión.");

            google.Poner(Bea); // otra sesión empieza de nuevo
            almacen.Avisar(delMovil: false, DocumentoCon("negocio", null)); // el tipo: empieza a escuchar
            almacen.Avisar(delMovil: false, DocumentoCon("negocio", null));
            Assert.AreEqual(2, almacen.escrituras.Count);
        }

        [Test]
        public void Nube_DosSobreLasMismasCuentas_Falla()
        {
            ConNube(new AlmacenEnMemoria());
            Assert.Throws<InvalidOperationException>(() => new ServicioAjustesNube(cuentas, temaNube, vozNube, ajustesNube));
        }

        [Test]
        public void Nube_SinSesion_SoloEnElMovil()
        {
            var almacen = new AlmacenEnMemoria();
            ConNube(almacen);
            temaNube.Elegir(PreferenciaTema.Oscuro);
            vozNube.Elegir(ModoVoz.Nada);
            ajustesNube.ElegirModoViaje(ModoViaje.APie);
            Assert.IsEmpty(almacen.Escrituras);
            Assert.AreEqual(0, almacen.Escuchando, "Sin sesión no se escucha nada.");
            Assert.IsFalse(nube.Siguiendo);
        }

        [Test]
        public void Nube_CerrarSesion_ElMovilSeQuedaConSusAjustesYDejaDeEscuchar()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, DocumentoCon("cliente", Todos(("tema", "oscuro"), ("voz", "importante"))));
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);
            Assert.AreEqual(Tema.Oscuro, temaNube.Actual);

            cuentas.CerrarSesion();

            Assert.IsFalse(nube.Siguiendo);
            Assert.AreEqual(0, almacen.Escuchando);
            Assert.AreEqual(Tema.Oscuro, temaNube.Actual);
            Assert.AreEqual(ModoVoz.Importante, vozNube.Modo);
            temaNube.Elegir(PreferenciaTema.Claro);
            Assert.IsEmpty(almacen.Escrituras, "Sin sesión no se sube.");
            almacen.Poner(RutaAna, DocumentoCon("cliente", Todos(("tema", "oscuro"))));
            Assert.AreEqual(Tema.Claro, temaNube.Actual, "Ni se escucha.");
        }

        [Test]
        public void Nube_OtraSesion_EscuchaSuDocumento()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, DocumentoCon("cliente", Todos(("tema", "oscuro"))));
            almacen.Poner(ServicioCuentas.RutaUsuario(Bea.Uid), DocumentoCon("negocio", Todos(("tema", "claro"))));
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);
            Assert.AreEqual(Tema.Oscuro, temaNube.Actual);
            google.Poner(Bea);
            Assert.AreEqual(Tema.Claro, temaNube.Actual);
            almacen.Poner(RutaAna, DocumentoCon("cliente", Todos(("voz", "nada"))));
            Assert.AreEqual(ModoVoz.Todo, vozNube.Modo, "La de antes ya no se escucha.");
        }

        [Test]
        public void Nube_BorradoQueFalla_VuelveElDocumentoConLosAjustesDelMovil()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, DocumentoCon("cliente", Todos(("tema", "oscuro"))));
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);
            ajustesNube.ElegirModoViaje(ModoViaje.APie);
            google.ResponderBorrar = _ => Task.FromResult(Resultado<bool>.Fallo(ErroresCuenta.SinConexion));

            cuentas.BorrarCuenta(null).Wait();

            CollectionAssert.AreEqual(new[] { RutaAna }, almacen.Borrados);
            var documento = almacen.Leer(RutaAna).Result.Valor;
            Assert.IsTrue(documento.Existe);
            Assert.AreEqual("cliente", documento.Campos["tipo"]);
            var ajustes = Ajustes(documento.Campos);
            Assert.IsNotNull(ajustes, "Vuelven los ajustes del móvil.");
            Assert.AreEqual("oscuro", ajustes["tema"]);
            Assert.AreEqual("pie", ajustes["viajeModo"]);
            CollectionAssert.AreEquivalent(TodosLosAjustes.Keys, ajustes.Keys);
            Assert.AreEqual(Tema.Oscuro, temaNube.Actual);
        }

        [Test]
        public void Nube_BorradoQueSaleBien_NoVuelveASubirNada()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, DocumentoCon("cliente", TodosLosAjustes));
            ConNube(almacen);
            google.Poner(CuentasFalsas.Ana);
            google.ResponderBorrar = _ => Task.FromResult(Resultado<bool>.Exito(true));

            cuentas.BorrarCuenta(null).Wait();

            Assert.IsNull(cuentas.Usuario);
            Assert.IsFalse(almacen.Leer(RutaAna).Result.Valor.Existe);
            Assert.IsEmpty(almacen.Escrituras);
        }

        [Test]
        public void Nube_SinVoz_ViajanLosDemas()
        {
            var almacen = new AlmacenEnMemoria();
            ConAlmacen(almacen);
            var tema = new ServicioTema(prefs, new SistemaClaro());
            tema.Iniciar();
            var ajustes = new ServicioAjustes(prefs);
            nube = new ServicioAjustesNube(cuentas, tema, null, ajustes);
            almacen.Poner(RutaAna, DocumentoCon("cliente", null));
            google.Poner(CuentasFalsas.Ana);
            CollectionAssert.AreEquivalent(new[] { "tema", "viajeModo", "animacionesReducir" }, Ajustes(almacen.Escrituras[0].campos).Keys);
            Assert.IsTrue(cuentas.ConAjustesNube);
        }

        // ───────────────────────── Composición y panel ─────────────────────────

        [Test]
        public void Nube_Componer_EntrarConElTemaOscuroEnLaNube_ElMapaPasaAOscuro()
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, DocumentoCon("cliente", Todos(("tema", "oscuro"))));
            ConAlmacen(almacen);
            var objeto = new GameObject("Pantalla de prueba");
            objetos.Add(objeto);
            objeto.SetActive(false);
            var documento = objeto.AddComponent<UIDocument>();
            documento.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PrepararInterfaz.RutaPanelSettings);
            documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(PrepararInterfaz.RutaPantallaMapa);
            pantalla = objeto.AddComponent<PantallaMapa>();
            objeto.SetActive(true);
            var tema = new ServicioTema(prefs, new SistemaClaro());
            var ajustes = new ServicioAjustes(prefs);
            Assert.IsTrue(Arranque.Arranque.Componer(new MapaFalso(), pantalla, tema, new ServicioLugares(new Repositorio()),
                new ServicioFiltro(prefs), Ahora, cuentas: cuentas, ajustes: ajustes));
            Assert.IsTrue(cuentas.ConAjustesNube, "Componer la crea.");
            Assert.AreEqual(Tema.Claro, tema.Actual, "Sin sesión, el del móvil.");
            var raiz = documento.rootVisualElement;
            Assert.IsNull(raiz.Query(className: "tema-oscuro").First());

            google.Poner(CuentasFalsas.Ana);

            Assert.AreEqual(Tema.Oscuro, tema.Actual, "Sin tocar nada.");
            Assert.IsNotNull(raiz.Query(className: "tema-oscuro").First(), "La interfaz, en oscuro.");
            Assert.AreEqual("oscuro", prefs.Leer(ServicioTema.ClavePreferencia));
            Assert.IsEmpty(almacen.Escrituras);
        }

        [Test]
        public void Nube_Componer_SinAjustesOSinAlmacen_NoLaCrea()
        {
            ConAlmacen(null);
            ComponerConPanel();
            Assert.IsFalse(cuentas.ConAjustesNube);
        }
    }
}
