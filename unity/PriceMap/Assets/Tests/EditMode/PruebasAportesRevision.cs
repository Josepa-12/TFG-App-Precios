using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PriceMap.Aplicacion;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>Historia 7.2: el servicio de aportes pasa la revisión al flujo y «Sí, 40 €» es una confirmación normal.</summary>
    public partial class PruebasAportes
    {
        ServicioAportes AbrirConRevision(Lugar lugar, Func<string, Revision> revision)
        {
            aportes = new ServicioAportes(cuentas, servicio, new AportesFirestore(almacen), _ => lugar, () => ahora, null, null,
                revision: revision);
            Poner(IdHoy, ahora.AddHours(-2), "pendiente");
            Assert.True(servicio.AbrirPregunta(IdHoy));
            return aportes;
        }

        static Revision RevisionDe(params string[] ids)
        {
            var hoy = DateTime.UtcNow;
            var avisos = new List<Aviso>();
            foreach (var id in ids) for (int i = 0; i < 3; i++) avisos.Add(new Aviso("clinica-areas", id, TipoAviso.PrecioCambiado, 1, hoy.AddDays(-1)));
            return ReglaRevision.Calcular(avisos, null, hoy);
        }

        [Test] public async Task Revision_ElConceptoEnRevisionSaleElPrimero_YSiConfirmaConElMismoValor()
        {
            var lugar = PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto("sesion"), PruebasFlujoPregunta.Concepto("consulta"));
            string pedido = null;
            var s = AbrirConRevision(lugar, id => { pedido = id; return RevisionDe("consulta"); });
            s.HasIdo(true);
            Assert.AreEqual("clinica-areas", pedido, "Pide la revisión del lugar de la pregunta.");
            Assert.AreEqual("consulta", s.Flujo.Opciones[0].ConceptoId); Assert.True(s.Flujo.Opciones[0].EnRevision);
            s.Elegir("consulta");
            Assert.True(s.Flujo.PideConfirmar);
            await s.Confirmar();
            var publico = almacen.Escrituras.First(e => e.ruta.StartsWith("lugares/clinica-areas/aportes/"));
            Assert.AreEqual("consulta", publico.campos["conceptoId"]);
            Assert.AreEqual(5000, publico.campos["importeCent"], "El mismo valor que se mostraba.");
            Assert.AreEqual("fijo", publico.campos["forma"]);
            // Y con ese aporte nuevo, los avisos anteriores quedan fuera
            var tras = ReglaRevision.Calcular(new[] { new Aviso("clinica-areas", "consulta", TipoAviso.PrecioCambiado, 2, DateTime.UtcNow.AddHours(-1)),
                new Aviso("clinica-areas", "consulta", TipoAviso.PrecioCambiado, 1, DateTime.UtcNow.AddHours(-1)) },
                new[] { AportePrecio.Fijo("consulta", 5000, DateTime.UtcNow) }, DateTime.UtcNow);
            Assert.False(tras.EnRevision("consulta"));
        }

        [Test] public void Revision_SinFuncion_ElFlujoNoCambia()
        {
            var lugar = PruebasFlujoPregunta.Lugar(PruebasFlujoPregunta.Concepto("sesion"), PruebasFlujoPregunta.Concepto("consulta"));
            var s = AbrirConRevision(lugar, null);
            s.HasIdo(true);
            CollectionAssert.AreEqual(new[] { "sesion", "consulta" }, s.Flujo.Opciones.Select(o => o.ConceptoId));
            Assert.False(s.Flujo.Opciones.Any(o => o.EnRevision));
        }
    }
}
