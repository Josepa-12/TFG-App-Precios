using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using UnityEngine.UIElements;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 5.4, parte 2: la reputación en el perfil (etiqueta y hoja), el aviso en la recompensa y TalkBack. Parcial de
    /// <see cref="PruebasCuentas"/>, prefijo Reputacion_.
    /// </summary>
    public partial class PruebasCuentas
    {
        (AlmacenEnMemoria almacen, ServicioProgreso progreso) ConAportes(long aportes, string tipo = "cliente", bool sinAnimaciones = false)
        {
            var almacen = new AlmacenEnMemoria();
            var campos = new Dictionary<string, object> { ["xp"] = 40L, ["aportes"] = aportes };
            if (tipo != null) campos["tipo"] = tipo;
            almacen.Poner(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid), campos);
            ConAlmacen(almacen);
            var progreso = new ServicioProgreso(cuentas);
            google.Poner(CuentasFalsas.Ana);
            Abrir();
            if (sinAnimaciones)
                typeof(PantallaMapa).GetField("accesibilidadSistema", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(pantalla, new SinAnimacionesAnillo());
            return (almacen, progreso);
        }

        void AportesAna(AlmacenEnMemoria almacen, long aportes) =>
            almacen.Poner(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid),
                new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = 40L, ["aportes"] = aportes });

        void MostrarRecompensaReputacion(long aportesAntes) =>
            typeof(PantallaMapa).GetMethod("MostrarRecompensa", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(pantalla, new object[] { new Recompensa(10, 15, false), 40L, "Bar Pepe", false, aportesAntes });

        // ── Perfil: la etiqueta ──

        [TestCase(12L, "Fiable", "12 aportes · faltan 8 para la siguiente", true)]
        [TestCase(4L, "Nueva", "4 aportes · falta 1 para la siguiente", false)]
        [TestCase(0L, "Nueva", "0 aportes · faltan 5 para la siguiente", false)]
        [TestCase(19L, "Fiable", "19 aportes · falta 1 para la siguiente", true)]
        [TestCase(20L, "Experta", "20 aportes", true)]
        [TestCase(35L, "Experta", "35 aportes", true)]
        public void Reputacion_Perfil_Etiqueta(long aportes, string nombre, string detalle, bool relleno)
        {
            var (_, progreso) = ConAportes(aportes);
            using (progreso)
            {
                pantalla.TocarAvatar();
                var e = pantalla.Perfil.Reputacion;
                Assert.AreNotEqual(DisplayStyle.None, e.style.display.value);
                Assert.AreEqual(nombre, e.Nombre.text);
                Assert.AreEqual(detalle, e.Detalle.text);
                Assert.AreEqual(relleno, e.Icono.Relleno, "Escudo relleno con marca desde Fiable; vacío en Nueva.");
                CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Reputación " + nombre + ". " + detalle + ". Toca para ver cómo funciona.");
            }
        }

        [Test]
        public void Reputacion_Perfil_Negocio_SinEtiquetaNiHoja()
        {
            var (_, progreso) = ConAportes(12, "negocio");
            using (progreso)
            {
                pantalla.TocarAvatar();
                Assert.AreEqual(DisplayStyle.None, pantalla.Perfil.Reputacion.style.display.value);
                Assert.IsNull(pantalla.Perfil.AportesVistos);
                pantalla.Perfil.Ir(VistaPerfil.Reputacion);
                Assert.AreEqual(VistaPerfil.Perfil, pantalla.Perfil.Vista);
                Assert.IsFalse(pantalla.Accesibilidad.Recorrido().Any(t => t.StartsWith("Reputación ")));
            }
        }

        [Test]
        public void Reputacion_Perfil_SubeEnVivo_SinCerrar()
        {
            var (almacen, progreso) = ConAportes(4);
            using (progreso)
            {
                pantalla.TocarAvatar();
                Assert.AreEqual("Nueva", pantalla.Perfil.Reputacion.Nombre.text);
                AportesAna(almacen, 5);
                Assert.AreEqual("Fiable", pantalla.Perfil.Reputacion.Nombre.text);
                Assert.AreEqual("5 aportes · faltan 15 para la siguiente", pantalla.Perfil.Reputacion.Detalle.text);
                Assert.IsTrue(pantalla.Perfil.Reputacion.Icono.Relleno);
            }
        }

        // ── Perfil: la hoja ──

        [Test]
        public void Reputacion_Hoja_Fiable12_QuePesaYCuantoFalta()
        {
            var (_, progreso) = ConAportes(12);
            using (progreso)
            {
                pantalla.TocarAvatar();
                pantalla.Perfil.Reputacion.Pulsar();
                var p = pantalla.Perfil;
                Assert.AreEqual(VistaPerfil.Reputacion, p.Vista);
                Assert.AreNotEqual(DisplayStyle.None, p.HojaReputacion.style.display.value);
                Assert.AreEqual("Eres Fiable", p.TituloReputacion.text);
                Assert.AreEqual("Tus avisos cuentan ×1,5", p.PesoReputacion.text);
                Assert.AreEqual("12 de 20 aportes", p.BarraTextoReputacion.text);
                Assert.AreEqual(60f, p.BarraReputacion.style.width.value.value, .01f);
                CollectionAssert.AreEqual(new[] { "Nueva · ×1 · Al empezar", "Fiable · ×1,5 · Desde 5 aportes", "Experta · ×2 · Desde 20 aportes" },
                    p.EscalonTextos.Select(t => t.text));
                Assert.IsTrue(p.EscalonesReputacion[1].ClassListContains("reputacion-hoja__escalon--actual"));
                Assert.IsFalse(p.EscalonesReputacion[0].ClassListContains("reputacion-hoja__escalon--actual"));
                Assert.AreSame(p.TituloReputacion, pantalla.Accesibilidad.Enfocado);
                var recorrido = pantalla.Accesibilidad.Recorrido();
                Assert.AreEqual("Eres Fiable", recorrido[0]);
                CollectionAssert.IsSubsetOf(new[] { "12 de 20 aportes", "Fiable · ×1,5 · Desde 5 aportes", "Entendido" }, recorrido);
            }
        }

        [Test]
        public void Reputacion_Hoja_Experta_SinFaltan_YAtrasVuelveAlPerfilConElFocoEnLaEtiqueta()
        {
            var (_, progreso) = ConAportes(25);
            using (progreso)
            {
                pantalla.TocarAvatar();
                pantalla.Perfil.Ir(VistaPerfil.Reputacion);
                Assert.AreEqual("Eres Experta", pantalla.Perfil.TituloReputacion.text);
                Assert.AreEqual("Tus avisos cuentan ×2", pantalla.Perfil.PesoReputacion.text);
                StringAssert.DoesNotContain("faltan", pantalla.Perfil.BarraTextoReputacion.text);
                Assert.AreEqual(100f, pantalla.Perfil.BarraReputacion.style.width.value.value, .01f);
                Assert.IsTrue(pantalla.Atras());
                Assert.IsTrue(pantalla.PerfilAbierto, "Atrás cierra la hoja, no el perfil.");
                Assert.AreEqual(VistaPerfil.Perfil, pantalla.Perfil.Vista);
                Assert.AreSame(pantalla.Perfil.Reputacion, pantalla.Accesibilidad.Enfocado);
            }
        }

        [Test]
        public void Reputacion_Hoja_AbiertaConLaReputacionQueSube_SeRepinta()
        {
            var (almacen, progreso) = ConAportes(19);
            using (progreso)
            {
                pantalla.TocarAvatar();
                pantalla.Perfil.Ir(VistaPerfil.Reputacion);
                Assert.AreEqual("Eres Fiable", pantalla.Perfil.TituloReputacion.text);
                AportesAna(almacen, 20);
                Assert.AreEqual("Eres Experta", pantalla.Perfil.TituloReputacion.text);
                Assert.AreEqual(VistaPerfil.Reputacion, pantalla.Perfil.Vista);
            }
        }

        // ── Recompensa: «¡Ahora eres Fiable!» ──

        [TestCase(4L, "¡Ahora eres Fiable!", "Tus avisos cuentan ×1,5")]
        [TestCase(19L, "¡Ahora eres Experta!", "Tus avisos cuentan ×2")]
        public void Reputacion_Recompensa_CruzaUnUmbral_Avisa(long antes, string ahora, string avisos)
        {
            var (_, progreso) = ConAportes(antes);
            using (progreso)
            {
                MostrarRecompensaReputacion(antes);
                var r = pantalla.RecompensaVista;
                Assert.AreNotEqual(DisplayStyle.None, r.TarjetaReputacion.style.display.value);
                Assert.AreEqual(ahora, r.Ahora.text);
                Assert.AreEqual(avisos, r.Avisos.text);
                Assert.IsNotNull(r.Asciende);
                StringAssert.Contains(ahora, r.Anuncio, "TalkBack lo anuncia.");
                StringAssert.Contains(avisos, r.Anuncio);
                var recorrido = pantalla.Accesibilidad.Recorrido();
                CollectionAssert.Contains(recorrido, ahora);
                CollectionAssert.Contains(recorrido, avisos);
                Assert.Less(recorrido.IndexOf(ahora), recorrido.IndexOf("Volver al mapa"));
                r.Cerrar();
            }
        }

        [TestCase(0L)] [TestCase(3L)] [TestCase(5L)] [TestCase(12L)] [TestCase(20L)]
        public void Reputacion_Recompensa_SinCruzarUmbral_SinAviso(long antes)
        {
            var (_, progreso) = ConAportes(antes);
            using (progreso)
            {
                MostrarRecompensaReputacion(antes);
                var r = pantalla.RecompensaVista;
                Assert.AreEqual(DisplayStyle.None, r.TarjetaReputacion.style.display.value);
                Assert.IsNull(r.Asciende);
                StringAssert.DoesNotContain("Ahora eres", r.Anuncio);
                CollectionAssert.DoesNotContain(pantalla.Accesibilidad.Recorrido(), "¡Ahora eres Fiable!");
                r.Cerrar();
            }
        }

        [Test]
        public void Reputacion_Recompensa_ReducirAnimaciones_ApareceSinAnimacion()
        {
            var (_, progreso) = ConAportes(4, sinAnimaciones: true);
            using (progreso)
            {
                MostrarRecompensaReputacion(4);
                Assert.AreEqual(1f, pantalla.RecompensaVista.TarjetaReputacion.style.opacity.value, .001f, "De golpe, sin fundido.");
                pantalla.RecompensaVista.Cerrar();
            }
        }

        [Test]
        public void Reputacion_Recompensa_ConAnimacion_EmpiezaTransparente()
        {
            var (_, progreso) = ConAportes(4);
            using (progreso)
            {
                MostrarRecompensaReputacion(4);
                Assert.AreEqual(0f, pantalla.RecompensaVista.TarjetaReputacion.style.opacity.value, .001f);
                pantalla.RecompensaVista.Cerrar();
            }
        }
    }
}
