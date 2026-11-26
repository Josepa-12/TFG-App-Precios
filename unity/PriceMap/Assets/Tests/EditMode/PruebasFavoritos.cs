using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;

namespace PriceMap.Tests.EditMode
{
    public partial class PruebasCuentas
    {
        ServicioFavoritos PrepararFavoritos(out AlmacenEnMemoria almacen, bool entrar = true)
        {
            almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, new Dictionary<string, object> { ["tipo"] = "cliente" });
            ConAlmacen(almacen);
            var servicio = new ServicioFavoritos(almacen, cuentas);
            if (entrar) google.Poner(CuentasFalsas.Ana);
            return servicio;
        }

        sealed class AlmacenPendiente : IAlmacen
        {
            public bool FallarColeccion;
            public readonly AlmacenEnMemoria Memoria = new AlmacenEnMemoria();
            public readonly TaskCompletionSource<Resultado<bool>> Confirmacion = new TaskCompletionSource<Resultado<bool>>();
            public Task<Resultado<Documento>> Leer(string ruta) => Memoria.Leer(ruta);
            public IDisposable Escuchar(string ruta, Action<Resultado<Documento>> aviso) => Memoria.Escuchar(ruta, aviso);
            public IDisposable EscucharColeccion(string ruta, Action<Resultado<IReadOnlyList<DocumentoConId>>> aviso) {
                if (!FallarColeccion) return Memoria.EscucharColeccion(ruta, aviso);
                aviso(Resultado<IReadOnlyList<DocumentoConId>>.Fallo(ErroresServidor.SinConexion));
                return new AlSoltar(() => { });
            }
            public async Task<Resultado<bool>> Escribir(string ruta, IReadOnlyDictionary<string, object> campos)
            {
                var antes = await Memoria.Leer(ruta);
                await Memoria.Escribir(ruta, campos);
                var r = await Confirmacion.Task;
                if (!r.Ok) Memoria.Poner(ruta, antes.Valor.Existe ? antes.Valor.Campos : null);
                return r;
            }
            public Task<Resultado<bool>> Borrar(string ruta) => Memoria.Borrar(ruta);
            public Task<Resultado<bool>> OlvidarCopia() => Memoria.OlvidarCopia();
        }

        sealed class AlSoltar : IDisposable { readonly Action accion; public AlSoltar(Action accion) => this.accion = accion; public void Dispose() => accion(); }

