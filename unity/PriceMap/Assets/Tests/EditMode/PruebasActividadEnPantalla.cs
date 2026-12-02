using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using UnityEngine.UIElements;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 6.1: «Tu actividad» en la pantalla del mapa real (perfil, pestañas, aportes, pendientes, favoritos, TalkBack).
    /// Parcial de <see cref="PruebasCuentas"/> (prefijo Actividad_): comparte su montaje. El servicio, en PruebasActividad.
    /// </summary>
    public partial class PruebasCuentas
    {
        /// <summary>Cliente (o lo que se diga) con su actividad y la app abierta.</summary>
        (AlmacenEnMemoria almacen, ServicioActividad actividad) ConActividad(string tipo = "cliente", Action<AlmacenEnMemoria> datos = null,
            bool conVisitas = false)
        {
            var almacen = new AlmacenEnMemoria();
            almacen.Poner(RutaAna, new Dictionary<string, object> { ["tipo"] = tipo });
            datos?.Invoke(almacen);
            ConAlmacen(almacen);
            _ = new ServicioFavoritos(almacen, cuentas);
            if (conVisitas)
            {
                Task Nunca(TimeSpan t, CancellationToken ct) => new TaskCompletionSource<bool>().Task;
                var nav = new ServicioNavegacion(new ServicioUbicacion(new UbicacionFalsa(), prefs), new ServicioRutas(new RutasFalsas(), null, Nunca), Nunca);
                _ = new ServicioVisitas(nav, cuentas, new VisitasAlmacen(almacen), prefs, () => DateTime.UtcNow);
                _ = new ServicioAportes(cuentas, cuentas.Visitas, new AportesFirestore(almacen), id => id == BarPepe.Id ? BarPepe : null);
            }
            var actividad = new ServicioActividad(cuentas, new AportesFirestore(almacen), id => id == BarPepe.Id ? BarPepe : null);
            google.Poner(CuentasFalsas.Ana);
            Abrir();
            return (almacen, actividad);
        }

        static void PonerAporte(AlmacenEnMemoria almacen, int i, int cent, string tipo, DateTime? creado = null, string concepto = "sesion") =>
            almacen.Poner(RutaAna + "/aportes/" + PruebasActividad.Id(i),
                PruebasActividad.Fijo("bar-pepe", concepto, cent, creado ?? DateTime.UtcNow.AddMinutes(-i), tipo));

        void AbrirActividadDesdeElPerfil()
        {
            pantalla.TocarAvatar();
            Assert.IsTrue(SeVeLaFila(pantalla.Perfil.FilaDe(ClavesTexto.ActividadFila)), "El cliente ve la fila «Ver mi actividad».");
            CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Ver mi actividad", "TalkBack la lee como fila del perfil.");
            pantalla.AbrirActividad();
            Assert.IsTrue(pantalla.ActividadAbierta);
        }

        static string Nb(string s) => s.Replace(' ', ' '); // el espacio de «€» no se parte

        static IEnumerable<string> TextosDe(VisualElement e) => e.Query<Label>().ToList().Select(l => l.text);

        [Test]
        public void Actividad_Cliente_FilaEnElPerfil_AbreEnAportes_YAtrasVuelveConElFocoEnLaFila()
        {
            var (almacen, actividad) = ConActividad();
            using (actividad)
            {
                AbrirActividadDesdeElPerfil();
                Assert.AreSame(pantalla.Perfil.parent, pantalla.Actividad.parent, "Encima del perfil, en su hueco.");
                Assert.AreEqual(PestanaActividad.Aportes, pantalla.Actividad.Pestana, "Se abre en «Aportes».");
                Assert.AreSame(pantalla.Actividad.Titulo, pantalla.Accesibilidad.Enfocado);
                Assert.IsTrue(pantalla.Atras());
                Assert.IsFalse(pantalla.ActividadAbierta);
                Assert.IsTrue(pantalla.PerfilAbierto);
                Assert.AreSame(pantalla.Perfil.FilaDe(ClavesTexto.ActividadFila), pantalla.Accesibilidad.Enfocado);
                Assert.IsTrue(pantalla.Atras());
                Assert.IsFalse(pantalla.PerfilAbierto, "Atrás: actividad → perfil → mapa.");
            }
        }

        [Test]
        public void Actividad_Negocio_SinFilaNiPantalla()
        {
            var (_, actividad) = ConActividad("negocio");
            using (actividad)
            {
                pantalla.TocarAvatar();
                Assert.IsFalse(SeVeLaFila(pantalla.Perfil.FilaDe(ClavesTexto.ActividadFila)));
                CollectionAssert.DoesNotContain(pantalla.Accesibilidad.Recorrido(), "Ver mi actividad");
                pantalla.AbrirActividad();
                Assert.IsFalse(pantalla.ActividadAbierta);
                Assert.IsFalse(pantalla.ActividadDisponible);
            }
        }

        [Test]
        public void Actividad_CerrarSesion_LaQuita()
        {
            var (_, actividad) = ConActividad();
            using (actividad)
            {
                AbrirActividadDesdeElPerfil();
                google.Poner(null);
                Assert.IsFalse(pantalla.ActividadAbierta);
            }
        }

        [Test]
        public void Actividad_Aportes_LoQueSeVe()
        {
            var (_, actividad) = ConActividad(datos: a =>
            {
                PonerAporte(a, 1, 250, "confirmacion", DateTime.UtcNow);
                PonerAporte(a, 2, 1450, "distinto", DateTime.UtcNow.AddDays(-30));
                PonerAporte(a, 3, 1200, "pionero", DateTime.UtcNow.AddMinutes(-90));
                a.Poner(RutaAna + "/aportes/" + PruebasActividad.Id(4), new Dictionary<string, object>
                {
                    ["lugarId"] = "bar-pepe", ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = 1000, ["maxCent"] = 2000,
                    ["creado"] = DateTime.UtcNow.AddMinutes(-200), ["visitaId"] = "bar-pepe_20261201",
                });
            });
            using (actividad)
            {
                AbrirActividadDesdeElPerfil();
                var vista = pantalla.Actividad;
                Assert.AreEqual(4, vista.FilasAportes.Count);
                var primera = TextosDe(vista.FilasAportes[0].fila).ToList();
                CollectionAssert.AreEqual(new[] { "sesion", "Confirmación" }, primera.Take(2).ToArray());
                StringAssert.StartsWith("Bar Pepe · Hoy, ", primera[2]);
                Assert.AreEqual("2,50 €", Nb(primera[3]));
                Assert.AreEqual("14,50 €", Nb(TextosDe(vista.FilasAportes[3].fila).Last()));
                StringAssert.Contains("Otro precio", string.Join("|", TextosDe(vista.FilasAportes[3].fila)));
                var tramo = TextosDe(vista.FilasAportes[2].fila).ToList();
                Assert.AreEqual("Gasto por persona", tramo[0]);
                Assert.AreEqual("10–20 € por persona", Nb(tramo.Last()));
                Assert.IsFalse(tramo.Contains("Confirmación") || tramo.Contains("Otro precio") || tramo.Contains("Pionero"), "Un tramo no lleva tipo.");
                Assert.AreEqual(T(ClavesTexto.ActividadTipoPionero), TextosDe(vista.FilasAportes[1].fila).ElementAt(1));
                var antiguo = TextosDe(vista.FilasAportes[3].fila).ToList();
                StringAssert.StartsWith("Bar Pepe · ", antiguo[2]);
                StringAssert.Contains("/", antiguo[2], "Más antiguo que ayer: con la fecha entera.");
                Assert.IsNull(vista.VerMas, "Con cuatro, sin «Ver más».");
                Assert.IsNull(vista.Vacio);
            }
        }

        [Test]
        public void Actividad_TalkBack_PestanasConRolDePestanaYTituloDeEncabezado()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            var (_, actividad) = ConActividad();
            using (actividad)
            {
                AbrirActividadDesdeElPerfil();
                var jerarquia = UnityEngine.Accessibility.AssistiveSupport.activeHierarchy;
                if (jerarquia == null) Assert.Ignore("En este editor no se puede activar una jerarquía de accesibilidad.");
                var nodos = jerarquia.rootNodes.ToList();
                Assert.AreEqual(UnityEngine.Accessibility.AccessibilityRole.Header, nodos[0].role, "Tu actividad");
                for (int i = 1; i <= 3; i++) Assert.AreEqual(UnityEngine.Accessibility.AccessibilityRole.TabButton, nodos[i].role, nodos[i].label);
                Assert.IsTrue(nodos[2].state.HasFlag(UnityEngine.Accessibility.AccessibilityState.Selected), "Aportes, elegida.");
                Assert.IsFalse(nodos[1].state.HasFlag(UnityEngine.Accessibility.AccessibilityState.Selected));
            }
        }

        [Test]
        public void Actividad_Aportes_AnuncioDeTalkBack_ConTodoElTexto()
        {
            var (_, actividad) = ConActividad(datos: a => PonerAporte(a, 1, 250, "confirmacion"));
            using (actividad)
            {
                AbrirActividadDesdeElPerfil();
                string anuncio = pantalla.Actividad.FilasAportes[0].anuncio;
                StringAssert.StartsWith("sesion, Confirmación, Bar Pepe, Hoy, ", anuncio);
                StringAssert.EndsWith(", 2 euros con 50 céntimos", anuncio);
                CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), anuncio);
            }
        }

        [Test]
        public void Actividad_Tramo_AnuncioDeTalkBack_DeAA()
        {
            var (_, actividad) = ConActividad(datos: a =>
                a.Poner(RutaAna + "/aportes/" + PruebasActividad.Id(1), new Dictionary<string, object>
                {
                    ["lugarId"] = "bar-pepe", ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = 5000, ["maxCent"] = null,
                    ["creado"] = DateTime.UtcNow, ["visitaId"] = "bar-pepe_20261201",
                }));
            using (actividad)
            {
                AbrirActividadDesdeElPerfil();
                StringAssert.EndsWith("más de 50 euros por persona", pantalla.Actividad.FilasAportes[0].anuncio);
                Assert.AreEqual("más de 50 € por persona", Nb(TextosDe(pantalla.Actividad.FilasAportes[0].fila).Last()));
            }
        }

        [Test]
        public void Actividad_SinAportes_TextoDelVacio()
        {
            var (_, actividad) = ConActividad();
            using (actividad)
            {
                AbrirActividadDesdeElPerfil();
                Assert.AreEqual("Aún no has aportado precios. Navega a un sitio con la app y te preguntaremos al llegar.", pantalla.Actividad.Vacio.text);
                Assert.AreEqual(0, pantalla.Actividad.FilasAportes.Count);
                pantalla.Actividad.Elegir(PestanaActividad.Pendientes);
                Assert.AreEqual("No tienes nada pendiente de responder.", pantalla.Actividad.Vacio.text);
                pantalla.Actividad.Elegir(PestanaActividad.Favoritos);
                Assert.AreEqual("Aún no tienes favoritos. Toca el corazón de una ficha para guardarla.", pantalla.Actividad.Vacio.text);
                CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), pantalla.Actividad.Vacio.text, "TalkBack lo lee.");
            }
        }

        [Test]
        public void Actividad_VerMas_45Aportes_VeinteYOtrosVeinte()
        {
            var (_, actividad) = ConActividad(datos: a => { for (int i = 0; i < 45; i++) PonerAporte(a, i, 100 + i, "confirmacion"); });
            using (actividad)
            {
                AbrirActividadDesdeElPerfil();
                var vista = pantalla.Actividad;
                Assert.AreEqual(20, vista.FilasAportes.Count);
                Assert.IsNotNull(vista.VerMas);
                Assert.AreEqual("Ver más", vista.VerMas.text);
                CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), "Ver más");
                actividad.VerMas();
                Assert.AreEqual(40, pantalla.Actividad.FilasAportes.Count, "La pantalla se repinta sola.");
                actividad.VerMas();
                Assert.AreEqual(45, pantalla.Actividad.FilasAportes.Count);
                Assert.IsNull(pantalla.Actividad.VerMas);
            }
        }

        [Test]
        public void Actividad_Pestanas_ElegidaYContadorDePendientes()
        {
            var (almacen, actividad) = ConActividad(conVisitas: true);
            using (actividad)
            {
                var visita = new Visita("bar-pepe", DateTime.UtcNow.AddHours(-2), EstadoVisita.Pendiente);
                almacen.Poner(RutaAna + "/visitas/" + visita.Id, new Dictionary<string, object>
                    { ["lugarId"] = visita.LugarId, ["creado"] = visita.Creado.Value, ["estado"] = "pendiente", ["aporteHecho"] = false });
                AbrirActividadDesdeElPerfil();
                var vista = pantalla.Actividad;
                var recorrido = pantalla.Accesibilidad.RecorridoConEstado();
                Assert.AreEqual("Tu actividad", recorrido[0].etiqueta);
                Assert.AreEqual(("Pendientes, 1", false), recorrido[1]);
                Assert.AreEqual(("Aportes", true), recorrido[2]);
                Assert.AreEqual(("Favoritos", false), recorrido[3]);
                Assert.AreEqual("1", vista.Q<Label>("actividad-pestana-pendientes-contador").text);
                vista.Elegir(PestanaActividad.Pendientes);
                recorrido = pantalla.Accesibilidad.RecorridoConEstado();
                Assert.AreEqual(("Aportes", false), recorrido[2]);
                Assert.AreEqual(("Pendientes, 1", true), recorrido[1]);
                Assert.IsTrue(vista.ClassListContains("actividad"));
                Assert.IsTrue(vista.Q("actividad-pestana-pendientes").ClassListContains(PantallaActividad.ClaseSeleccionada));
                Assert.IsFalse(vista.Q("actividad-pestana-aportes").ClassListContains(PantallaActividad.ClaseSeleccionada));
            }
        }

        [Test]
        public void Actividad_Pendientes_LugarCuandoYResponderAbreSuPregunta()
        {
            var (almacen, actividad) = ConActividad(conVisitas: true);
            using (actividad)
            {
                var visita = new Visita("bar-pepe", DateTime.UtcNow.AddHours(-2), EstadoVisita.Pendiente);
                almacen.Poner(RutaAna + "/visitas/" + visita.Id, new Dictionary<string, object>
                    { ["lugarId"] = visita.LugarId, ["creado"] = visita.Creado.Value, ["estado"] = "pendiente", ["aporteHecho"] = false });
                AbrirActividadDesdeElPerfil();
                var vista = pantalla.Actividad;
                vista.Elegir(PestanaActividad.Pendientes);
                Assert.AreEqual(1, vista.FilasPendientes.Count);
                var fila = vista.FilasPendientes[0];
                Assert.AreEqual("Responder", fila.boton.text);
                var textos = TextosDe(fila.boton.parent).ToList();
                Assert.AreEqual("Bar Pepe", textos[0]);
                StringAssert.Contains(":", textos[1]);
                StringAssert.StartsWith("Bar Pepe, ", fila.anuncio);
                StringAssert.EndsWith(", pendiente de responder", fila.anuncio);
                Assert.IsNull(cuentas.Visitas.PreguntaAbierta);
                vista.PulsarResponder(visita.Id);
                Assert.AreEqual(visita.Id, cuentas.Visitas.PreguntaAbierta?.Id, "Responder abre su pregunta (4.3).");
                Assert.IsTrue(pantalla.ActividadAbierta, "Y «Tu actividad» queda debajo.");
            }
        }

        [Test]
        public void Actividad_Pendientes_SeVaCuandoSeResponde()
        {
            var (almacen, actividad) = ConActividad(conVisitas: true);
            using (actividad)
            {
                var visita = new Visita("bar-pepe", DateTime.UtcNow.AddHours(-2), EstadoVisita.Pendiente);
                var ruta = RutaAna + "/visitas/" + visita.Id;
                almacen.Poner(ruta, new Dictionary<string, object>
                    { ["lugarId"] = visita.LugarId, ["creado"] = visita.Creado.Value, ["estado"] = "pendiente", ["aporteHecho"] = false });
                AbrirActividadDesdeElPerfil();
                pantalla.Actividad.Elegir(PestanaActividad.Pendientes);
                Assert.AreEqual(1, pantalla.Actividad.FilasPendientes.Count);
                almacen.Poner(ruta, new Dictionary<string, object>
                    { ["lugarId"] = visita.LugarId, ["creado"] = visita.Creado.Value, ["estado"] = "descartada", ["aporteHecho"] = false });
                Assert.AreEqual(0, pantalla.Actividad.FilasPendientes.Count);
                Assert.IsNotNull(pantalla.Actividad.Vacio);
            }
        }

        [Test]
        public void Actividad_Favoritos_TocarUnoAbreSuFicha()
        {
            var (_, actividad) = ConActividad(datos: a => a.Poner(RutaAna + "/favoritos/bar-pepe", new Dictionary<string, object>
                { ["tipo"] = "lugar", ["lugarId"] = "bar-pepe", ["creado"] = DateTime.UtcNow }));
            using (actividad)
            {
                AbrirActividadDesdeElPerfil();
                var vista = pantalla.Actividad;
                vista.Elegir(PestanaActividad.Favoritos);
                Assert.AreEqual(1, vista.FilasFavoritos.Count);
                Assert.AreEqual("Bar Pepe", TextosDe(vista.FilasFavoritos[0].boton).First());
                CollectionAssert.Contains(pantalla.Accesibilidad.Recorrido(), vista.FilasFavoritos[0].anuncio);
                vista.PulsarFavorito(vista.FilasFavoritos[0].favorito);
                Assert.IsFalse(pantalla.ActividadAbierta);
                Assert.IsFalse(pantalla.PerfilAbierto, "Se quita lo que tapa el mapa.");
                Assert.IsTrue(pantalla.FichaAbierta);
            }
        }

        [Test]
        public void Actividad_TextoGrande_NadaSeSaleDeLaPantalla()
        {
            EscalaFuente.Forzada = () => 2f; // TearDown la quita
            var (_, actividad) = ConActividad(datos: a => { PonerAporte(a, 1, 250, "confirmacion", concepto: "sesion"); PonerAporte(a, 2, 4000, "pionero"); });
            using (actividad)
            {
                AbrirActividadDesdeElPerfil();
                Assert.AreEqual(2, pantalla.Actividad.FilasAportes.Count);
                Assert.IsNull(pantalla.Actividad.Vacio);
            }
        }
    }
}
