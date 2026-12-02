using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor;
using Object = UnityEngine.Object;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.Adaptadores.Firebase;
using PriceMap.UI;
using PriceMap.EditorTools;

namespace PriceMap.Tests.EditMode
{
    public class PruebasEvaluacion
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


        sealed class Registro : IRegistroEventos
        {
            public readonly List<(string id, EventoEvaluacion evento)> Eventos = new List<(string, EventoEvaluacion)>();
            public bool Fallar;
            public Task Registrar(string id, EventoEvaluacion evento)
            {
                if (Fallar) throw new InvalidOperationException("Fallo de prueba");
                Eventos.Add((id, evento)); return Task.CompletedTask;
            }
        }
        sealed class Sistema : ITemaSistema { public bool EsOscuro => false; }
        Preferencias preferencias;
        Registro registro;
        ServicioEvaluacion evaluacion;
        ServicioCuentas cuentas;
        ServicioVisitas visitas;
        ServicioAportes aportes;
        ServicioProgreso progreso;
        ServicioNavegacion navegacion;
        AlmacenEnMemoria almacen;
        CuentasFalsas autenticacion;
        Lugar lugar;
        DateTime ahora;
        string IdVisita => lugar.Id + "_" + ahora.ToString("yyyyMMdd");
        static string T(string clave) => PrepararInterfaz.TextosEs[clave];
        [SetUp] public void Preparar()
        {
            ahora = DateTime.UtcNow;
            preferencias = new Preferencias(); registro = new Registro(); almacen = new AlmacenEnMemoria();
            autenticacion = new CuentasFalsas();
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = 10000L });
            cuentas = new ServicioCuentas(autenticacion, null, preferencias, Task.Delay, almacen);
            autenticacion.Poner(CuentasFalsas.Ana);
            lugar = PruebasFlujoPregunta.Lugar(new Concepto("sesion", "", "Sesión", "sesión",
                new FuentesPrecio(default, new PrecioWeb(ValorPrecio.Fijo(5000), "https://example.org", ahora.AddYears(-2)))));
            navegacion = new ServicioNavegacion(new ServicioUbicacion(new Gps(), preferencias),
                new ServicioRutas(new Rutas(), null, Task.Delay), Task.Delay, () => ahora);
            visitas = new ServicioVisitas(navegacion, cuentas, new VisitasAlmacen(almacen), preferencias, () => ahora);
            aportes = new ServicioAportes(cuentas, visitas, new AportesFirestore(almacen), _ => lugar, () => ahora);
            progreso = new ServicioProgreso(cuentas);
            evaluacion = Crear();
        }
        ServicioEvaluacion Crear() => new ServicioEvaluacion(preferencias, registro, visitas, aportes, progreso, _ => lugar);
        [TearDown] public void Cerrar()
        { evaluacion.Dispose(); aportes.Dispose(); visitas.Dispose(); progreso.Dispose(); navegacion.Terminar(); }
        void Visitar() => navegacion.Empezar(new Ruta(new[] { Punto(0), Punto(600) }, 600, 180, null), Punto(600),
            "Destino", ModoViaje.APie, lugar);
        void AbrirPregunta()
        {
            almacen.Poner("usuarios/falsa/visitas/" + IdVisita, new Dictionary<string, object>
            { ["lugarId"] = lugar.Id, ["creado"] = ahora.AddHours(-2), ["estado"] = "pendiente", ["aporteHecho"] = false });
            Assert.True(visitas.AbrirPregunta(IdVisita));
        }
        string[] Nombres => registro.Eventos.Select(e => (string)e.evento.Campos["nombre"]).ToArray();
        [Test] public void SinConsentimiento_NoGeneraIdNiRegistraVisita()
        { Visitar(); Assert.False(evaluacion.Participa); Assert.IsNull(preferencias.Leer(ServicioEvaluacion.ClaveId)); Assert.IsEmpty(Nombres); }
        [Test] public void Aceptar_VisitaConPlantilla_SinIdentificadores()
        {
            evaluacion.Elegir(true); Visitar();
            CollectionAssert.AreEqual(new[] { "visita_verificada" }, Nombres);
            var e = registro.Eventos.Single();
            Assert.True(Guid.TryParse(e.id, out _)); Assert.AreNotEqual(cuentas.Usuario.Uid, e.id);
            Assert.AreEqual("servicio_local", e.evento.Campos["plantilla"]);
            CollectionAssert.AreEquivalent(new[] { "nombre", "creado", "plantilla" }, e.evento.Campos.Keys);
            Assert.AreSame(HoraServidor.Ahora, e.evento.Campos["creado"]);
        }
        [Test] public void Aplazar_RegistraPreguntaAplazada()
        { evaluacion.Elegir(true); AbrirPregunta(); aportes.MasTarde(); CollectionAssert.AreEqual(new[] { "pregunta_aplazada" }, Nombres); }
        [Test] public async Task ConfirmarAntiguo_RespuestaAporteYConfirmacion_UnaVez()
        {
            evaluacion.Elegir(true); AbrirPregunta(); aportes.HasIdo(true); await aportes.Confirmar(); await aportes.Confirmar();
            CollectionAssert.AreEqual(new[] { "pregunta_respondida", "aporte_creado", "confirmacion" }, Nombres);
            foreach (var e in registro.Eventos.Skip(1)) Assert.AreEqual("antiguo", e.evento.Campos["frescura"]);
            Assert.AreEqual("confirmacion", registro.Eventos[1].evento.Campos["tipoAporte"]);
        }
        [Test] public async Task PrecioDistinto_NoEmiteConfirmacion()
        {
            evaluacion.Elegir(true); AbrirPregunta(); aportes.HasIdo(true); aportes.OtroPrecio(); await aportes.EnviarOtro(6000);
            CollectionAssert.AreEqual(new[] { "pregunta_respondida", "aporte_creado" }, Nombres);
            Assert.AreEqual("distinto", registro.Eventos.Last().evento.Campos["tipoAporte"]);
        }
        [Test] public void CompraDorada_UsaElCosmetico()
        {
            evaluacion.Elegir(true); progreso.Comprar(CatalogoCosmeticos.PosicionDorada);
            CollectionAssert.AreEqual(new[] { "compra_tienda" }, Nombres);
            var campos = registro.Eventos.Single().evento.Campos;
            Assert.AreEqual(CatalogoCosmeticos.PosicionDorada, campos["cosmeticoId"]);
            CollectionAssert.AreEquivalent(new[] { "nombre", "creado", "cosmeticoId" }, campos.Keys);
        }
        [Test] public void Retirar_NoRegistraMas_ConservaLoEnviadoYElId()
        {
            evaluacion.Elegir(true); Visitar(); var id = preferencias.Leer(ServicioEvaluacion.ClaveId);
            evaluacion.Elegir(false); progreso.Comprar(CatalogoCosmeticos.PosicionDorada);
            Assert.AreEqual(1, Nombres.Length); Assert.AreEqual(id, preferencias.Leer(ServicioEvaluacion.ClaveId));
            evaluacion.Dispose(); evaluacion = Crear(); Assert.False(evaluacion.Participa);
            evaluacion.Elegir(true); Assert.AreEqual(id, preferencias.Leer(ServicioEvaluacion.ClaveId));
        }
        [Test] public void ReiniciarYCerrarSesion_ConservaConsentimientoEId()
        {
            evaluacion.Elegir(true); var id = preferencias.Leer(ServicioEvaluacion.ClaveId);
            autenticacion.Poner(null); evaluacion.Dispose(); evaluacion = Crear();
            Assert.True(evaluacion.Participa); Assert.AreEqual(id, preferencias.Leer(ServicioEvaluacion.ClaveId));
        }
        [Test] public void Dispose_DesuscribeTodasLasFuentes()
        { evaluacion.Elegir(true); evaluacion.Dispose(); Visitar(); AbrirPregunta(); aportes.MasTarde(); progreso.Comprar(CatalogoCosmeticos.PosicionDorada); Assert.IsEmpty(Nombres); }
        [Test] public void FalloRegistro_NoInterrumpeLaAccion()
        { evaluacion.Elegir(true); registro.Fallar = true; Assert.DoesNotThrow(Visitar); Assert.IsEmpty(Nombres); }
        [Test] public void ListaCerrada_NoAdmiteNombreDesconocido()
        { Assert.Throws<ArgumentOutOfRangeException>(() => new EventoEvaluacion((NombreEventoEvaluacion)99)); }
        [Test] public void SinPrecioPrevio_ValorExplicito()
        { Assert.AreEqual("sin_precio", new EventoEvaluacion(NombreEventoEvaluacion.AporteCreado, Plantilla.Ocio, tipoAporte: "pionero").Campos["frescura"]); }
        [Test] public void BienvenidaYAjustes_CompartenConsentimientoYControlDelLector()
        {
            var bienvenida = new ServicioBienvenida(preferencias, new ServicioUbicacion(new Gps(), preferencias), new Avisos());
            var b = new PantallaBienvenida(bienvenida, T, evaluacion);
            var a = new PantallaAjustes(new ServicioTema(preferencias, new Sistema()), new ServicioAjustes(preferencias), textos: T, evaluacion: evaluacion);
            try
            {
                Assert.False(b.Evaluacion.Casilla.value); Assert.False(a.Evaluacion.Casilla.value);
                var control = b.Controles.Single(c => c.Elemento == b.Evaluacion.Casilla);
                Assert.False(control.Visible()); bienvenida.Siguiente(); bienvenida.Siguiente(); Assert.True(control.Visible());
                Assert.AreEqual(UnityEngine.Accessibility.AccessibilityRole.Toggle, control.Rol);
                control.Accion(); Assert.True(evaluacion.Participa); Assert.True(a.Evaluacion.Casilla.value);
                Assert.AreEqual(T(ClavesTexto.EvaluacionSi), control.Valor());
                var ajuste = a.Controles().Single(c => c.Elemento == a.Evaluacion.Casilla);
                ajuste.Accion(); Assert.False(evaluacion.Participa); Assert.False(b.Evaluacion.Casilla.value);
                Assert.AreEqual(T(ClavesTexto.EvaluacionNo), ajuste.Valor());
                b.PonerEscala(2); a.PonerEscala(2);
                Assert.True(b.ClassListContains(PantallaBienvenida.ClaseGrande)); Assert.True(a.ClassListContains(PantallaAjustes.ClaseGrande));
                StringAssert.Contains("Lo ya enviado se conserva", a.Evaluacion.Explicacion.text);
                StringAssert.Contains("cola", a.Evaluacion.Explicacion.text);
            }
            finally { b.Olvidar(); a.Olvidar(); }
        }

        sealed class Servidor : IServidor
        {
            public EstadoServidor Estado { get; set; } = EstadoServidor.Listo;
            public event Action Cambiado { add { } remove { } }
        }
        sealed class Acceso : IAccesoFirestore
        {
            public readonly List<(string ruta, IReadOnlyDictionary<string, object> campos)> Altas = new List<(string, IReadOnlyDictionary<string, object>)>();
            public TaskCompletionSource<bool> Respuesta = new TaskCompletionSource<bool>();
            public Task Agregar(string coleccion, IReadOnlyDictionary<string, object> campos)
            { Altas.Add((coleccion, campos)); return Respuesta.Task; }
            public Task<Documento> Leer(string ruta) => throw new AssertionException("La evaluación no lee");
            public Task Escribir(string ruta, IReadOnlyDictionary<string, object> campos) => throw new AssertionException("Debe usar id automático");
            public Task Borrar(string ruta) => throw new AssertionException("La evaluación no borra");
            public Task OlvidarCopia() => throw new AssertionException("No borra la cola");
            public IDisposable Escuchar(string ruta, Action<Documento> cambio, Action<Exception> fallo) => throw new AssertionException("No escucha");
            public IDisposable EscucharColeccion(string ruta, Action<IReadOnlyList<DocumentoConId>> cambio, Action<Exception> fallo) => throw new AssertionException("No escucha");
        }
        [Test] public async Task Firestore_ColaConIdAutomaticoYHoraServidor_RetirarNoRepiteNiBorra()
        {
            evaluacion.Dispose(); var acceso = new Acceso();
            evaluacion = new ServicioEvaluacion(preferencias, new RegistroFirestore(new Servidor(), acceso), visitas, aportes, progreso, _ => lugar);
            evaluacion.Elegir(true); Visitar(); evaluacion.Elegir(false);
            progreso.Comprar(CatalogoCosmeticos.PosicionDorada);
            Assert.AreEqual(1, acceso.Altas.Count);
            Assert.AreEqual("evaluacion/" + preferencias.Leer(ServicioEvaluacion.ClaveId) + "/eventos", acceso.Altas[0].ruta);
            Assert.AreSame(HoraServidor.Ahora, acceso.Altas[0].campos["creado"]);
            acceso.Respuesta.SetResult(true); await Task.Yield(); Assert.AreEqual(1, acceso.Altas.Count);
        }
        [Test] public async Task Firestore_SinPreparar_NoUsaElSdk()
        {
            var acceso = new Acceso();
            await new RegistroFirestore(new Servidor { Estado = EstadoServidor.Iniciando }, acceso)
                .Registrar(Guid.NewGuid().ToString("D"), new EventoEvaluacion(NombreEventoEvaluacion.VisitaVerificada, Plantilla.Ocio));
            Assert.IsEmpty(acceso.Altas);
            Assert.IsInstanceOf<RegistroNulo>(PriceMap.Arranque.Arranque.CrearRegistro(new ServidorNulo()));
        }

        [TestCase(true, 1f)] [TestCase(true, 2f)] [TestCase(false, 1f)] [TestCase(false, 2f)]
        public void ConsentimientoEnPanel_TextoCompletoYControlDe48(bool enBienvenida, float escala)
        {
            var textura = new RenderTexture(1080, 2400, 0);
            var panel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            panel.targetTexture = textura; panel.scaleMode = PanelScaleMode.ConstantPixelSize; panel.scale = 2.75f;
            var objeto = new GameObject("Panel de evaluación"); objeto.SetActive(false);
            var documento = objeto.AddComponent<UIDocument>(); documento.panelSettings = panel;
            documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            objeto.SetActive(true);
            PantallaBienvenida bienvenida = null; PantallaAjustes ajustes = null;
            VisualElement vista = null;
            try
            {
                FilaEvaluacion fila;
                EscalaFuente.Forzada = () => escala;
                if (enBienvenida)
                {
                    var servicio = new ServicioBienvenida(preferencias, new ServicioUbicacion(new Gps(), preferencias), new Avisos());
                    servicio.Siguiente(); servicio.Siguiente();
                    bienvenida = new PantallaBienvenida(servicio, T, evaluacion);
                    bienvenida.PonerEscala(escala); vista = bienvenida; fila = bienvenida.Evaluacion;
                }
                else
                {
                    var tema = new ServicioTema(preferencias, new Sistema()); tema.Iniciar();
                    ajustes = new PantallaAjustes(tema, new ServicioAjustes(preferencias), textos: T, evaluacion: evaluacion);
                    ajustes.PonerEscala(escala); vista = ajustes; fila = ajustes.Evaluacion;
                }
                documento.rootVisualElement.Q("hueco-perfil").Add(vista);
                void Disponer() => documento.rootVisualElement.panel.GetType().GetMethod("ValidateLayout",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(documento.rootVisualElement.panel, null);
                Disponer(); EscalaFuente.Aplicar(vista, escala); Disponer(); Disponer();
                Assert.GreaterOrEqual(fila.Casilla.worldBound.height, 47.5f);
                foreach (var etiqueta in new[] { fila.Casilla.Q<Label>(), fila.Explicacion })
                {
                    Assert.Greater(etiqueta.contentRect.width, 40);
                    var medida = etiqueta.MeasureTextSize(etiqueta.text, etiqueta.contentRect.width,
                        VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined);
                    Assert.LessOrEqual(medida.y, etiqueta.contentRect.height + 1, etiqueta.name + ": texto cortado");
                    Assert.LessOrEqual(etiqueta.worldBound.xMax, vista.worldBound.xMax + 1);
                    Assert.GreaterOrEqual(etiqueta.resolvedStyle.fontSize, escala * 12);
                }
                Assert.GreaterOrEqual(fila.Explicacion.worldBound.yMin, fila.Casilla.worldBound.yMax - 1);
                fila.Casilla.value = true; Assert.True(evaluacion.Participa);
            }
            finally
            {
                bienvenida?.Olvidar(); ajustes?.Olvidar();
                if (vista != null) EscalaFuente.Olvidar(vista);
                Object.DestroyImmediate(objeto); Object.DestroyImmediate(panel); textura.Release(); Object.DestroyImmediate(textura);
                EscalaFuente.Forzada = null;
            }
        }
    }
}
