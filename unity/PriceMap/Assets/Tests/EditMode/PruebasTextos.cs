using NUnit.Framework;
using PriceMap.EditorTools;
using PriceMap.UI;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Todos los textos que usa la UI existen en la tabla "Textos" en es-ES (NFR-5).</summary>
    public class PruebasTextos
    {
        [Test]
        public void CadaClaveDeLaUITieneTextoEnEspanol()
        {
            var coleccion = LocalizationEditorSettings.GetStringTableCollection(ClavesTexto.Tabla);
            Assert.IsNotNull(coleccion, "Falta la tabla de Localization \"Textos\" (menú PriceMap ▸ Preparar interfaz).");
            var tabla = coleccion.GetTable(new LocaleIdentifier("es-ES")) as StringTable;
            Assert.IsNotNull(tabla, "La tabla \"Textos\" no tiene la locale es-ES.");

            foreach (var clave in ClavesTexto.Todas)
            {
                var entrada = tabla.GetEntry(clave);
                Assert.IsNotNull(entrada, $"Falta la clave {clave} en la tabla es-ES.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(entrada.Value), $"La clave {clave} está vacía.");
            }
        }

        [Test]
        public void LaTablaTieneLosTextosDelGenerador()
        {
            var tabla = (StringTable)LocalizationEditorSettings.GetStringTableCollection(ClavesTexto.Tabla).GetTable(new LocaleIdentifier("es-ES"));
            int entradas = 0;
            foreach (var entrada in tabla.Values)
            {
                entradas++;
                Assert.IsTrue(PrepararInterfaz.TextosEs.TryGetValue(entrada.Key, out var texto), $"PrepararInterfaz no define {entrada.Key}.");
                Assert.AreEqual(texto, entrada.Value, $"{entrada.Key}: falta pasar PriceMap ▸ Preparar interfaz.");
            }
            Assert.AreEqual(PrepararInterfaz.TextosEs.Count, entradas);
        }

        [Test]
        public void ElGeneradorCubreTodasLasClaves()
        {
            foreach (var clave in ClavesTexto.Todas)
                Assert.IsTrue(PrepararInterfaz.TextosEs.ContainsKey(clave), $"PrepararInterfaz no define el texto de {clave}.");
        }

        /// <summary>Historia 4.8b: cada criterio de valoración tiene nombre en español con la clave pregunta.Criterio.&lt;id&gt;.</summary>
        [TestCase(PriceMap.Dominio.Plantilla.Hosteleria)]
        [TestCase(PriceMap.Dominio.Plantilla.Ocio)]
        public void CadaCriterioDeValoracionTieneTexto(PriceMap.Dominio.Plantilla plantilla)
        {
            foreach (var id in PriceMap.Dominio.CriteriosValoracion.De(plantilla))
            {
                string clave = "pregunta.Criterio." + id;
                CollectionAssert.Contains(ClavesTexto.Todas, clave);
                Assert.IsTrue(PrepararInterfaz.TextosEs.TryGetValue(clave, out var texto) && !string.IsNullOrWhiteSpace(texto), $"Sin texto para {clave}.");
            }
        }
    }
}
