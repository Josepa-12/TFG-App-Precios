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
    /// <summary>Historia 5.4, parte 1: la regla de la reputación (Dominio) y el contador de aportes. Sin pantalla.</summary>
    public class PruebasReputacion
    {
        // ── Regla ──

        [TestCase(0, Reputacion.Nueva)] [TestCase(4, Reputacion.Nueva)] [TestCase(-3, Reputacion.Nueva)]
        [TestCase(5, Reputacion.Fiable)] [TestCase(12, Reputacion.Fiable)] [TestCase(19, Reputacion.Fiable)]
        [TestCase(20, Reputacion.Experta)] [TestCase(21, Reputacion.Experta)] [TestCase(500, Reputacion.Experta)]
        public void Regla_De_Umbrales(long aportes, Reputacion esperada) => Assert.AreEqual(esperada, ReglaReputacion.De(aportes));

        [Test] public void Regla_UmbralesYPesos_VienenDeParametrosNegocio()
        {
            Assert.AreEqual(5, ParametrosNegocio.ReputacionFiableAportes);
            Assert.AreEqual(20, ParametrosNegocio.ReputacionExpertaAportes);
            Assert.AreEqual(ParametrosNegocio.ReputacionFiableAportes, ReglaReputacion.Umbral(Reputacion.Fiable));
            Assert.AreEqual(ParametrosNegocio.ReputacionExpertaAportes, ReglaReputacion.Umbral(Reputacion.Experta));
            Assert.AreEqual(1.0, Reputacion.Nueva.Peso()); Assert.AreEqual(1.5, Reputacion.Fiable.Peso());
            Assert.AreEqual(2.0, Reputacion.Experta.Peso());
        }

        // Perfil: «Fiable con 12 → te faltan 8 para Experta»
        [TestCase(0, 5)] [TestCase(4, 1)] [TestCase(5, 15)] [TestCase(12, 8)] [TestCase(19, 1)]
        [TestCase(20, 0)] [TestCase(35, 0)] [TestCase(-2, 5)]
        public void Regla_Faltan_ParaLaSiguiente_ExpertaSinFaltan(long aportes, long faltan) =>
            Assert.AreEqual(faltan, ReglaReputacion.Faltan(aportes));

        [Test] public void Regla_Siguiente()
        {
            Assert.AreEqual(Reputacion.Fiable, ReglaReputacion.Siguiente(Reputacion.Nueva));
            Assert.AreEqual(Reputacion.Experta, ReglaReputacion.Siguiente(Reputacion.Fiable));
            Assert.IsNull(ReglaReputacion.Siguiente(Reputacion.Experta));
        }

        [TestCase(4, 5, Reputacion.Fiable)] [TestCase(19, 20, Reputacion.Experta)]
        public void Regla_Asciende_AlCruzarUnUmbral(long antes, long despues, Reputacion nueva) =>
            Assert.AreEqual(nueva, ReglaReputacion.Asciende(antes, despues));

        [TestCase(0, 1)] [TestCase(5, 6)] [TestCase(20, 21)] [TestCase(3, 3)]
        public void Regla_Asciende_SinCruzarNingunUmbral_Null(long antes, long despues) =>
            Assert.IsNull(ReglaReputacion.Asciende(antes, despues));

        [Test] public void Regla_NuncaBaja_ConMasAportes()
        {
            var anterior = Reputacion.Nueva;
            for (long n = 0; n <= 40; n++)
            {
                var r = ReglaReputacion.De(n);
                Assert.GreaterOrEqual(r, anterior); anterior = r;
            }
        }

        // ── Reglas de Firestore: el contador existe y no hay campo de reputación aparte ──

        [Test] public void Reglas_ContadorDeAportes_SinCampoReputacion()
        {
            var ruta = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "firebase", "firestore.rules"));
            var reglas = System.IO.File.ReadAllText(ruta);
            StringAssert.Contains("function contadorValido", reglas);
            StringAssert.Contains("d.get('aportes', 0) - antes.get('aportes', 0) == 1", reglas);
            var sinComentarios = string.Join("\n", reglas.Split('\n').Where(l => !l.TrimStart().StartsWith("//")));
            StringAssert.DoesNotContain("reputacion", sinComentarios.ToLowerInvariant());
        }
    }

    /// <summary>Historia 5.4, parte 1: el contador en el lote del aporte y en ServicioProgreso. Parcial de <see cref="PruebasAportes"/>.</summary>
    public partial class PruebasAportes
    {
        void PonerAportes(long aportesDe)
        {
            almacen.Poner("usuarios/" + Uid, new Dictionary<string, object>
            { ["tipo"] = "cliente", ["monedas"] = 0L, ["xp"] = 0L, ["aportes"] = aportesDe });
        }

        long AportesGuardados() => (long)almacen.Leer("usuarios/" + Uid).Result.Valor.Campos["aportes"];

        [Test] public async Task Reputacion_AporteDePrecio_SubeElContadorEnElMismoLote()
        {
            var s = AbrirConRecompensa(ConFrescura(1)); s.HasIdo(true);
            await s.Confirmar();
            var usuario = almacen.Escrituras.Single(e => e.ruta == "usuarios/" + Uid);
            Assert.AreEqual(1L, ((Incremento)usuario.campos[AportesFirestore.CampoAportes]).Cantidad);
            Assert.AreEqual("aportes", usuario.campos[AportesFirestore.CampoRecompensaColeccion]);
            Assert.AreEqual(1L, AportesGuardados());
        }

        [Test] public async Task Reputacion_AporteSinRecompensa_TambienCuenta_YNombraLaCopia()
        {
            var visita = new Visita("clinica-areas", ahora);
            var aporte = Aporte.DeTramo("clinica-areas", TramoGasto.Todos[0]);
            var r = await new AportesFirestore(almacen).Crear(Uid, visita, aporte);
            Assert.True(r.Ok);
            var usuario = almacen.Escrituras.Single(e => e.ruta == "usuarios/" + Uid);
            CollectionAssert.AreEquivalent(new[] { AportesFirestore.CampoAportes, AportesFirestore.CampoRecompensaColeccion,
                AportesFirestore.CampoRecompensaId }, usuario.campos.Keys);
            Assert.AreEqual(aporte.Id, usuario.campos[AportesFirestore.CampoRecompensaId]);
        }

        [Test] public async Task Reputacion_Valoracion_NoTocaElContador()
        {
            var s = AbrirConRecompensa(ConFrescura(1, Plantilla.Ocio)); s.HasIdo(true);
            await s.Confirmar(); Assert.AreEqual(PasoPregunta.Valorar, s.Flujo.Paso);
            int desde = almacen.Escrituras.Count;
            await s.Valorar(new Dictionary<string, int> { ["instalaciones"] = 4 });
            var usuario = almacen.Escrituras.Skip(desde).Single(e => e.ruta == "usuarios/" + Uid);
            CollectionAssert.DoesNotContain(usuario.campos.Keys, AportesFirestore.CampoAportes);
            Assert.AreEqual(1L, AportesGuardados());
        }

        [Test] public async Task Reputacion_OtroPrecio_Cuenta()
        {
            var s = AbrirConRecompensa(ConFrescura(1)); s.HasIdo(true); s.OtroPrecio();
            await s.EnviarOtro(4500);
            Assert.AreEqual(1L, AportesGuardados());
        }

        [TestCase(0, Reputacion.Nueva)] [TestCase(3, Reputacion.Nueva)]
        [TestCase(4, Reputacion.Fiable)] [TestCase(19, Reputacion.Experta)]
        public async Task Reputacion_Progreso_ElQuintoYElVigesimoSuben(long antes, Reputacion despues)
        {
            PonerAportes(antes);
            using var progreso = new ServicioProgreso(cuentas);
            Assert.AreEqual(antes, progreso.Aportes);
            Assert.AreEqual(ReglaReputacion.De(antes), progreso.Reputacion);
            int cambios = 0; progreso.Cambiado += () => cambios++;
            var s = AbrirConRecompensa(ConFrescura(1)); s.HasIdo(true);
            await s.Confirmar();
            Assert.AreEqual(antes + 1, progreso.Aportes);
            Assert.AreEqual(despues, progreso.Reputacion);
            Assert.GreaterOrEqual(cambios, 1);
        }

        [Test] public void Reputacion_Progreso_SinCampo_Nueva()
        {
            using var progreso = new ServicioProgreso(cuentas);
            Assert.AreEqual(0, progreso.Aportes); Assert.AreEqual(Reputacion.Nueva, progreso.Reputacion);
        }

        [Test] public async Task Reputacion_Progreso_AporteEnCola_NoCuentaHastaQueElServidorLoConfirma()
        {
            PonerAportes(4);
            var plazo = new TaskCompletionSource<bool>(); var respuesta = new TaskCompletionSource<Resultado<bool>>();
            var s = AbrirConRecompensa(ConFrescura(1), _ => plazo.Task);
            using var progreso = new ServicioProgreso(cuentas);
            almacen.ResponderLote = () => respuesta.Task; s.HasIdo(true); var confirmar = s.Confirmar();
            plazo.SetResult(true); await confirmar;
            Assert.AreEqual(4, progreso.Aportes); Assert.AreEqual(Reputacion.Nueva, progreso.Reputacion);
            respuesta.SetResult(Resultado<bool>.Exito(true)); await Task.Yield();
            Assert.AreEqual(5, progreso.Aportes); Assert.AreEqual(Reputacion.Fiable, progreso.Reputacion);
        }

        [Test] public async Task Reputacion_Progreso_Rechazo_NoSube()
        {
            PonerAportes(4);
            using var progreso = new ServicioProgreso(cuentas);
            almacen.ResponderLote = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            var s = AbrirConRecompensa(ConFrescura(1)); s.HasIdo(true);
            await s.Confirmar();
            Assert.AreEqual(4, progreso.Aportes); Assert.AreEqual(Reputacion.Nueva, progreso.Reputacion);
        }
    }
}