        [Test]
        public void Favoritos_Componer_CreaServicioYCorazon()
        {
            ConAlmacen(new AlmacenEnMemoria());
            Assert.IsNull(cuentas.Favoritos);
            ComponerConPanel();
            Assert.IsNotNull(cuentas.Favoritos);
            pantalla.AbrirFicha(BarPepe);
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, pantalla.Ficha.BotonFavorito.style.display.value);
        }

        [Test]
        public async Task Favoritos_BorrarCuenta_FalloLecturaNoBorraNada()
        {
            var almacen = new AlmacenPendiente { FallarColeccion = true };
            almacen.Memoria.Poner(RutaAna, new Dictionary<string, object> { ["tipo"] = "cliente" });
            ConAlmacen(almacen); google.Poner(CuentasFalsas.Ana);
            using var f = new ServicioFavoritos(almacen, cuentas);
            await cuentas.BorrarCuenta(null);
            Assert.AreEqual(ErroresCuenta.SinConexion, cuentas.ErrorBorrado);
            Assert.IsFalse(cuentas.Borrando);
            Assert.IsEmpty(almacen.Memoria.Borrados);
            Assert.IsTrue((await almacen.Memoria.Leer(RutaAna)).Valor.Existe);
        }

        [Test]
        public async Task Favoritos_MalFormados_NoSeMuestranPeroSeBorran()
        {
            using var f = PrepararFavoritos(out var almacen);
            var ids = new[] { "punto", "otro-id", "sin-fecha", "fecha-texto" };
            foreach (var id in ids)
            {
                var campos = new Dictionary<string, object> { ["tipo"] = "lugar", ["lugarId"] = id, ["creado"] = Ahora };
                if (id == "punto") campos["tipo"] = "punto";
                if (id == "otro-id") campos["lugarId"] = "distinto";
                if (id == "sin-fecha") campos.Remove("creado");
                if (id == "fecha-texto") campos["creado"] = "ayer";
                almacen.Poner(RutaAna + "/favoritos/" + id, campos);
                Assert.IsFalse(f.Es(id));
            }
            Assert.IsEmpty(f.Favoritos);
            await cuentas.BorrarCuenta(null);
            CollectionAssert.AreEquivalent(ids.Select(id => RutaAna + "/favoritos/" + id).Append(RutaAna), almacen.Borrados);
        }

        [Test]
        public async Task Favoritos_SinConexion_SeVeAntesDeConfirmar_YFalloRevierte()
        {
            var almacen = new AlmacenPendiente();
            almacen.Memoria.Poner(RutaAna, new Dictionary<string, object> { ["tipo"] = "cliente" });
            ConAlmacen(almacen); google.Poner(CuentasFalsas.Ana);
            using var f = new ServicioFavoritos(almacen, cuentas);
            var error = new TaskCompletionSource<string>(); f.Fallo += e => error.TrySetResult(e);
            f.Guardar(BarPepe.Id);
            Assert.IsFalse(almacen.Confirmacion.Task.IsCompleted);
            Assert.IsTrue(f.Es(BarPepe.Id));
            almacen.Confirmacion.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.AreEqual(ErroresServidor.SinPermiso, await error.Task);
            Assert.IsFalse(f.Es(BarPepe.Id));
        }

        [Test]
        public void Favoritos_PuntoLibre_NoTieneCorazon()
        {
            using var f = PrepararFavoritos(out var almacen);
            Abrir(); pantalla.AbrirFicha(BarPepe);
            pantalla.Ficha.AbrirPunto(Usuario, false);
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, pantalla.Ficha.BotonFavorito.style.display.value);
        }

        [Test]
        public void Favoritos_GuardarQuitarDeshacer_ConservaFechaYDocumentoExacto()
        {
            using var f = PrepararFavoritos(out var almacen);
            f.Guardar(BarPepe.Id);
            var original = f.Favoritos.Single();
            var escrito = almacen.Escrituras.Single();
            Assert.AreEqual(RutaAna + "/favoritos/" + BarPepe.Id, escrito.ruta);
            CollectionAssert.AreEquivalent(new[] { "tipo", "lugarId", "creado" }, escrito.campos.Keys);
            Assert.AreSame(HoraServidor.Ahora, escrito.campos["creado"]);
            Action deshacer = null;
            f.Quitado += accion => deshacer = accion;
            f.Quitar(BarPepe.Id);
            Assert.IsFalse(f.Es(BarPepe.Id));
            deshacer(); deshacer();
            Assert.AreEqual(original.Creado, f.Favoritos.Single().Creado);
            Assert.AreEqual(2, almacen.Escrituras.Count);
        }

        [Test]
        public async Task Favoritos_SinCuenta_EntrarGuardaYAhoraNoCancela()
        {
            using var f = PrepararFavoritos(out var almacen, false);
            f.Guardar(BarPepe.Id);
            Assert.AreEqual(EntradaCuenta.Hoja, cuentas.Entrada);
            cuentas.AhoraNo();
            Assert.IsEmpty(almacen.Escrituras);
            f.Guardar(BarPepe.Id);
            await cuentas.EntrarConGoogle();
            Assert.IsTrue(f.Es(BarPepe.Id));
        }

        [Test]
        public async Task Favoritos_SinCuenta_YaGuardado_NoQuitaNiCambiaFecha()
        {
            using var f = PrepararFavoritos(out var almacen, false);
            almacen.Poner(RutaAna + "/favoritos/" + BarPepe.Id, new Dictionary<string, object>
                { ["tipo"] = "lugar", ["lugarId"] = BarPepe.Id, ["creado"] = Ahora });
            f.Guardar(BarPepe.Id);
            await cuentas.EntrarConGoogle();
            Assert.AreEqual(Ahora, f.Favoritos.Single().Creado);
            Assert.IsEmpty(almacen.Escrituras);
        }

        [Test]
        public void Favoritos_CerrarSesion_VaciaYDeshacerNoCruzaCuentas()
        {
            using var f = PrepararFavoritos(out var almacen);
            f.Guardar(BarPepe.Id);
            Action deshacer = null; f.Quitado += accion => deshacer = accion;
            f.Quitar(BarPepe.Id);
            cuentas.CerrarSesion();
            Assert.IsEmpty(f.Favoritos);
            Assert.AreEqual(0, almacen.Escuchando);
            google.Poner(Bea); deshacer();
            Assert.IsEmpty(f.Favoritos);
            Assert.AreEqual(1, almacen.Escrituras.Count);
        }

        [Test]
        public async Task Favoritos_BorrarCuenta_BorraTambienLugaresDesconocidos()
        {
            using var f = PrepararFavoritos(out var almacen);
            f.Guardar("ya-no-existe"); f.Guardar(BarPepe.Id);
            await cuentas.BorrarCuenta(null);
            CollectionAssert.AreEquivalent(new[] { RutaAna, RutaAna + "/favoritos/ya-no-existe", RutaAna + "/favoritos/" + BarPepe.Id }, almacen.Borrados);
            Assert.IsEmpty(f.Favoritos);
        }

        [Test]
        public void Favoritos_ReabrirServicio_RecuperaDocumentosYOtroMovil()
        {
            var f = PrepararFavoritos(out var almacen);
            f.Guardar(BarPepe.Id); f.Dispose();
            Assert.IsNull(cuentas.Favoritos);
            using var nuevo = new ServicioFavoritos(almacen, cuentas);
            Assert.IsTrue(nuevo.Es(BarPepe.Id));
            almacen.Poner(RutaAna + "/favoritos/otro", new Dictionary<string, object>
                { ["tipo"] = "lugar", ["lugarId"] = "otro", ["creado"] = Ahora });
            Assert.IsTrue(nuevo.Es("otro"));
        }

        [Test]
        public void Favoritos_OrdenYPlegado_IgnoraDesconocidos()
        {
            var lugares = Enumerable.Range(0, 5).Select(i => new Lugar("l" + i, "Lugar " + i, "Bar", Plantilla.Hosteleria,
                new Coordenada(36 + i * .001, -6))).ToArray();
            var favoritos = lugares.Select((l, i) => new Favorito(l.Id, Ahora.AddMinutes(i))).Concat(new[] { new Favorito("ausente", Ahora) }).ToArray();
            CollectionAssert.AreEqual(lugares.Take(3), ReglaFavoritos.Ordenar(favoritos, lugares, lugares[0].Posicion));
            CollectionAssert.AreEqual(lugares.Reverse().Take(3), ReglaFavoritos.Ordenar(favoritos, lugares, null));
            var hoja = new HojaBuscador(T);
            hoja.Favoritos.Poner(ReglaFavoritos.Ordenar(favoritos, lugares, null, true), null);
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, hoja.Favoritos.style.display.value);
            Assert.AreEqual(3, hoja.Favoritos.Filas.Count);
            Assert.AreEqual("Ver todos (5)", hoja.Favoritos.VerTodos.text);
            hoja.Favoritos.Alternar(); Assert.AreEqual(5, hoja.Favoritos.Filas.Count);
            hoja.Favoritos.Alternar(); Assert.AreEqual(3, hoja.Favoritos.Filas.Count);
            hoja.Escribir("bar");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, hoja.Favoritos.style.display.value);
            hoja.Escribir("");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, hoja.Favoritos.style.display.value);
            hoja.Favoritos.Alternar();
            hoja.Favoritos.Poner(lugares.Take(3).ToArray(), null);
            Assert.IsFalse(hoja.Favoritos.Expandida);
            hoja.Favoritos.Poner(lugares, null);
            Assert.AreEqual(3, hoja.Favoritos.Filas.Count);
            hoja.Favoritos.Poner(Array.Empty<Lugar>(), null);
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, hoja.Favoritos.style.display.value);
        }

        [Test]
        public void Favoritos_Gps_SoloRepintaSiCambianLasFilasVisibles()
        {
            using var f = PrepararFavoritos(out var almacen);
            f.Guardar(BarPepe.Id);
            Abrir();
            gps.Mover(Sur);
            var seccion = pantalla.Buscador.Favoritos;
            var fila = seccion.Filas.Single().boton;
            int cambios = 0;
            seccion.Cambiados += () => cambios++;
            gps.Mover(new Coordenada(Sur.Latitud + .000000001, Sur.Longitud));
            Assert.AreEqual(0, cambios);
            Assert.AreSame(fila, seccion.Filas.Single().boton);
            gps.Mover(Usuario);
            Assert.AreEqual(1, cambios);
            Assert.AreNotSame(fila, seccion.Filas.Single().boton);
        }

        [Test]
        public void Favoritos_CorazonCompartido_TalkBackYToast()
        {
            using var f = PrepararFavoritos(out var almacen);
            Abrir(); pantalla.AbrirFicha(BarPepe);
            var otra = new FichaLugar(() => {}, T); otra.VincularFavoritos(f); otra.Abrir(BarPepe, Ahora);
            Assert.Contains("Guardar en favoritos", Recorrido());
            pantalla.Ficha.BotonFavorito.Pulsar();
            Assert.AreEqual(Icono.CorazonLleno, otra.BotonFavorito.Icono);
            Assert.Contains(("Quitar de favoritos", true), pantalla.Accesibilidad.RecorridoConEstado());
            pantalla.Ficha.BotonFavorito.Pulsar();
            Assert.IsTrue(pantalla.Toast.Visible);
            Assert.Contains("Deshacer", Recorrido());
            pantalla.Toast.PulsarAccion(); Assert.IsTrue(f.Es(BarPepe.Id));
            otra.VincularFavoritos(null);
        }

        [Test]
        public void Favoritos_Coleccion_SoloHijosDirectosYDispose()
        {
            var almacen = new AlmacenEnMemoria();
            int avisos = 0; IReadOnlyList<DocumentoConId> ultimo = null;
            var escucha = almacen.EscucharColeccion("usuarios/a/favoritos", r => { avisos++; ultimo = r.Valor; });
            almacen.Poner("usuarios/a/favoritos/x", new Dictionary<string, object> { ["tipo"] = "lugar" });
            almacen.Poner("usuarios/a/favoritos/x/notas/y", new Dictionary<string, object> { ["texto"] = "nota" });
            Assert.AreEqual(2, avisos); Assert.AreEqual("x", ultimo.Single().Id);
            escucha.Dispose(); almacen.Poner("usuarios/a/favoritos/x", null);
            Assert.AreEqual(2, avisos);
        }
    }
}
