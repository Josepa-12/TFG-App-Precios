using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
using Object = UnityEngine.Object;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Pantalla de la tienda (historia 5.1, parte 2) en un panel del tamaño del Redmi (1080 × 2400 a 2,75): una prueba por
    /// fila de la matriz con el progreso real sobre un almacén en memoria, 48 dp, tres tarjetas por fila, 200 % (una por
    /// fila, sin cortes), claro y oscuro y lo que dice TalkBack. La pantalla del mapa (perfil, recompensa, toast, Atrás,
    /// sesión) va en PruebasCuentas con el prefijo Tienda_.
    /// </summary>
    public class PruebasTiendaEnPanel
    {
        static string T(string clave) => PrepararInterfaz.TextosEs[clave];
        static readonly string Ruta = ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid);

        sealed class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        GameObject objeto;
        RenderTexture textura;
        PanelSettings ajustes;
        VisualElement raiz;
        SynchronizationContext contextoAntes;
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioProgreso progreso;
        PantallaTienda vista;

        [SetUp]
        public void Crear()
        {
            contextoAntes = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            Textos.Forzados = T;
            textura = new RenderTexture(1080, 2400, 0);
            ajustes = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset"));
            ajustes.targetTexture = textura;
            ajustes.scaleMode = PanelScaleMode.ConstantPixelSize;
            ajustes.scale = 2.75f;
            objeto = new GameObject("Panel del móvil");
            objeto.SetActive(false);
            var documento = objeto.AddComponent<UIDocument>();
            documento.panelSettings = ajustes;
            documento.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/PantallaMapa.uxml");
            objeto.SetActive(true);
            raiz = documento.rootVisualElement;
            almacen = new AlmacenEnMemoria();
            auth = new CuentasFalsas();
            cuentas = new ServicioCuentas(auth, null, new Preferencias(), (_, __) => Task.CompletedTask, almacen);
        }

        [TearDown]
        public void Limpiar()
        {
            vista?.Olvidar();
            if (vista != null) EscalaFuente.Olvidar(vista);
            progreso?.Dispose();
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(ajustes);
            textura.Release();
            Object.DestroyImmediate(textura);
            Textos.Forzados = null;
            EscalaFuente.Forzada = null;
            SynchronizationContext.SetSynchronizationContext(contextoAntes);
        }

        void Disponer() => raiz.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(raiz.panel, null);

        void Oscuro(bool oscuro) { raiz.Q(className: "pm-raiz").EnableInClassList("tema-oscuro", oscuro); Disponer(); }

        /// <summary>Cliente con esas monedas (y lo que se diga más), su progreso y la tienda en el hueco del perfil.</summary>
        void Abrir(long monedas, Dictionary<string, object> extra = null)
        {
            var campos = new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = monedas, ["xp"] = 40L };
            if (extra != null) foreach (var p in extra) campos[p.Key] = p.Value;
            almacen.Poner(Ruta, campos);
            auth.Poner(CuentasFalsas.Ana);
            progreso = new ServicioProgreso(cuentas, almacen);
            vista = new PantallaTienda(progreso, T);
            raiz.Q("hueco-perfil").Add(vista);
            Disponer();
        }

        TarjetaCosmetico Tarjeta(string id) => vista.TarjetaDe(id);
        static bool Activo(TarjetaCosmetico t) => t.Boton.enabledSelf;
        static readonly Dictionary<string, object> ConDiscontinua = new Dictionary<string, object>
        {
            ["compras"] = new Dictionary<string, object> { [CatalogoCosmeticos.RutaDiscontinua] = DateTime.UtcNow },
        };

        // ───────────────────────── Matriz ─────────────────────────

        [Test]
        public void Abrir_Con120_ClasicasEquipadas_DiscontinuaComprar_DoradaFaltan130()
        {
            Abrir(120);
            Assert.AreEqual("120", vista.SaldoTexto.text);
            Assert.AreEqual("120 monedas", vista.SaldoLector);
            Assert.AreEqual(7, vista.Tarjetas.Count);
            foreach (var id in new[] { CatalogoCosmeticos.PosicionClasica, CatalogoCosmeticos.RutaClasica })
            {
                var t = Tarjeta(id);
                Assert.AreEqual("Equipado", t.Boton.text, id);
                Assert.IsFalse(Activo(t), id + ": desactivado.");
                Assert.IsTrue(t.ClassListContains(PantallaTienda.ClaseEquipada), id + ": con borde de acento.");
                Assert.AreEqual("Gratis", t.PrecioTexto.text);
                Assert.AreEqual(DisplayStyle.None, t.Moneda.style.display.value);
            }
            var discontinua = Tarjeta(CatalogoCosmeticos.RutaDiscontinua);
            Assert.AreEqual("Comprar · 100", discontinua.Boton.text);
            Assert.IsTrue(Activo(discontinua));
            Assert.IsTrue(discontinua.Boton.ClassListContains(PantallaTienda.ClasePrincipal), "Comprar es el principal.");
            Assert.AreEqual("100", discontinua.PrecioTexto.text);
            Assert.AreEqual(DisplayStyle.Flex, discontinua.Moneda.style.display.value);
            var dorada = Tarjeta(CatalogoCosmeticos.RutaDorada);
            Assert.AreEqual("Te faltan 130", dorada.Boton.text);
            Assert.IsFalse(Activo(dorada));
            Assert.AreEqual("Dorada, cosmético de ruta, 250 monedas, te faltan 130 monedas, desactivado", vista.EtiquetaDe(dorada));
            Assert.AreEqual("Dorada, cosmético de posición, 150 monedas, te faltan 30 monedas, desactivado",
                vista.EtiquetaDe(Tarjeta(CatalogoCosmeticos.PosicionDorada)));
            Assert.AreEqual("Clásica, cosmético de posición, gratis, equipado, desactivado", vista.EtiquetaDe(Tarjeta(CatalogoCosmeticos.PosicionClasica)));
            Assert.AreEqual("Discontinua, cosmético de ruta, 100 monedas, comprar", vista.EtiquetaDe(discontinua));
            foreach (var t in vista.Tarjetas)
                Assert.LessOrEqual(t.Query<Button>().ToList().Count(b => b.ClassListContains(PantallaTienda.ClasePrincipal)), 1, "Un solo principal por tarjeta.");
        }

        [Test]
        public void Comprar_ConfirmarEnLaHoja_Saldo20AlMomento_YEquipar()
        {
            Abrir(120);
            vista.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
            Disponer();
            Assert.AreEqual(VistaTienda.Confirmar, vista.Vista);
            Assert.AreEqual(DisplayStyle.Flex, vista.HojaConfirmar.style.display.value);
            Assert.AreEqual("¿Comprar Discontinua por 100 monedas?", vista.TituloConfirmar.text);
            Assert.AreEqual("Te quedarán 20 monedas.", vista.ParaConfirmar.text);
            Assert.AreEqual(CatalogoCosmeticos.RutaDiscontinua, vista.VistaConfirmar.Cosmetico.Id);
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderEscritura = (_, __) => respuesta.Task;
            vista.Confirmar();
            Assert.AreEqual(VistaTienda.Tienda, vista.Vista);
            Assert.AreEqual(DisplayStyle.None, vista.HojaConfirmar.style.display.value);
            Assert.AreEqual("20", vista.SaldoTexto.text, "Al momento, sin esperar al servidor.");
            var t = Tarjeta(CatalogoCosmeticos.RutaDiscontinua);
            Assert.AreEqual("Equipar", t.Boton.text);
            Assert.IsTrue(t.Boton.ClassListContains(PantallaTienda.ClaseSecundario));
            Assert.AreEqual("Tuya", t.PrecioTexto.text);
            respuesta.SetResult(Resultado<bool>.Exito(true));
            Assert.AreEqual("20", vista.SaldoTexto.text);
        }

        [Test]
        public void Cancelar_OAtras_CierraLaHoja_SinEscribir()
        {
            Abrir(120);
            int antes = almacen.Escrituras.Count;
            vista.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
            vista.Cancelar();
            Assert.AreEqual(VistaTienda.Tienda, vista.Vista);
            vista.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
            int volver = 0; vista.Volver += () => volver++;
            Assert.IsTrue(vista.Atras());
            Assert.AreEqual(VistaTienda.Tienda, vista.Vista, "Atrás con la hoja: solo la cierra.");
            Assert.AreEqual(0, volver);
            Assert.AreEqual(antes, almacen.Escrituras.Count, "Nada escrito.");
            Assert.AreEqual("120", vista.SaldoTexto.text);
            vista.Atras();
            Assert.AreEqual(1, volver, "Atrás en la tienda: al perfil.");
        }

        [Test]
        public void Equipar_LaDiscontinua_SinConfirmar_YLaClasicaPasaAEquipar()
        {
            Abrir(20, ConDiscontinua);
            var discontinua = Tarjeta(CatalogoCosmeticos.RutaDiscontinua);
            Assert.AreEqual("Equipar", discontinua.Boton.text);
            discontinua.Pulsar();
            Assert.AreEqual(VistaTienda.Tienda, vista.Vista, "Equipar no pide confirmación.");
            Assert.AreEqual("Equipado", discontinua.Boton.text);
            Assert.IsTrue(discontinua.ClassListContains(PantallaTienda.ClaseEquipada));
            var clasica = Tarjeta(CatalogoCosmeticos.RutaClasica);
            Assert.AreEqual("Equipar", clasica.Boton.text);
            Assert.IsFalse(clasica.ClassListContains(PantallaTienda.ClaseEquipada));
            Assert.AreEqual("Equipado", Tarjeta(CatalogoCosmeticos.PosicionClasica).Boton.text, "La de posición no cambia.");
            Assert.AreEqual("Discontinua, cosmético de ruta, tuya, equipado, desactivado", vista.EtiquetaDe(discontinua));
        }

        [Test]
        public void Rechazo_ElSaldoYLaTarjetaVuelven()
        {
            Abrir(120);
            var cambiadas = new List<VisualElement>();
            vista.EtiquetaCambiada += cambiadas.Add;
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderEscritura = (_, __) => respuesta.Task;
            vista.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
            vista.Confirmar();
            Assert.AreEqual("20", vista.SaldoTexto.text);
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.AreEqual("120", vista.SaldoTexto.text);
            Assert.AreEqual("Comprar · 100", Tarjeta(CatalogoCosmeticos.RutaDiscontinua).Boton.text);
            CollectionAssert.Contains(cambiadas, vista.Saldo, "TalkBack relee el saldo.");
            CollectionAssert.Contains(cambiadas, Tarjeta(CatalogoCosmeticos.RutaDiscontinua));
        }

        [Test]
        public void CambioFuera_OtroDispositivoCompraYEquipa_SeRepinta()
        {
            Abrir(400);
            almacen.Poner(Ruta, new Dictionary<string, object>
            {
                ["tipo"] = "cliente", ["monedas"] = 250L, ["xp"] = 40L,
                ["compras"] = new Dictionary<string, object> { [CatalogoCosmeticos.PosicionDorada] = DateTime.UtcNow },
                ["equipados"] = new Dictionary<string, object> { ["posicion"] = CatalogoCosmeticos.PosicionDorada },
            });
            Assert.AreEqual("250", vista.SaldoTexto.text);
            Assert.AreEqual("Equipado", Tarjeta(CatalogoCosmeticos.PosicionDorada).Boton.text);
            Assert.AreEqual("Equipar", Tarjeta(CatalogoCosmeticos.PosicionClasica).Boton.text);
            Assert.AreEqual("Comprar · 250", Tarjeta(CatalogoCosmeticos.RutaDorada).Boton.text);
        }

        [Test]
        public void CambioFuera_ConLaHojaAbierta_SiYaNoSePuedeComprar_SeCierra()
        {
            Abrir(120);
            vista.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
            almacen.Poner(Ruta, new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = 50L, ["xp"] = 40L });
            Assert.AreEqual(VistaTienda.Tienda, vista.Vista);
            Assert.AreEqual("Te faltan 50", Tarjeta(CatalogoCosmeticos.RutaDiscontinua).Boton.text);
        }

        // ───────────────────────── Medidas ─────────────────────────

        [TestCase(false)] [TestCase(true)]
        public void PosicionDosPorFila_RutaTres_Botones48_YLaHoja(bool oscuro)
        {
            Abrir(120);
            Oscuro(oscuro);
            foreach (var tipo in new[] { TipoCosmetico.Posicion, TipoCosmetico.Ruta })
            {
                var fila = vista.Tarjetas.Where(t => t.Cosmetico.Tipo == tipo).ToList();
                Assert.AreEqual(tipo == TipoCosmetico.Posicion ? 4 : 3, fila.Count);
                Assert.AreEqual(fila[0].worldBound.y, fila[1].worldBound.y, .5f);
                if (tipo == TipoCosmetico.Posicion)
                {
                    Assert.Greater(fila[2].worldBound.y, fila[0].worldBound.yMax);
                    Assert.AreEqual(fila[2].worldBound.y, fila[3].worldBound.y, .5f);
                }
                else Assert.AreEqual(fila[0].worldBound.y, fila[2].worldBound.y, .5f);
                Assert.Less(fila[0].worldBound.xMax, fila[1].worldBound.xMin + .5f);
            }
            foreach (var t in vista.Tarjetas)
            {
                Assert.GreaterOrEqual(t.Boton.worldBound.height, 47.5f, t.name);
                Assert.LessOrEqual(t.Boton.worldBound.xMax, t.worldBound.xMax + .5f, t.name + ": el botón cabe en la tarjeta.");
            }
            Assert.GreaterOrEqual(vista.BotonAtras.worldBound.height, 47.5f);
            Assert.LessOrEqual(vista.Saldo.worldBound.xMax, vista.worldBound.xMax + .5f, "El saldo, dentro de la pantalla.");
            vista.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
            Disponer();
            Assert.GreaterOrEqual(vista.ConfirmarComprar.worldBound.height, 47.5f);
            Assert.GreaterOrEqual(vista.CancelarComprar.worldBound.height, 47.5f);
            Assert.GreaterOrEqual(vista.VistaConfirmar.worldBound.yMin, vista.TarjetaConfirmar.worldBound.yMin);
            Assert.GreaterOrEqual(vista.TituloConfirmar.worldBound.yMin, vista.VistaConfirmar.worldBound.yMax - .5f);
        }

        [Test]
        public void AlDoscientos_UnaPorFila_SinCortes()
        {
            Abrir(120);
            EscalaFuente.Forzada = () => 2f;
            vista.PonerEscala(2f);
            EscalaFuente.Aplicar(vista, 2f);
            Disponer();
            Disponer();
            var posiciones = vista.Tarjetas.Where(t => t.Cosmetico.Tipo == TipoCosmetico.Posicion).ToList();
            float hueco = posiciones[1].worldBound.yMin - posiciones[0].worldBound.yMax;
            for (int i = 2; i < posiciones.Count; i++)
                Assert.AreEqual(hueco, posiciones[i].worldBound.yMin - posiciones[i - 1].worldBound.yMax, .5f);
            var fila = vista.Tarjetas.Where(t => t.Cosmetico.Tipo == TipoCosmetico.Ruta).ToList();
            Assert.Greater(fila[1].worldBound.y, fila[0].worldBound.yMax - .5f, "Una debajo de otra.");
            float ancho = fila[0].parent.worldBound.width;
            foreach (var t in vista.Tarjetas)
            {
                Assert.GreaterOrEqual(t.worldBound.width, ancho - 1f, t.name + ": a todo lo ancho.");
                Assert.GreaterOrEqual(t.Boton.worldBound.height, 47.5f);
                foreach (var texto in new TextElement[] { t.Boton, t.Nombre, t.PrecioTexto })
                {
                    var medida = texto.MeasureTextSize(texto.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    Assert.LessOrEqual(medida.x, texto.contentRect.width + .5f, $"{texto.name} («{texto.text}») se corta.");
                }
            }
            Assert.LessOrEqual(vista.Saldo.worldBound.xMax, vista.worldBound.xMax + .5f);
        }

        static readonly Color RutaClaro = new Color32(0x2F, 0x5B, 0xEA, 255), RutaOscuro = new Color32(0x4C, 0x7D, 0xFF, 255);

        [TestCase(false)] [TestCase(true)]
        public void VistasPrevias_ColoresDelTema(bool oscuro)
        {
            Abrir(120);
            Oscuro(oscuro);
            Assert.AreEqual(oscuro ? RutaOscuro : RutaClaro, Tarjeta(CatalogoCosmeticos.RutaClasica).Vista.ColorPrincipal);
            Assert.AreEqual((Color)new Color32(0xE3, 0xB2, 0x3C, 255), Tarjeta(CatalogoCosmeticos.RutaDorada).Vista.ColorPrincipal);
            Assert.AreEqual((Color)new Color32(0x22, 0xD3, 0xEE, 255), Tarjeta(CatalogoCosmeticos.PosicionNeon).Vista.ColorPrincipal);
            Assert.AreEqual((Color)new Color32(0x2F, 0x5B, 0xEA, 255), Tarjeta(CatalogoCosmeticos.PosicionClasica).Vista.ColorPrincipal);
            var t = Tarjeta(CatalogoCosmeticos.PosicionClasica);
            Assert.AreEqual(oscuro ? RutaOscuro : RutaClaro, t.resolvedStyle.borderTopColor, "La equipada, con borde de acento.");
        }

        [Test]
        public void Catalogo_CadaCosmeticoTieneNombre()
        {
            foreach (var c in CatalogoCosmeticos.Todos)
            {
                string clave = PantallaTienda.ClaveNombre(c);
                CollectionAssert.Contains(ClavesTexto.Todas, clave, c.Id);
                Assert.IsTrue(PrepararInterfaz.TextosEs.TryGetValue(clave, out var texto) && !string.IsNullOrWhiteSpace(texto), $"Sin texto para {clave}.");
            }
        }

        [Test]
        public void Coche_ImagenEnTarjetaYConfirmacion_CentradaYAdaptada()
        {
            Abrir(500);
            var previa = Tarjeta(CatalogoCosmeticos.PosicionCoche).Vista;
            var imagen = previa.Q<ImagenCoche>();
            Assert.NotNull(imagen.image);
            Assert.AreEqual(DisplayStyle.Flex, imagen.resolvedStyle.display);
            Assert.AreEqual(previa.worldBound.center.x, imagen.worldBound.center.x, .05f);
            Assert.AreEqual(previa.worldBound.center.y, imagen.worldBound.center.y, .05f);
            float altoTarjeta = imagen.resolvedStyle.height;
            foreach (var tarjeta in vista.Tarjetas.Where(t => t.Cosmetico.Id != CatalogoCosmeticos.PosicionCoche))
            {
                var oculta = tarjeta.Vista.Q<ImagenCoche>();
                Assert.AreEqual(DisplayStyle.None, oculta.resolvedStyle.display);
                Assert.IsNull(oculta.image);
            }
            vista.Pulsar(CatalogoCosmeticos.PosicionCoche);
            Disponer();
            var confirmar = vista.VistaConfirmar.Q<ImagenCoche>();
            Assert.AreSame(imagen.image, confirmar.image);
            Assert.AreEqual(DisplayStyle.Flex, confirmar.resolvedStyle.display);
            Assert.AreEqual(vista.VistaConfirmar.worldBound.center.x, confirmar.worldBound.center.x, .05f);
            Assert.AreEqual(vista.VistaConfirmar.worldBound.center.y, confirmar.worldBound.center.y, .05f);
            Assert.AreEqual(vista.VistaConfirmar.resolvedStyle.height, confirmar.resolvedStyle.height, .05f);
            Assert.Greater(confirmar.resolvedStyle.height, altoTarjeta);
            vista.Cancelar();
            vista.Pulsar(CatalogoCosmeticos.PosicionDorada);
            Disponer();
            Assert.AreEqual(DisplayStyle.None, confirmar.resolvedStyle.display);
        }

        [Test]
        public void TalkBack_Recorrido_TituloSaldoSeccionesTarjetasYAtras()
        {
            Abrir(240);
            var etiquetas = vista.Controles().Where(c => c.Visible()).Select(c => c.Etiqueta()).ToList();
            Assert.AreEqual("Tienda", etiquetas[0]);
            Assert.AreEqual("240 monedas", etiquetas[1]);
            Assert.AreEqual("Tu posición", etiquetas[2]);
            Assert.AreEqual("Dorada, cosmético de posición, 150 monedas, comprar", etiquetas[4]);
            Assert.AreEqual("Línea de la ruta", etiquetas[7]);
            Assert.AreEqual("Dorada, cosmético de ruta, 250 monedas, te faltan 10 monedas, desactivado", etiquetas[10]);
            Assert.AreEqual(T(ClavesTexto.BienvenidaAtras), etiquetas.Last());
            Assert.AreEqual(12, etiquetas.Count);
            vista.Pulsar(CatalogoCosmeticos.PosicionDorada);
            var hoja = vista.Controles().Where(c => c.Visible()).Select(c => c.Etiqueta()).ToList();
            CollectionAssert.AreEqual(new[] { "¿Comprar Dorada por 150 monedas?", "Te quedarán 90 monedas.", "Comprar", "Cancelar" }, hoja);
        }
    }

    public partial class PruebasCuentas
    {
        /// <summary>Cliente (o lo que se diga) con monedas, su progreso y la app abierta.</summary>
        (AlmacenEnMemoria almacen, ServicioProgreso progreso) ConMonedas(long monedas, string tipo = "cliente")
        {
            var almacen = new AlmacenEnMemoria();
            var campos = new Dictionary<string, object> { ["monedas"] = monedas, ["xp"] = 40L };
            if (tipo != null) campos["tipo"] = tipo;
            almacen.Poner(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid), campos);
            ConAlmacen(almacen);
            var progreso = new ServicioProgreso(cuentas);
            google.Poner(CuentasFalsas.Ana);
            Abrir();
            return (almacen, progreso);
        }

        static bool SeVeLaFila(FilaPerfil fila) => fila != null && fila.style.display.value != DisplayStyle.None;

        void AbrirTiendaDesdeElPerfil()
        {
            pantalla.TocarAvatar();
            var fila = pantalla.Perfil.FilaDe(ClavesTexto.TiendaFila);
            Assert.IsTrue(SeVeLaFila(fila), "El cliente ve la fila «Tienda».");
            fila.Pulsar();
            Assert.IsTrue(pantalla.TiendaAbierta);
        }

        [Test]
        public void Tienda_Cliente_DesdeElPerfil_SaldoYAtrasVuelveConElFocoEnLaFila()
        {
            var (_, progreso) = ConMonedas(120);
            using (progreso)
            {
                AbrirTiendaDesdeElPerfil();
                Assert.AreSame(pantalla.Perfil.parent, pantalla.Tienda.parent, "Encima del perfil, en su hueco.");
                Assert.AreEqual("120", pantalla.Tienda.SaldoTexto.text);
                Assert.AreSame(pantalla.Tienda.Titulo, pantalla.Accesibilidad.Enfocado);
                var recorrido = pantalla.Accesibilidad.Recorrido();
                Assert.AreEqual("Tienda", recorrido[0]);
                Assert.AreEqual("120 monedas", recorrido[1]);
                CollectionAssert.Contains(recorrido, "Dorada, cosmético de ruta, 250 monedas, te faltan 130 monedas, desactivado");
                Assert.IsTrue(pantalla.Atras());
                Assert.IsFalse(pantalla.TiendaAbierta);
                Assert.IsTrue(pantalla.PerfilAbierto);
                Assert.AreSame(pantalla.Perfil.FilaDe(ClavesTexto.TiendaFila), pantalla.Accesibilidad.Enfocado);
                Assert.IsTrue(pantalla.Atras());
                Assert.IsFalse(pantalla.PerfilAbierto, "Atrás: tienda → perfil → mapa.");
            }
        }

        [TestCase("negocio")]
        public void Tienda_Negocio_SinFila(string tipo)
        {
            var (_, progreso) = ConMonedas(120, tipo);
            using (progreso)
            {
                pantalla.TocarAvatar();
                Assert.IsFalse(SeVeLaFila(pantalla.Perfil.FilaDe(ClavesTexto.TiendaFila)));
                CollectionAssert.DoesNotContain(pantalla.Accesibilidad.Recorrido(), "Tienda");
                pantalla.AbrirTienda();
                Assert.IsFalse(pantalla.TiendaAbierta);
                Assert.IsFalse(pantalla.TiendaDisponible);
            }
        }

        [Test]
        public void Tienda_SinTipo_SinFila()
        {
            var (_, progreso) = ConMonedas(120, tipo: null); // sin tipo: sale la pantalla para elegirlo
            using (progreso)
            {
                Assert.IsNotNull(cuentas.Usuario);
                Assert.IsFalse(pantalla.TiendaDisponible);
                // El perfil con las filas de la pantalla (el avatar no lo abre con la pantalla del tipo delante)
                var perfil = new PantallaPerfil(cuentas, pantalla.EntradasPerfil, c => PrepararInterfaz.TextosEs[c]);
                Assert.IsFalse(SeVeLaFila(perfil.FilaDe(ClavesTexto.TiendaFila)));
                pantalla.AbrirTienda();
                Assert.IsFalse(pantalla.TiendaAbierta);
            }
        }

        [Test]
        public void Tienda_TextoGrande_UnaPorFila()
        {
            EscalaFuente.Forzada = () => 2f; // TearDown la quita
            var (_, progreso) = ConMonedas(120);
            using (progreso)
            {
                AbrirTiendaDesdeElPerfil();
                Assert.IsTrue(pantalla.Tienda.ClassListContains(PantallaTienda.ClaseGrande));
            }
        }

        // Orden de dibujo: la zona del toast delante (después) o detrás (antes) de ese hueco, en su mismo padre
        bool ToastDelanteDe(string hueco)
        {
            var zona = arbol.Q("zona-segura-toast");
            var otro = arbol.Q(hueco);
            Assert.AreSame(zona.parent, otro.parent);
            return zona.parent.IndexOf(zona) > zona.parent.IndexOf(otro);
        }

        [Test]
        public void Tienda_Rechazo_ElToastVaDelanteDelPerfil_YVuelveAlCerrarlo()
        {
            var (almacen, progreso) = ConMonedas(400);
            using (progreso)
            {
                // Con la tienda abierta
                AbrirTiendaDesdeElPerfil();
                almacen.ResponderEscritura = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
                pantalla.Tienda.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
                pantalla.Tienda.Confirmar();
                Assert.IsTrue(ToastDelanteDe("hueco-perfil"), "Con la tienda abierta, el toast se ve.");
                pantalla.Atras();
                Assert.IsTrue(ToastDelanteDe("hueco-perfil"), "Al volver al perfil sigue delante.");
                pantalla.Atras();
                Assert.IsFalse(ToastDelanteDe("hueco-explicacion"), "Sin perfil, detrás de hueco-explicacion.");

                // El rechazo llega ya de vuelta en el perfil
                var respuesta = new TaskCompletionSource<Resultado<bool>>();
                almacen.ResponderEscritura = (_, __) => respuesta.Task;
                AbrirTiendaDesdeElPerfil();
                pantalla.Tienda.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
                pantalla.Tienda.Confirmar();
                pantalla.Atras();
                Assert.IsTrue(pantalla.PerfilAbierto);
                Assert.IsFalse(pantalla.TiendaAbierta);
                respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
                Assert.IsTrue(pantalla.Toast.Visible);
                Assert.IsTrue(ToastDelanteDe("hueco-perfil"), "Con el perfil abierto, el toast se ve.");
                pantalla.Atras();
                Assert.IsFalse(pantalla.PerfilAbierto);
                Assert.IsFalse(ToastDelanteDe("hueco-explicacion"));
            }
        }

        [Test]
        public void Tienda_SinCuenta_SinFila()
        {
            Abrir();
            pantalla.TocarAvatar();
            Assert.IsFalse(SeVeLaFila(pantalla.Perfil.FilaDe(ClavesTexto.TiendaFila)));
        }

        [Test]
        public void Tienda_Atras_ConLaHojaAbierta_SoloCierraLaHoja_YElFocoVuelveALaTarjeta()
        {
            var (_, progreso) = ConMonedas(120);
            using (progreso)
            {
                AbrirTiendaDesdeElPerfil();
                pantalla.Tienda.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
                Assert.AreSame(pantalla.Tienda.TituloConfirmar, pantalla.Accesibilidad.Enfocado);
                CollectionAssert.AreEqual(new[] { "¿Comprar Discontinua por 100 monedas?", "Te quedarán 20 monedas.", "Comprar", "Cancelar" },
                    pantalla.Accesibilidad.Recorrido());
                pantalla.Atras();
                Assert.IsTrue(pantalla.TiendaAbierta);
                Assert.AreEqual(VistaTienda.Tienda, pantalla.Tienda.Vista);
                Assert.AreSame(pantalla.Tienda.TarjetaDe(CatalogoCosmeticos.RutaDiscontinua), pantalla.Accesibilidad.Enfocado);
            }
        }

        [Test]
        public void Tienda_Rechazo_ToastYSaldoDeVuelta()
        {
            var (almacen, progreso) = ConMonedas(120);
            using (progreso)
            {
                AbrirTiendaDesdeElPerfil();
                almacen.ResponderEscritura = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
                pantalla.Tienda.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
                pantalla.Tienda.Confirmar();
                Assert.AreEqual("120", pantalla.Tienda.SaldoTexto.text);
                Assert.IsTrue(pantalla.Toast.Visible);
                CollectionAssert.Contains(anuncios, "No se ha podido comprar. Se te han devuelto las monedas.");
            }
        }

        [Test]
        public void Tienda_SesionCerrada_SeCierra()
        {
            var (_, progreso) = ConMonedas(120);
            using (progreso)
            {
                AbrirTiendaDesdeElPerfil();
                google.Poner(null);
                Assert.IsFalse(pantalla.TiendaAbierta);
            }
        }

        [Test]
        public void Tienda_EntraUnaCuentaDeNegocio_SeCierra()
        {
            // En una sesión el tipo no cambia: un negocio llega con otra cuenta
            var (almacen, progreso) = ConMonedas(120);
            using (progreso)
            {
                AbrirTiendaDesdeElPerfil();
                almacen.Poner(ServicioCuentas.RutaUsuario(Zoe.Uid), new Dictionary<string, object> { ["tipo"] = "negocio" });
                google.Poner(Zoe);
                Assert.AreEqual(TipoCuenta.Negocio, cuentas.Tipo);
                Assert.IsFalse(pantalla.TiendaAbierta);
                Assert.IsNotNull(pantalla.Perfil, "El perfil sigue, con la cuenta nueva.");
                Assert.IsFalse(SeVeLaFila(pantalla.Perfil.FilaDe(ClavesTexto.TiendaFila)));
            }
        }

        void MostrarRecompensaDePrueba() =>
            typeof(PantallaMapa).GetMethod("MostrarRecompensa", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(pantalla, new object[] { new Recompensa(10, 15, false), 40L, "Bar Pepe", false, 0L });

        [Test]
        public void Tienda_DesdeLaRecompensa_IrALaTienda_CierraYAbrePerfilYTienda()
        {
            var (_, progreso) = ConMonedas(120);
            using (progreso)
            {
                MostrarRecompensaDePrueba();
                var recompensa = pantalla.RecompensaVista;
                Assert.IsNotNull(recompensa.IrATienda);
                Assert.IsTrue(recompensa.IrATienda.ClassListContains("explicacion-ubicacion__boton--secundario"), "Secundario.");
                Assert.IsTrue(recompensa.Volver.ClassListContains("explicacion-ubicacion__boton--principal"));
                Assert.Less(recompensa.Volver.parent.IndexOf(recompensa.Volver), recompensa.IrATienda.parent.IndexOf(recompensa.IrATienda),
                    "Debajo de «Volver al mapa».");
                CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Ir a la tienda");
                Assert.AreEqual(5000, PantallaRecompensa.CierreMs);
                recompensa.PulsarTienda();
                Assert.IsNull(pantalla.RecompensaVista);
                Assert.IsTrue(pantalla.PerfilAbierto);
                Assert.IsTrue(pantalla.TiendaAbierta);
                pantalla.Atras();
                Assert.IsTrue(pantalla.PerfilAbierto);
                pantalla.Atras();
                Assert.IsFalse(pantalla.PerfilAbierto);
            }
        }

        [Test]
        public void Tienda_Recompensa_Negocio_SinIrALaTienda()
        {
            var (_, progreso) = ConMonedas(120, "negocio");
            using (progreso)
            {
                MostrarRecompensaDePrueba();
                Assert.IsNull(pantalla.RecompensaVista.IrATienda);
                pantalla.RecompensaVista.Cerrar();
            }
        }
    }
}
