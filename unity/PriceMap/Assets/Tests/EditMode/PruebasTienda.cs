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
    /// <summary>Historia 5.1, parte 1: catálogo de cosméticos, regla de la tienda y compra y equipo en ServicioProgreso.</summary>
    public class PruebasTienda
    {
        // ── Catálogo ──

        [Test] public void Catalogo_SieteCosmeticos_ConSusPrecios()
        {
            var precios = CatalogoCosmeticos.Todos.ToDictionary(c => c.Id, c => c.Precio);
            CollectionAssert.AreEquivalent(new Dictionary<string, int>
            {
                ["posicion/clasica"] = 0, ["posicion/dorada"] = 150, ["posicion/neon"] = 200, ["posicion/coche"] = 200,
                ["ruta/clasica"] = 0, ["ruta/discontinua"] = 100, ["ruta/dorada"] = 250,
            }, precios);
            Assert.AreEqual("posicion/clasica", CatalogoCosmeticos.Clasica(TipoCosmetico.Posicion).Id);
            Assert.AreEqual("ruta/clasica", CatalogoCosmeticos.Clasica(TipoCosmetico.Ruta).Id);
            Assert.True(CatalogoCosmeticos.Clasica(TipoCosmetico.Ruta).Gratis);
            Assert.AreEqual(TipoCosmetico.Ruta, CatalogoCosmeticos.De("ruta/dorada").Tipo);
            Assert.IsNull(CatalogoCosmeticos.De("ruta/arcoiris")); Assert.IsNull(CatalogoCosmeticos.De(null));
            Assert.True(CatalogoCosmeticos.Todos.All(c => c.Id.StartsWith(CatalogoCosmeticos.Clave(c.Tipo) + "/")));
        }

        [Test] public void Catalogo_IgualQueEnLasReglasDeFirestore()
        {
            var ruta = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "firebase", "firestore.rules"));
            var reglas = System.IO.File.ReadAllText(ruta);
            int inicio = reglas.IndexOf("function compraValida", StringComparison.Ordinal);
            Assert.GreaterOrEqual(inicio, 0, "Falta compraValida en firestore.rules");
            int fin = reglas.IndexOf("function compraDe", inicio, StringComparison.Ordinal);
            Assert.Greater(fin, inicio, "Falta compraDe tras compraValida en firestore.rules");
            var funcion = reglas.Substring(inicio, fin - inicio);
            foreach (var c in CatalogoCosmeticos.Todos.Where(c => !c.Gratis))
                StringAssert.Contains($"compraDe(nuevas, compras, '{c.Id}', {c.Precio})", funcion);
            Assert.AreEqual(CatalogoCosmeticos.Todos.Count(c => !c.Gratis), funcion.Split(new[] { "compraDe(" }, StringSplitOptions.None).Length - 1);

            // equipadosValidos: por tipo, la clásica y la lista exacta de los de pago (si no, se compra y no se equipa)
            int eq = reglas.IndexOf("function equipadosValidos", StringComparison.Ordinal);
            Assert.GreaterOrEqual(eq, 0, "Falta equipadosValidos en firestore.rules");
            int finEq = reglas.IndexOf("\n    }", eq, StringComparison.Ordinal);
            Assert.Greater(finEq, eq);
            var equipar = reglas.Substring(eq, finEq - eq);
            var evaluacion = System.Text.RegularExpressions.Regex.Match(reglas,
                @"d\.cosmeticoId in \[([^\]]+)\]");
            Assert.True(evaluacion.Success, "Falta el catálogo de eventoEvaluacionValido.");
            var idsEvaluacion = evaluacion.Groups[1].Value.Split(',').Select(id => id.Trim().Trim('\''));
            CollectionAssert.AreEquivalent(CatalogoCosmeticos.Todos.Where(c => !c.Gratis).Select(c => c.Id), idsEvaluacion);
            foreach (TipoCosmetico tipo in Enum.GetValues(typeof(TipoCosmetico)))
            {
                var clave = CatalogoCosmeticos.Clave(tipo);
                StringAssert.Contains($"e.{clave} == '{CatalogoCosmeticos.Clasica(tipo).Id}'", equipar);
                var lista = string.Join(", ", CatalogoCosmeticos.DeTipo(tipo).Where(c => !c.Gratis).Select(c => $"'{c.Id}'"));
                StringAssert.Contains($"e.{clave} in [{lista}]", equipar);
            }
        }

        // ── Regla ──

        static readonly IReadOnlyDictionary<TipoCosmetico, string> NadaEquipado = new Dictionary<TipoCosmetico, string>();

        static EstadoCosmetico Estado(string id, long monedas, string[] compras = null, IReadOnlyDictionary<TipoCosmetico, string> equipados = null) =>
            ReglaTienda.Estado(CatalogoCosmeticos.De(id), monedas, compras ?? new string[0], equipados ?? NadaEquipado);

        [Test] public void Regla_Abrir_ClasicasEquipadas_DiscontinuaComprar_DoradaFaltan130()
        {
            Assert.AreEqual(AccionCosmetico.Equipado, Estado("posicion/clasica", 120).Accion);
            Assert.AreEqual(AccionCosmetico.Equipado, Estado("ruta/clasica", 120).Accion);
            Assert.AreEqual(AccionCosmetico.Comprar, Estado("ruta/discontinua", 120).Accion);
            Assert.AreEqual(new EstadoCosmetico(AccionCosmetico.Faltan, 130), Estado("ruta/dorada", 120));
            Assert.AreEqual(new EstadoCosmetico(AccionCosmetico.Faltan, 30), Estado("posicion/dorada", 120));
        }

        [Test] public void Regla_Comprado_SeEquipa_YLaClasicaPasaAEquipar()
        {
            var compras = new[] { "ruta/discontinua" };
            Assert.AreEqual(AccionCosmetico.Equipar, Estado("ruta/discontinua", 0, compras).Accion);
            var equipados = new Dictionary<TipoCosmetico, string> { [TipoCosmetico.Ruta] = "ruta/discontinua" };
            Assert.AreEqual(AccionCosmetico.Equipado, Estado("ruta/discontinua", 0, compras, equipados).Accion);
            Assert.AreEqual(AccionCosmetico.Equipar, Estado("ruta/clasica", 0, compras, equipados).Accion);
            Assert.AreEqual(AccionCosmetico.Equipado, Estado("posicion/clasica", 0, compras, equipados).Accion);
        }

        [Test] public void Regla_EquipadoAjeno_OdeOtroTipo_LlevaLaClasica()
        {
            var equipados = new Dictionary<TipoCosmetico, string> { [TipoCosmetico.Posicion] = "posicion/neon", [TipoCosmetico.Ruta] = "posicion/clasica" };
            Assert.AreEqual(AccionCosmetico.Equipado, Estado("posicion/clasica", 500, null, equipados).Accion);
            Assert.AreEqual(AccionCosmetico.Comprar, Estado("posicion/neon", 500, null, equipados).Accion);
            Assert.AreEqual(AccionCosmetico.Equipado, Estado("ruta/clasica", 500, null, equipados).Accion);
        }

        [Test] public void Regla_SaldoJusto_Comprar_YNegativoCuentaComoCero()
        {
            Assert.AreEqual(AccionCosmetico.Comprar, Estado("posicion/neon", 200).Accion);
            Assert.AreEqual(new EstadoCosmetico(AccionCosmetico.Faltan, 150), Estado("posicion/neon", 50));
            Assert.AreEqual(new EstadoCosmetico(AccionCosmetico.Faltan, 200), Estado("posicion/neon", -10));
        }

        // ── Servicio ──

        sealed class Preferencias : IPreferencias
        {
            readonly Dictionary<string, string> datos = new Dictionary<string, string>();
            public string Leer(string clave) => datos.TryGetValue(clave, out var v) ? v : null;
            public void Guardar(string clave, string valor) => datos[clave] = valor;
            public void Borrar(string clave) => datos.Remove(clave);
        }

        const string Usuario = "usuarios/falsa";
        AlmacenEnMemoria almacen;
        CuentasFalsas auth;
        ServicioCuentas cuentas;
        ServicioProgreso progreso;

        SynchronizationContext contextoAntes;

        // Sin contexto, la respuesta de una escritura (SetResult) sigue en el momento, sin esperar al editor
        [SetUp] public void Preparar()
        {
            contextoAntes = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            almacen = new AlmacenEnMemoria(); auth = new CuentasFalsas();
            cuentas = new ServicioCuentas(auth, null, new Preferencias(), Task.Delay, almacen);
        }
        [TearDown] public void Cerrar()
        {
            progreso?.Dispose();
            SynchronizationContext.SetSynchronizationContext(contextoAntes);
        }

        void Cliente(long monedas, Dictionary<string, object> extra = null)
        {
            var campos = new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = monedas, ["xp"] = 40L };
            if (extra != null) foreach (var p in extra) campos[p.Key] = p.Value;
            almacen.Poner(Usuario, campos);
        }

        void Abrir(long monedas, Dictionary<string, object> extra = null)
        {
            Cliente(monedas, extra); auth.Poner(CuentasFalsas.Ana);
            progreso = new ServicioProgreso(cuentas, almacen);
        }

        AccionCosmetico Accion(string id) => progreso.Estado(id).Value.Accion;
        IReadOnlyDictionary<string, object> Guardado() => almacen.Leer(Usuario).Result.Valor.Campos;

        [Test] public void Coche_SinSaldo_NoEscribe()
        {
            Abrir(199);
            int antes = almacen.Escrituras.Count;
            Assert.AreEqual(new EstadoCosmetico(AccionCosmetico.Faltan, 1), progreso.Estado("posicion/coche"));
            Assert.False(progreso.Comprar("posicion/coche"));
            Assert.AreEqual(antes, almacen.Escrituras.Count);
        }

        [Test] public void Coche_ComprarYEquipar()
        {
            Abrir(200);
            Assert.True(progreso.Comprar("posicion/coche"));
            Assert.AreEqual(0, progreso.Monedas);
            progreso.Equipar("posicion/coche");
            Assert.AreEqual("posicion/coche", progreso.Equipados[TipoCosmetico.Posicion]);
        }

        [Test] public void Servicio_Abrir_120SinNada()
        {
            Abrir(120);
            Assert.AreEqual(AccionCosmetico.Equipado, Accion("posicion/clasica"));
            Assert.AreEqual(AccionCosmetico.Equipado, Accion("ruta/clasica"));
            Assert.AreEqual(AccionCosmetico.Comprar, Accion("ruta/discontinua"));
            Assert.AreEqual(new EstadoCosmetico(AccionCosmetico.Faltan, 130), progreso.Estado("ruta/dorada"));
            Assert.IsEmpty(progreso.Compras);
            Assert.AreEqual("posicion/clasica", progreso.Equipados[TipoCosmetico.Posicion]);
            Assert.AreEqual("ruta/clasica", progreso.Equipados[TipoCosmetico.Ruta]);
            Assert.IsNull(progreso.Estado("ruta/arcoiris"));
        }

        [Test] public void Servicio_Comprar_UnaEscritura_Saldo20_Equipar_YComprado()
        {
            Abrir(120);
            var comprados = new List<string>(); int avisos = 0;
            progreso.Comprado += comprados.Add; progreso.Cambiado += () => avisos++;
            int antes = almacen.Escrituras.Count;
            Assert.True(progreso.Comprar("ruta/discontinua"));
            Assert.AreEqual(antes + 1, almacen.Escrituras.Count, "Una sola escritura.");
            var campos = almacen.Escrituras.Last().campos;
            CollectionAssert.AreEquivalent(new[] { "monedas", "compras" }, campos.Keys);
            Assert.AreEqual(-100, ((Incremento)campos["monedas"]).Cantidad);
            var compras = (IReadOnlyDictionary<string, object>)campos["compras"];
            CollectionAssert.AreEquivalent(new[] { "ruta/discontinua" }, compras.Keys);
            Assert.AreSame(HoraServidor.Ahora, compras["ruta/discontinua"]);

            Assert.AreEqual(20, progreso.Monedas);
            Assert.AreEqual(40, progreso.Xp, "La XP no cambia.");
            Assert.AreEqual(AccionCosmetico.Equipar, Accion("ruta/discontinua"));
            CollectionAssert.AreEqual(new[] { "ruta/discontinua" }, progreso.Compras);
            CollectionAssert.AreEqual(new[] { "ruta/discontinua" }, comprados);
            Assert.GreaterOrEqual(avisos, 1);
            Assert.AreEqual(20L, Guardado()["monedas"]);
            Assert.IsTrue(((IReadOnlyDictionary<string, object>)Guardado()["compras"]).ContainsKey("ruta/discontinua"),
                "La clave con «/» se guarda dentro del mapa.");
        }

        [Test] public void Servicio_Comprar_AlInstante_AntesDeQueResponda()
        {
            Abrir(120);
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderEscritura = (_, __) => respuesta.Task;
            var comprados = new List<string>(); progreso.Comprado += comprados.Add;
            Assert.True(progreso.Comprar("ruta/discontinua"));
            Assert.AreEqual(20, progreso.Monedas, "Al instante.");
            Assert.AreEqual(AccionCosmetico.Equipar, Accion("ruta/discontinua"));
            Assert.IsEmpty(comprados, "Comprado cuando lo confirma el servidor.");
            Assert.False(progreso.Comprar("ruta/discontinua"), "Ya es suyo, aunque esté por confirmar.");
            respuesta.SetResult(Resultado<bool>.Exito(true));
            Assert.AreEqual(20, progreso.Monedas, "Sin restar dos veces.");
            CollectionAssert.AreEqual(new[] { "ruta/discontinua" }, comprados);
        }

        [Test] public void Servicio_Equipar_LoComprado_YLaClasicaPasaAEquipar()
        {
            Abrir(20, new Dictionary<string, object> { ["compras"] = new Dictionary<string, object> { ["ruta/discontinua"] = DateTime.UtcNow } });
            Assert.AreEqual(AccionCosmetico.Equipar, Accion("ruta/discontinua"));
            int avisos = 0; progreso.Cambiado += () => avisos++;
            Assert.True(progreso.Equipar("ruta/discontinua"));
            var campos = almacen.Escrituras.Last().campos;
            CollectionAssert.AreEquivalent(new[] { "equipados" }, campos.Keys);
            var equipados = (IReadOnlyDictionary<string, object>)campos["equipados"];
            Assert.AreEqual("ruta/discontinua", equipados["ruta"]); Assert.AreEqual(1, equipados.Count);
            Assert.AreEqual(AccionCosmetico.Equipado, Accion("ruta/discontinua"));
            Assert.AreEqual(AccionCosmetico.Equipar, Accion("ruta/clasica"));
            Assert.AreEqual(AccionCosmetico.Equipado, Accion("posicion/clasica"));
            Assert.AreEqual("ruta/discontinua", progreso.Equipados[TipoCosmetico.Ruta]);
            Assert.AreEqual(1, avisos);
            int escrituras = almacen.Escrituras.Count;
            Assert.False(progreso.Equipar("ruta/discontinua"), "Ya equipado: no escribe.");
            Assert.True(progreso.Equipar("ruta/clasica"));
            Assert.AreEqual(escrituras + 1, almacen.Escrituras.Count);
            Assert.AreEqual(AccionCosmetico.Equipar, Accion("ruta/discontinua"));
        }

        [Test] public void Servicio_EquiparNoComprado_NoEscribe()
        {
            Abrir(500);
            int antes = almacen.Escrituras.Count;
            Assert.False(progreso.Equipar("posicion/neon"));
            Assert.False(progreso.Equipar("ruta/arcoiris"));
            Assert.AreEqual(antes, almacen.Escrituras.Count);
        }

        [Test] public void Servicio_SinSaldo_Faltan150_YNoEscribe()
        {
            Abrir(50);
            Assert.AreEqual(new EstadoCosmetico(AccionCosmetico.Faltan, 150), progreso.Estado("posicion/neon"));
            int antes = almacen.Escrituras.Count;
            Assert.False(progreso.Comprar("posicion/neon"));
            Assert.AreEqual(antes, almacen.Escrituras.Count);
            Assert.AreEqual(50, progreso.Monedas);
        }

        [TestCase("ruta/discontinua", 100)] [TestCase("posicion/coche", 200)] public void Servicio_Rechazo_SaldoYEstadoVuelven_YCompraRechazada(string id, int precio)
        {
            Abrir(precio + 20);
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderEscritura = (_, __) => respuesta.Task;
            var rechazadas = new List<string>(); var comprados = new List<string>();
            progreso.CompraRechazada += rechazadas.Add; progreso.Comprado += comprados.Add;
            int avisos = 0; progreso.Cambiado += () => avisos++;
            Assert.True(progreso.Comprar(id));
            Assert.AreEqual(20, progreso.Monedas);
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.AreEqual(precio + 20, progreso.Monedas);
            Assert.AreEqual(AccionCosmetico.Comprar, Accion(id));
            Assert.IsEmpty(progreso.Compras);
            CollectionAssert.AreEqual(new[] { id }, rechazadas);
            Assert.IsEmpty(comprados);
            Assert.AreEqual(2, avisos, "Al comprar y al deshacerlo.");
            Assert.AreEqual((long)precio + 20, Guardado()["monedas"]);
        }

        [Test] public void Servicio_EquiparRechazado_SeDeshace()
        {
            Abrir(20, new Dictionary<string, object> { ["compras"] = new Dictionary<string, object> { ["ruta/discontinua"] = DateTime.UtcNow } });
            almacen.ResponderEscritura = (_, __) => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.True(progreso.Equipar("ruta/discontinua"));
            Assert.AreEqual("ruta/clasica", progreso.Equipados[TipoCosmetico.Ruta]);
            Assert.AreEqual(AccionCosmetico.Equipar, Accion("ruta/discontinua"));
        }

        [Test] public void Servicio_DosEquiposSeguidos_LaRespuestaViejaNoPisa()
        {
            Abrir(20, new Dictionary<string, object> { ["compras"] = new Dictionary<string, object> { ["ruta/discontinua"] = DateTime.UtcNow } });
            var respuestas = new List<TaskCompletionSource<Resultado<bool>>>();
            almacen.ResponderEscritura = (_, __) => { var t = new TaskCompletionSource<Resultado<bool>>(); respuestas.Add(t); return t.Task; };
            Assert.True(progreso.Equipar("ruta/discontinua"));
            Assert.True(progreso.Equipar("ruta/clasica"));
            Assert.AreEqual("ruta/clasica", progreso.Equipados[TipoCosmetico.Ruta]);
            int avisos = 0; progreso.Cambiado += () => avisos++;
            respuestas[0].SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.AreEqual("ruta/clasica", progreso.Equipados[TipoCosmetico.Ruta], "La respuesta del primero no deshace el segundo.");
            Assert.AreEqual(0, avisos);
            respuestas[1].SetResult(Resultado<bool>.Exito(true));
            Assert.AreEqual("ruta/clasica", progreso.Equipados[TipoCosmetico.Ruta]);
        }

        [Test] public void Servicio_EquiparLoPendiente_YLaCompraSeRechaza_VuelveLaClasica()
        {
            Abrir(120);
            var respuestas = new List<TaskCompletionSource<Resultado<bool>>>();
            almacen.ResponderEscritura = (_, __) => { var t = new TaskCompletionSource<Resultado<bool>>(); respuestas.Add(t); return t.Task; };
            Assert.True(progreso.Comprar("ruta/discontinua"));
            Assert.True(progreso.Equipar("ruta/discontinua"), "Se puede equipar lo que está por confirmar.");
            Assert.AreEqual("ruta/discontinua", progreso.Equipados[TipoCosmetico.Ruta]);
            respuestas[0].SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.AreEqual("ruta/clasica", progreso.Equipados[TipoCosmetico.Ruta], "Sin la compra, la clásica.");
            Assert.AreEqual(120, progreso.Monedas);
            respuestas[1].SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.AreEqual("ruta/clasica", progreso.Equipados[TipoCosmetico.Ruta]);
        }

        [Test] public void Servicio_YaComprado_LaSegundaNoEscribe_NiLasGratis()
        {
            Abrir(500);
            Assert.True(progreso.Comprar("posicion/dorada"));
            int antes = almacen.Escrituras.Count;
            Assert.False(progreso.Comprar("posicion/dorada"));
            Assert.False(progreso.Comprar("posicion/clasica"));
            Assert.False(progreso.Comprar("ruta/arcoiris"));
            Assert.AreEqual(antes, almacen.Escrituras.Count);
            Assert.AreEqual(350, progreso.Monedas);
        }

        [Test] public void Servicio_LeeComprasYEquipadosDelServidor_YDeOtroDispositivo()
        {
            Abrir(0, new Dictionary<string, object>
            {
                ["compras"] = new Dictionary<string, object> { ["posicion/neon"] = DateTime.UtcNow, ["sombrero/rojo"] = DateTime.UtcNow },
                ["equipados"] = new Dictionary<string, object> { ["posicion"] = "posicion/neon", ["ruta"] = "ruta/dorada" },
            });
            CollectionAssert.AreEqual(new[] { "posicion/neon" }, progreso.Compras, "Fuera lo que no está en el catálogo.");
            Assert.AreEqual("posicion/neon", progreso.Equipados[TipoCosmetico.Posicion]);
            Assert.AreEqual("ruta/clasica", progreso.Equipados[TipoCosmetico.Ruta], "Lo que no es suyo: la clásica.");
            int avisos = 0; progreso.Cambiado += () => avisos++;
            Cliente(0, new Dictionary<string, object>
            {
                ["compras"] = new Dictionary<string, object> { ["posicion/neon"] = DateTime.UtcNow },
                ["equipados"] = new Dictionary<string, object> { ["posicion"] = "posicion/clasica" },
            });
            Assert.AreEqual(1, avisos, "Cambiado también al cambiar lo equipado.");
            Assert.AreEqual(AccionCosmetico.Equipar, Accion("posicion/neon"));
        }

        [Test] public void Servicio_NegocioOSinSesion_NoCompraNiEquipa()
        {
            Cliente(500);
            progreso = new ServicioProgreso(cuentas, almacen);
            Assert.False(progreso.Comprar("ruta/discontinua"), "Sin sesión.");
            progreso.Dispose();
            almacen.Poner(Usuario, new Dictionary<string, object> { ["tipo"] = "negocio", ["monedas"] = 500L });
            auth.Poner(CuentasFalsas.Ana);
            progreso = new ServicioProgreso(cuentas, almacen);
            int antes = almacen.Escrituras.Count;
            Assert.False(progreso.Comprar("ruta/discontinua"));
            Assert.False(progreso.Equipar("ruta/clasica"));
            Assert.AreEqual(antes, almacen.Escrituras.Count);
        }

        [Test] public void Servicio_CerrarSesionConCompraPendiente_LaRespuestaYaNoCuenta()
        {
            Abrir(120);
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderEscritura = (_, __) => respuesta.Task;
            var rechazadas = new List<string>(); progreso.CompraRechazada += rechazadas.Add;
            Assert.True(progreso.Comprar("ruta/discontinua"));
            auth.Poner(null);
            Assert.AreEqual(0, progreso.Monedas); Assert.IsEmpty(progreso.Compras);
            respuesta.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.IsEmpty(rechazadas);
            Assert.AreEqual(0, progreso.Monedas);
        }

        [Test] public void Servicio_FotoEnColaTrasVerElServidor_SeIgnora_PeroLaCompraSeVe()
        {
            Abrir(120);
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            almacen.ResponderEscritura = (_, __) => respuesta.Task;
            Assert.True(progreso.Comprar("ruta/discontinua"));
            almacen.PonerPendiente(Usuario, new Dictionary<string, object> { ["tipo"] = "cliente", ["monedas"] = 20L, ["xp"] = 40L,
                ["compras"] = new Dictionary<string, object> { ["ruta/discontinua"] = DateTime.UtcNow } });
            Assert.AreEqual(20, progreso.Monedas, "Sin restar dos veces con la foto en cola.");
            // El servidor la confirma (la foto ya trae la compra) aunque la tarea aún no haya acabado
            almacen.Confirmar(Usuario);
            Assert.AreEqual(20, progreso.Monedas);
            Assert.AreEqual(AccionCosmetico.Equipar, Accion("ruta/discontinua"));
        }
    }
}
