using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Plan de tarde (historia 9.1): reglas puras y lectura/escritura del campo «plan».</summary>
    public class PruebasPlan
    {
        static readonly Coordenada Plaza = new Coordenada(36.7780, -6.3520);
        static string IdPunto(int n) => (new string('a', 19) + (char)('a' + n));

        static Plan Con(params string[] lugares)
        {
            var plan = Plan.Vacio;
            foreach (var l in lugares) Assert.AreEqual(ResultadoPlan.Hecho, ReglaPlan.Anadir(plan, Parada.DeLugar(l), out plan));
            return plan;
        }

        static string[] Ids(Plan plan) => plan.Paradas.Select(p => p.Id).ToArray();

        [Test]
        public void Anadir_Lugar_AlFinalYSinConceptos()
        {
            var plan = Con("a", "b");
            CollectionAssert.AreEqual(new[] { "a", "b" }, Ids(plan));
            Assert.IsEmpty(plan.Paradas[1].Conceptos);
            Assert.AreEqual(1, plan.Personas);
        }

        [Test]
        public void Anadir_LugarRepetido_SeRechazaYNoCambia()
        {
            var plan = Con("a");
            Assert.AreEqual(ResultadoPlan.Repetido, ReglaPlan.Anadir(plan, Parada.DeLugar("a"), out var nuevo));
            Assert.AreSame(plan, nuevo);
        }

        [Test]
        public void Anadir_Novena_SeRechazaConLleno()
        {
            var plan = Con(Enumerable.Range(0, 8).Select(i => "l" + i).ToArray());
            Assert.AreEqual(8, plan.Cuenta);
            Assert.AreEqual(ResultadoPlan.Lleno, ReglaPlan.Anadir(plan, Parada.DeLugar("otro"), out var nuevo));
            Assert.AreEqual(8, nuevo.Cuenta);
        }

        [Test]
        public void Anadir_Punto_ConNombreRecortadoYDireccion()
        {
            Assert.AreEqual(ResultadoPlan.Hecho, ReglaPlan.Anadir(Plan.Vacio,
                Parada.DePunto(IdPunto(0), "  Plaza  ", Plaza, "Calle Ancha 1"), out var plan));
            var p = plan.Paradas[0];
            Assert.IsTrue(p.EsPunto);
            Assert.AreEqual("Plaza", p.Nombre);
            Assert.AreEqual("Calle Ancha 1", p.Direccion);
            Assert.IsEmpty(p.Conceptos);
        }

        [Test]
        public void Anadir_PuntoACuatroMetros_EsRepetido_ACincoYMedio_No()
        {
            ReglaPlan.Anadir(Plan.Vacio, Parada.DePunto(IdPunto(0), "Plaza", Plaza), out var plan);
            double grado = 111195.0; // metros por grado de latitud
            var cerca = new Coordenada(Plaza.Latitud + 4.0 / grado, Plaza.Longitud);
            var lejos = new Coordenada(Plaza.Latitud + 5.5 / grado, Plaza.Longitud);
            Assert.AreEqual(ResultadoPlan.Repetido, ReglaPlan.Anadir(plan, Parada.DePunto(IdPunto(1), "Otra", cerca), out _));
            Assert.AreEqual(ResultadoPlan.Hecho, ReglaPlan.Anadir(plan, Parada.DePunto(IdPunto(1), "Otra", lejos), out var dos));
            Assert.AreEqual(2, dos.Cuenta);
        }

        [Test]
        public void Anadir_PuntoNoValido_Nombre_Id_Y_Coordenada()
        {
            Assert.AreEqual(ResultadoPlan.NoValido, ReglaPlan.Anadir(Plan.Vacio, Parada.DePunto(IdPunto(0), "  ", Plaza), out _));
            Assert.AreEqual(ResultadoPlan.NoValido, ReglaPlan.Anadir(Plan.Vacio, Parada.DePunto(IdPunto(0), new string('n', 41), Plaza), out _));
            Assert.AreEqual(ResultadoPlan.NoValido, ReglaPlan.Anadir(Plan.Vacio, Parada.DePunto("corto", "Plaza", Plaza), out _));
            Assert.AreEqual(ResultadoPlan.NoValido, ReglaPlan.Anadir(Plan.Vacio, Parada.DePunto(IdPunto(0), "Plaza", new Coordenada(91, 0)), out _));
            Assert.AreEqual(ResultadoPlan.Hecho, ReglaPlan.Anadir(Plan.Vacio, Parada.DePunto(IdPunto(0), new string('n', 40), Plaza), out _));
        }

        [Test]
        public void IdPunto_Nuevo_Son20Alfanumericos_YDistintos()
        {
            var a = ReglaPlan.NuevoIdPunto();
            Assert.IsTrue(ReglaPlan.IdPuntoValido(a));
            Assert.AreNotEqual(a, ReglaPlan.NuevoIdPunto());
            Assert.IsFalse(ReglaPlan.IdPuntoValido(a + "x"));
            Assert.IsFalse(ReglaPlan.IdPuntoValido(a.Substring(1) + "-"));
            Assert.IsFalse(ReglaPlan.IdPuntoValido(null));
        }

        [Test]
        public void Subir_Bajar_Mover_CambianElOrdenYRespetanLosLimites()
        {
            var plan = Con("a", "b", "c");
            CollectionAssert.AreEqual(new[] { "a", "c", "b" }, Ids(ReglaPlan.Bajar(plan, 1)));
            CollectionAssert.AreEqual(new[] { "a", "c", "b" }, Ids(ReglaPlan.Subir(plan, 2)));
            CollectionAssert.AreEqual(new[] { "b", "c", "a" }, Ids(ReglaPlan.Mover(plan, 0, 2)), "Arrastrar la primera al final.");
            CollectionAssert.AreEqual(new[] { "c", "a", "b" }, Ids(ReglaPlan.Mover(plan, 2, 0)));
            Assert.AreSame(plan, ReglaPlan.Subir(plan, 0));
            Assert.AreSame(plan, ReglaPlan.Bajar(plan, 2));
            Assert.AreSame(plan, ReglaPlan.Mover(plan, 1, 9));
        }

        [Test]
        public void Quitar_ConservaElOrden_YElIndiceMalo_NoHaceNada()
        {
            var plan = Con("a", "b", "c");
            CollectionAssert.AreEqual(new[] { "a", "c" }, Ids(ReglaPlan.Quitar(plan, 1)));
            Assert.AreSame(plan, ReglaPlan.Quitar(plan, 3));
            Assert.AreSame(plan, ReglaPlan.Quitar(plan, -1));
        }

        [Test]
        public void Personas_Entre1Y20()
        {
            var plan = Con("a");
            Assert.AreEqual(4, ReglaPlan.Personas(plan, 4).Personas);
            Assert.AreSame(plan, ReglaPlan.Personas(plan, 0), "Con 1, «−» no hace nada.");
            var veinte = ReglaPlan.Personas(plan, 20);
            Assert.AreSame(veinte, ReglaPlan.Personas(veinte, 21), "Con 20, «+» no hace nada.");
            Assert.AreEqual(1, ReglaPlan.Personas(plan, 4).Cuenta);
        }

        [Test]
        public void AlternarConcepto_Marca_Desmarca_YLosPuntosNoTienen()
        {
            ReglaPlan.Anadir(Con("bar"), Parada.DePunto(IdPunto(0), "Plaza", Plaza), out var plan);
            var marcado = ReglaPlan.AlternarConcepto(plan, 0, "menu");
            CollectionAssert.AreEqual(new[] { "menu" }, marcado.Paradas[0].Conceptos);
            var dos = ReglaPlan.AlternarConcepto(marcado, 0, "cafe");
            CollectionAssert.AreEqual(new[] { "menu", "cafe" }, dos.Paradas[0].Conceptos);
            CollectionAssert.AreEqual(new[] { "cafe" }, ReglaPlan.AlternarConcepto(dos, 0, "menu").Paradas[0].Conceptos);
            Assert.AreSame(plan, ReglaPlan.AlternarConcepto(plan, 1, "menu"));
            Assert.IsEmpty(plan.Paradas[0].Conceptos, "El plan anterior no cambia (inmutable).");
        }

        [Test]
        public void Renombrar_SoloPuntos_VacioOLargoNoSeAcepta()
        {
            ReglaPlan.Anadir(Con("bar"), Parada.DePunto(IdPunto(0), "Plaza", Plaza), out var plan);
            Assert.AreEqual("Mirador", ReglaPlan.Renombrar(plan, 1, " Mirador ").Paradas[1].Nombre);
            Assert.AreSame(plan, ReglaPlan.Renombrar(plan, 1, ""));
            Assert.AreSame(plan, ReglaPlan.Renombrar(plan, 1, new string('x', 41)));
            Assert.AreSame(plan, ReglaPlan.Renombrar(plan, 0, "Otro"), "Un lugar toma el nombre del lugar.");
        }

        // ───────────────────────── Lectura y escritura ─────────────────────────

        [Test]
        public void Mapa_Y_Leer_SeCorresponden()
        {
            ReglaPlan.Anadir(Con("bar"), Parada.DePunto(IdPunto(0), "Plaza", Plaza, "Calle Ancha 1"), out var plan);
            plan = ReglaPlan.Personas(ReglaPlan.AlternarConcepto(plan, 0, "menu"), 3);
            var mapa = PlanFirestore.Mapa(plan);
            CollectionAssert.AreEquivalent(new[] { "personas", "paradas" }, mapa.Keys);
            var leido = PlanFirestore.Leer(new Documento(true, new Dictionary<string, object> { ["plan"] = Normal(mapa) }, false));
            Assert.AreEqual(3, leido.Personas);
            Assert.AreEqual(2, leido.Cuenta);
            Assert.IsFalse(leido.Paradas[0].EsPunto);
            CollectionAssert.AreEqual(new[] { "menu" }, leido.Paradas[0].Conceptos);
            Assert.IsTrue(leido.Paradas[1].EsPunto);
            Assert.AreEqual("Plaza", leido.Paradas[1].Nombre);
            Assert.AreEqual("Calle Ancha 1", leido.Paradas[1].Direccion);
            Assert.AreEqual(Plaza.Latitud, leido.Paradas[1].Posicion.Latitud, 1e-9);
        }

        // Como llega de Firestore: mapas de solo lectura y listas
        static object Normal(object v) => v switch
        {
            Dictionary<string, object> d => d.ToDictionary(k => k.Key, k => Normal(k.Value)),
            List<object> l => l.Select(Normal).ToList(),
            System.Collections.IEnumerable l when !(v is string) => l.Cast<object>().Select(Normal).ToList(),
            _ => v,
        };

        [Test]
        public void Leer_SinPlan_Ilegible_O_ConParadasMalas_NoRompe()
        {
            Assert.IsTrue(PlanFirestore.Leer(new Documento(false, null, false)).EstaVacio);
            Assert.IsTrue(PlanFirestore.Leer(new Documento(true, new Dictionary<string, object>(), false)).EstaVacio);
            Assert.IsTrue(PlanFirestore.Leer(new Documento(true, new Dictionary<string, object> { ["plan"] = "x" }, false)).EstaVacio);
            var raro = new Dictionary<string, object>
            {
                ["personas"] = 99L,
                ["paradas"] = new List<object>
                {
                    new Dictionary<string, object> { ["lugarId"] = "bar", ["conceptos"] = new List<object> { "a", 5L, "a" } },
                    new Dictionary<string, object> { ["id"] = "corto", ["nombre"] = "x", ["lat"] = 1.0, ["lon"] = 1.0 },
                    "texto",
                },
            };
            var plan = PlanFirestore.Leer(new Documento(true, new Dictionary<string, object> { ["plan"] = raro }, false));
            Assert.AreEqual(1, plan.Personas, "Personas fuera de rango: 1.");
            Assert.AreEqual(1, plan.Cuenta, "Solo se queda la parada legible.");
            CollectionAssert.AreEqual(new[] { "a" }, plan.Paradas[0].Conceptos);
        }
    }
}
