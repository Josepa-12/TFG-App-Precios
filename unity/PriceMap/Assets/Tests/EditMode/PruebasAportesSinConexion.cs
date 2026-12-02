using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.Adaptadores.Firebase;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Historia 4.9, parte 1: avisos del aporte sin conexión (lógica). Parcial de <see cref="PruebasAportes"/>.</summary>
    public partial class PruebasAportes
    {
        sealed class Avisos49
        {
            public readonly List<Aporte> Publicados = new List<Aporte>();
            public readonly List<(Aporte aporte, string error)> Rechazados = new List<(Aporte, string)>();
            public Avisos49(ServicioAportes s)
            {
                s.AportePublicado += a => Publicados.Add(a);
                s.AporteRechazado += (a, e) => Rechazados.Add((a, e));
            }
        }
        // El lote nunca responde antes de la espera (que vence al momento)
        (ServicioAportes s, TaskCompletionSource<Resultado<bool>> respuesta, Avisos49 avisos) SinConexion(Lugar lugar = null, ICatalogoConceptos catalogo = null)
        {
            var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = Abrir(lugar ?? PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto()), _ => Task.CompletedTask, catalogo);
            almacen.ResponderLote = () => respuesta.Task;
            return (s, respuesta, new Avisos49(s));
        }

        [Test] public async Task Envio_ConConexion_SinPendientesNiAvisos()
        {
            var s = Abrir(PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto())); var a = new Avisos49(s);
            s.HasIdo(true); await s.Confirmar(); await Task.Yield();
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.False(s.EnvioPendiente);
            Assert.AreEqual(0, s.Pendientes.Count); Assert.AreEqual(0, a.Publicados.Count); Assert.AreEqual(0, a.Rechazados.Count);
        }
        [Test] public async Task Envio_SinConexion_GraciasYPendiente()
        {
            var (s, respuesta, a) = SinConexion();
            s.HasIdo(true); await s.Confirmar();
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.True(s.EnvioPendiente);
            Assert.AreEqual(1, s.Pendientes.Count); Assert.False(respuesta.Task.IsCompleted);
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count);
        }
        [Test] public async Task Envio_PioneroSinConexion_EnvioPendiente()
        {
            var (s, _, _) = SinConexion(Sitio("Barbería", Plantilla.ServicioLocal), Real());
            s.HasIdo(true); s.ElegirSugerido("corte-de-pelo"); await s.EnviarOtro(1400);
            Assert.AreEqual(PasoPregunta.Gracias, s.Flujo.Paso); Assert.True(s.Flujo.EsPionero);
            Assert.True(s.EnvioPendiente); Assert.AreEqual(1, s.Pendientes.Count);
        }
        [Test] public async Task Envio_PendienteSePublica_UnAvisoYSaleDePendientes()
        {
            var (s, respuesta, a) = SinConexion();
            s.HasIdo(true); await s.Confirmar(); var aporte = s.Pendientes[0];
            respuesta.SetResult(Resultado<bool>.Exito(true)); await Task.Yield(); await Task.Yield();
            Assert.AreEqual(1, a.Publicados.Count); Assert.AreSame(aporte, a.Publicados[0]);
            Assert.AreEqual(0, a.Rechazados.Count); Assert.AreEqual(0, s.Pendientes.Count);
            Assert.AreEqual("respondida", Estado(IdHoy));
        }
        [TestCase(ErroresServidor.SinPermiso, "descartada")] [TestCase(ErroresServidor.Desconocido, "pendiente")]
        public async Task Envio_PendienteRechazado_SegunElMotivo(string error, string estado)
        {
            var (s, respuesta, a) = SinConexion();
            s.HasIdo(true); await s.Confirmar(); var aporte = s.Pendientes[0];
            respuesta.SetResult(Resultado<bool>.Fallo(error)); await Task.Yield(); await Task.Yield();
            Assert.AreEqual(1, a.Rechazados.Count); Assert.AreSame(aporte, a.Rechazados[0].aporte);
            Assert.AreEqual(error, a.Rechazados[0].error); Assert.AreEqual(0, a.Publicados.Count);
            Assert.AreEqual(0, s.Pendientes.Count); Assert.AreEqual(estado, Estado(IdHoy));
            // Otro fallo: la visita vuelve a la lista del botón €; caducada, no
            Assert.AreEqual(error == ErroresServidor.Desconocido, servicio.Pendientes.Any(p => p.Id == IdHoy));
        }
        [Test] public async Task Envio_CambioDeCuenta_VaciaPendientesSinAvisos()
        {
            var (s, respuesta, a) = SinConexion();
            s.HasIdo(true); await s.Confirmar(); Assert.AreEqual(1, s.Pendientes.Count);
            auth.Poner(null); Assert.AreEqual(0, s.Pendientes.Count);
            auth.Poner(CuentasFalsas.Ana); // misma cuenta otra vez: otra sesión, tampoco se avisa
            respuesta.SetResult(Resultado<bool>.Exito(true)); await Task.Yield(); await Task.Yield();
            Assert.AreEqual(0, a.Publicados.Count + a.Rechazados.Count); Assert.AreEqual(0, s.Pendientes.Count);
        }
        [Test] public void UnSoloCamino_SoloAportesFirestoreEscribeAportes()
        {
            var raiz = Path.Combine(UnityEngine.Application.dataPath, "Scripts");
            var escriben = Directory.GetFiles(raiz, "*.cs", SearchOption.AllDirectories)
                .Where(f => { var t = File.ReadAllText(f); return t.Contains("/aportes/") || t.Contains("\"aportes\""); })
                .Select(Path.GetFileName).ToArray();
            // 5.4: ServicioProgreso solo lee el contador «aportes» de usuarios/<uid> (la reputación); no escribe aportes
            CollectionAssert.AreEquivalent(new[] { "AportesFirestore.cs", "ServicioProgreso.cs" }, escriben);
            Assert.False(File.ReadAllText(Path.Combine(raiz, "Aplicacion", "ServicioProgreso.cs")).Contains("/aportes/"));
        }
    }
}
