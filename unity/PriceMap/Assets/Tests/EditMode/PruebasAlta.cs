using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PriceMap.Adaptadores.Datos;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Validación compartida del formulario y mezcla de lugares; el servicio comunitario se prueba en PruebasSitios.</summary>
    public class PruebasAlta
    {
        static readonly Coordenada Sanlucar = new Coordenada(36.78, -6.35);

        class RepoFalso : IRepositorioLugares
        {
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[] {
                new Lugar("bar-cachon", "Bar Cachón", "Bar", Plantilla.Hosteleria, Sanlucar) });
        }

        ServicioLugares lugares;
        [SetUp] public void Preparar()
        {
            lugares = new ServicioLugares(new RepoFalso()); lugares.Cargar();
        }

        // ── ReglaAlta ──
        [Test] public void Regla_ValeUnAltaCorrecto() =>
            Assert.IsEmpty(ReglaAlta.Validar("Bar Pepe", "Bar", Sanlucar, "Calle Ancha 1", "pepe@bar.es"));

        [TestCase("Ba", ErrorAlta.NombreCorto)]
        [TestCase("  ab  ", ErrorAlta.NombreCorto)]
        public void Regla_NombreCorto(string nombre, ErrorAlta error) =>
            CollectionAssert.AreEqual(new[] { error }, ReglaAlta.Validar(nombre, "Bar", Sanlucar, "", "pepe@bar.es"));

        [Test] public void Regla_NombreLargo() =>
            CollectionAssert.AreEqual(new[] { ErrorAlta.NombreLargo }, ReglaAlta.Validar(new string('x', 61), "Bar", Sanlucar, "", "a@b.es"));

        [Test] public void Regla_TipoDesconocido() =>
            CollectionAssert.AreEqual(new[] { ErrorAlta.TipoNoValido }, ReglaAlta.Validar("Bar Pepe", "Gasolinera", Sanlucar, "", "a@b.es"));

        [Test] public void Regla_FueraDeZona() =>
            CollectionAssert.AreEqual(new[] { ErrorAlta.FueraDeZona }, ReglaAlta.Validar("Bar Pepe", "Bar", new Coordenada(40.41, -3.70), "", "a@b.es"));

        [TestCase("pepe@")] [TestCase("pepe")] [TestCase("pe pe@bar.es")] [TestCase("pepe@bar")] [TestCase("")] [TestCase(null)]
        public void Regla_CorreoMal(string correo) =>
            CollectionAssert.AreEqual(new[] { ErrorAlta.CorreoNoValido }, ReglaAlta.Validar("Bar Pepe", "Bar", Sanlucar, "", correo));

        [Test] public void Regla_DireccionLarga() =>
            CollectionAssert.AreEqual(new[] { ErrorAlta.DireccionLarga }, ReglaAlta.Validar("Bar Pepe", "Bar", Sanlucar, new string('x', 201), "a@b.es"));

        [Test] public void Regla_TodosLosErroresJuntos() =>
            Assert.AreEqual(4, ReglaAlta.Validar("", "?", new Coordenada(0, 0), "", "x").Count);

        [Test] public void Regla_TiposSon29_YCoincidenConLosDatos()
        {
            Assert.AreEqual(29, Enum.GetValues(typeof(Plantilla)).Cast<Plantilla>().Sum(p => ReglaAlta.Tipos(p).Count));
            var datos = new RepositorioLugaresJson().Cargar();
            Assert.IsTrue(datos.Ok);
            foreach (var l in datos.Valor) Assert.AreEqual(l.Plantilla, ReglaAlta.PlantillaDe(l.Tipo), $"{l.Id} ({l.Tipo})");
            foreach (var p in Enum.GetValues(typeof(Plantilla)).Cast<Plantilla>())
                foreach (var tipo in ReglaAlta.Tipos(p)) Assert.IsTrue(PriceMap.UI.IconosLugar.TieneGlifoPropio(tipo), tipo);
        }

        [Test] public void Regla_Id()
        {
            var id = ReglaAlta.NuevoId();
            Assert.IsTrue(ReglaAlta.EsIdAlta(id), id);
            Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-z0-9-]{1,60}$"));
            Assert.IsFalse(ReglaAlta.EsIdAlta("alta:abc")); Assert.IsFalse(ReglaAlta.EsIdAlta("bar-cachon")); Assert.IsFalse(ReglaAlta.EsIdAlta(null));
            Assert.AreNotEqual(id, ReglaAlta.NuevoId());
        }

        [Test] public void Reglas_IgualQueReglaAlta()
        {
            var ruta = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "firebase", "firestore.rules"));
            var reglas = System.IO.File.ReadAllText(ruta);
            int inicio = reglas.IndexOf("function plantillaDeTipo", StringComparison.Ordinal);
            int fin = reglas.IndexOf("match /lugares/{lugarId} {", inicio, StringComparison.Ordinal);
            Assert.Greater(inicio, 0); Assert.Greater(fin, inicio);
            var f = reglas.Substring(inicio, fin - inicio);
            foreach (var p in Enum.GetValues(typeof(Plantilla)).Cast<Plantilla>())
                StringAssert.Contains($"plantilla == '{ReglaAlta.Clave(p)}' && tipo in [{string.Join(", ", ReglaAlta.Tipos(p).Select(t => "'" + t + "'"))}]", f);
            var c = System.Globalization.CultureInfo.InvariantCulture;
            StringAssert.Contains($"d.lat >= {ReglaAlta.LatitudMinima.ToString("0.00", c)} && d.lat <= {ReglaAlta.LatitudMaxima.ToString("0.00", c)}", f);
            StringAssert.Contains($"d.lon >= {ReglaAlta.LongitudMinima.ToString("0.00", c)} && d.lon <= {ReglaAlta.LongitudMaxima.ToString("0.00", c)}", f);
            StringAssert.Contains($"d.nombre.trim().size() >= {ReglaAlta.NombreMinimo} && d.nombre.size() <= {ReglaAlta.NombreMaximo}", f);
            StringAssert.Contains($"d.direccion.size() <= {ReglaAlta.DireccionMaxima}", f);
            StringAssert.Contains($"e.size() <= {ReglaAlta.CorreoMaximo}", reglas);
        }

        // ── ServicioLugares ──
        [Test] public void Lugares_BaseGanaSiSeRepiteElId_YAvisaSoloSiCambia()
        {
            int avisos = 0; lugares.AltasCambiadas += () => avisos++;
            var propio = new Lugar("alta-aaaaaaaaaaaaaaaaaaaa", "Nuevo", "Bar", Plantilla.Hosteleria, Sanlucar);
            var repetido = new Lugar("bar-cachon", "Falso", "Bar", Plantilla.Hosteleria, Sanlucar);
            lugares.PonerAltas(new[] { propio, repetido });
            Assert.AreEqual(1, avisos); Assert.AreEqual(2, lugares.Lugares.Count); Assert.AreEqual(1, lugares.Altas.Count);
            Assert.AreEqual("Bar Cachón", lugares.Buscar("bar-cachon").Nombre);
            lugares.PonerAltas(new[] { propio, repetido }); Assert.AreEqual(1, avisos);
            lugares.PonerAltas(null); Assert.AreEqual(2, avisos); Assert.AreEqual(1, lugares.Lugares.Count); Assert.IsNull(lugares.Buscar(propio.Id));
        }

        [Test] public void Lugares_RecargarConservaLosAltas()
        {
            lugares.PonerAltas(new[] { new Lugar("alta-aaaaaaaaaaaaaaaaaaaa", "Nuevo", "Bar", Plantilla.Hosteleria, Sanlucar) });
            lugares.Cargar();
            Assert.AreEqual(2, lugares.Lugares.Count);
        }
    }
}
