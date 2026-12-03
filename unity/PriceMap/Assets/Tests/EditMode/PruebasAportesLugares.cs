using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PriceMap.Adaptadores.Datos;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 4.10, parte 2: leer los aportes en tiempo real. Escucha (adaptador sobre el almacén en memoria), qué
    /// lugares se escuchan (ficha y visibles, máximo 30), mezcla con el lugar (filas nuevas de gasto por persona y de
    /// sugeridos) y que nada se escribe. La ficha y los marcadores, en PruebasFicha y PruebasMarcadores.
    /// </summary>
    public class PruebasAportesLugares
    {
        static readonly DateTime Ahora = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);
        const string Gasto = "Gasto por persona", PorPersona = "persona";
        int siguiente;

        AlmacenEnMemoria almacen;
        ServicioAportesLugares servicio;
        readonly List<string> cambiados = new List<string>();

        [SetUp]
        public void Preparar()
        {
            almacen = new AlmacenEnMemoria();
            servicio = Nuevo(new AportesPublicosAlmacen(almacen));
            cambiados.Clear();
            servicio.Cambiado += cambiados.Add;
        }

        static ServicioAportesLugares Nuevo(IAportesPublicos puerto, ServicioLugares lugares = null) =>
            new ServicioAportesLugares(puerto, lugares, new CatalogoConceptosJson(), () => Gasto, () => PorPersona, () => Ahora);

        /// <summary>Aporte público fijo tal como lo escribe AportesFirestore (sin autor).</summary>
        void Fijo(string lugar, string concepto, int cent, int diasAtras = 1) =>
            almacen.Poner(AportesPublicosAlmacen.Coleccion(lugar) + "/a" + (siguiente++), new Dictionary<string, object>
            {
                ["lugarId"] = lugar, ["conceptoId"] = concepto, ["forma"] = "fijo", ["importeCent"] = cent,
                ["creado"] = Ahora.AddDays(-diasAtras),
            });

        void Tramo(string lugar, int min, int? max) =>
            almacen.Poner(AportesPublicosAlmacen.Coleccion(lugar) + "/a" + (siguiente++), new Dictionary<string, object>
            {
                ["lugarId"] = lugar, ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = min,
                ["maxCent"] = max, ["creado"] = Ahora.AddDays(-1),
            });

        static Lugar Barberia() => new Lugar("barberia", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, new Coordenada(36.76, -6.36));
        static Lugar Bar(params Concepto[] conceptos) =>
            new Lugar("bar", "Bar Cachón", "Bar", Plantilla.Hosteleria, new Coordenada(36.78, -6.34), conceptos: conceptos);

        static Lugar Clinica() => new Lugar("clinica", "Clínica", "Clínica privada", Plantilla.ServicioLocal, new Coordenada(36.78, -6.35),
            conceptos: new[]
            {
                new Concepto("fisio/sesion", "Fisioterapia", "Sesión", "sesión",
                    new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Desde(4000), "https://x", Ahora.AddDays(-30))),
                    new[] { new Variante("fisio/sesion@bono", CondicionVariante.DeCliente("con-bono"),
                        new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(3500), "https://x", Ahora.AddDays(-30)))) }),
            });

        void Escuchar(params string[] ids) => servicio.Actualizar(null, () => ids, 0);

        [Test]
        public void ParadasDelPlan_SeEscuchanAunqueNoSeanFichaNiVisibles_YElGastoUsaLosClientes()
        {
            for (int i = 0; i < 3; i++) Fijo("clinica", "fisio/sesion", 3000);
            servicio.Actualizar(null, () => new[] { "otro" }, 0, null, new[] { "clinica" });
            var lugar = servicio.ConAportes(Clinica());
            Assert.AreEqual(3, lugar.Conceptos.Single().Fuentes.Aportes.Count);
            var gasto = CalculadoraPlan.Calcular(new Plan(2, new[] { Parada.DeLugar("clinica") }), _ => lugar, Ahora, Ahora);
            Assert.AreEqual(6000, gasto.MinCent, "30 € de los clientes × 2 personas, no el «desde 40 €» de la web.");
            Assert.AreEqual(6000, gasto.MaxCent);
        }

        // ── Mezcla ──

        [Test]
        public void ConTresAportesLaFilaPasaASegunTresClientes()
        {
            Escuchar("clinica");
            for (int i = 0; i < 3; i++) Fijo("clinica", "fisio/sesion", 3000);
            var c = servicio.ConAportes(Clinica()).Conceptos.Single();
            Assert.AreEqual(3, c.Fuentes.Aportes.Count);
            var p = CalculadoraPrecio.Calcular(c.Fuentes, Ahora);
            Assert.AreEqual(TipoOrigen.Clientes, p.Origen.Tipo);
            Assert.AreEqual(3, p.Origen.NClientes);
            Assert.AreEqual(0, c.Variantes.Single().Fuentes.Aportes.Count, "Los del concepto no cuentan para la variante.");
        }

        [Test]
        public void CadaVarianteRecibeLosSuyos()
        {
            Escuchar("clinica");
            for (int i = 0; i < 3; i++) Fijo("clinica", "fisio/sesion@bono", 3000);
            var c = servicio.ConAportes(Clinica()).Conceptos.Single();
            Assert.AreEqual(0, c.Fuentes.Aportes.Count);
            Assert.AreEqual(3, c.Variantes.Single().Fuentes.Aportes.Count);
        }

        [Test]
        public void SinAportesElLugarEsElMismo()
        {
            var lugar = Clinica();
            Assert.AreSame(lugar, servicio.ConAportes(lugar), "Sin escuchar.");
            Escuchar("clinica");
            Assert.AreSame(lugar, servicio.ConAportes(lugar), "Escuchando, sin aportes.");
        }

        [Test]
        public void HosteleriaConCuatroTramosTieneGastoPorPersonaPrimero()
        {
            var otro = new Concepto("menu", "", "Menú", "persona",
                new FuentesPrecio(Plantilla.Hosteleria, new PrecioWeb(ValorPrecio.Fijo(1200), "https://x", Ahora.AddDays(-30))));
            Escuchar("bar");
            Tramo("bar", 1000, 2000); Tramo("bar", 1000, 2000); Tramo("bar", 2000, 3000); Tramo("bar", 3000, 5000);
            var lugar = servicio.ConAportes(Bar(otro));
            Assert.AreEqual(2, lugar.Conceptos.Count);
            var gasto = lugar.Conceptos[0];
            Assert.AreEqual(TramoGasto.ConceptoGasto, gasto.Id);
            Assert.AreEqual(Gasto, gasto.Nombre);
            Assert.AreEqual(PorPersona, gasto.Unidad);
            var p = CalculadoraPrecio.Calcular(gasto.Fuentes, Ahora);
            Assert.AreEqual(FormaPrecio.Rango, p.Valor.Value.Forma);
            Assert.AreEqual(4, p.Origen.NClientes);
            Assert.AreEqual("menu", lugar.Conceptos[1].Id);
        }

        [Test]
        public void ConDosTramosNoHayFilaNueva()
        {
            Escuchar("bar");
            Tramo("bar", 1000, 2000); Tramo("bar", 1000, 2000);
            Assert.AreEqual(0, servicio.ConAportes(Bar()).Conceptos.Count);
        }

        [Test]
        public void TramosViejosNoDanFila()
        {
            Escuchar("bar");
            for (int i = 0; i < 3; i++)
                almacen.Poner(AportesPublicosAlmacen.Coleccion("bar") + "/v" + i, new Dictionary<string, object>
                {
                    ["lugarId"] = "bar", ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = 1000,
                    ["maxCent"] = 2000, ["creado"] = Ahora.AddDays(-ParametrosNegocio.VentanaAportesDias - 1),
                });
            Assert.AreEqual(0, servicio.ConAportes(Bar()).Conceptos.Count, "Fuera de la ventana de 6 meses.");
        }

        [Test]
        public void SugeridoConTresAportesEsFilaNuevaConNombreYUnidad()
        {
            Escuchar("barberia");
            for (int i = 0; i < 3; i++) Fijo("barberia", "corte-de-pelo", 1200);
            var c = servicio.ConAportes(Barberia()).Conceptos.Single();
            Assert.AreEqual("corte-de-pelo", c.Id);
            Assert.AreEqual("Corte de pelo", c.Nombre);
            Assert.AreEqual("servicio", c.Unidad);
            Assert.AreEqual(ValorPrecio.Fijo(1200), CalculadoraPrecio.Calcular(c.Fuentes, Ahora).Valor);
        }

        [Test]
        public void ElSugeridoVaAlFinal()
        {
            var lugar = new Lugar("barberia", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, new Coordenada(36.76, -6.36),
                conceptos: new[] { new Concepto("tinte-propio", "", "Tinte", "servicio",
                    new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(2000), "https://x", Ahora.AddDays(-30)))) });
            Escuchar("barberia");
            for (int i = 0; i < 3; i++) Fijo("barberia", "arreglo-de-barba", 800);
            CollectionAssert.AreEqual(new[] { "tinte-propio", "arreglo-de-barba" }, servicio.ConAportes(lugar).Conceptos.Select(c => c.Id));
        }

        [Test]
        public void IdsDesconocidosSeIgnoran()
        {
            Escuchar("barberia", "clinica");
            for (int i = 0; i < 3; i++)
            {
                Fijo("barberia", "concepto-inventado", 1000);
                Fijo("barberia", TramoGasto.ConceptoGasto, 1000); // gasto por persona fuera de hostelería
                Fijo("barberia", "consulta", 1000);                // sugerido de otro tipo de lugar
                Fijo("clinica", "fisio/otra", 1000);
            }
            Assert.AreEqual(0, servicio.ConAportes(Barberia()).Conceptos.Count);
            var clinica = servicio.ConAportes(Clinica());
            Assert.AreEqual(1, clinica.Conceptos.Count);
            Assert.AreEqual(0, clinica.Conceptos[0].Fuentes.Aportes.Count);
        }

        [Test]
        public void UnSugeridoConIdDeGastoODeVarianteNoRepiteFila()
        {
            var sugeridos = new[] { new ConceptoSugerido("gasto-persona", "Gasto", "persona") };
            var bar = ReglaAportesLugar.Mezclar(Bar(), Enumerable.Range(0, 3)
                .Select(_ => AportePrecio.Tramo(TramoGasto.ConceptoGasto, 1000, 2000, Ahora.AddDays(-1))).ToList(), sugeridos, Gasto, PorPersona, Ahora);
            Assert.AreEqual(1, bar.Conceptos.Count, "Solo la fila de gasto por persona.");
            Assert.AreEqual(Gasto, bar.Conceptos[0].Nombre);

            var lugar = new Lugar("l", "L", "Barbería", Plantilla.ServicioLocal, new Coordenada(36.7, -6.3), conceptos: new[] {
                new Concepto("corte", "", "Corte", "servicio", new FuentesPrecio(Plantilla.ServicioLocal),
                    new[] { new Variante("corte-v", CondicionVariante.DeCliente("con-bono"), new FuentesPrecio(Plantilla.ServicioLocal)) }) });
            var mezclado = ReglaAportesLugar.Mezclar(lugar, Enumerable.Range(0, 3)
                .Select(_ => AportePrecio.Fijo("corte-v", 1000, Ahora.AddDays(-1))).ToList(),
                new[] { new ConceptoSugerido("corte-v", "Corte V", "servicio") }, Gasto, PorPersona, Ahora);
            CollectionAssert.AreEqual(new[] { "corte" }, mezclado.Conceptos.Select(c => c.Id), "El id de la variante no da otra fila.");
            Assert.AreEqual(3, mezclado.Conceptos[0].Variantes[0].Fuentes.Aportes.Count);
        }

        [Test]
        public void UnLugarPublicoSigueSinPrecio()
        {
            var publico = new Lugar("centro", "Centro de salud", "Centro de salud", Plantilla.ServicioLocal, new Coordenada(36.77, -6.35), publico: true);
            Escuchar("centro");
            for (int i = 0; i < 3; i++) Fijo("centro", "servicio", 1000);
            Assert.AreEqual(0, servicio.ConAportes(publico).Conceptos.Count);
        }

        // ── Escucha (adaptador) ──

        [Test]
        public void ElAdaptadorLeeFijosTramosYAbiertosEIgnoraLoIlegible()
        {
            Escuchar("bar");
            string col = AportesPublicosAlmacen.Coleccion("bar");
            Fijo("bar", "menu", 1250);
            Tramo("bar", 5000, null);
            almacen.Poner(col + "/sinmax", new Dictionary<string, object>
                { ["lugarId"] = "bar", ["conceptoId"] = "gasto-persona", ["forma"] = "tramo", ["minCent"] = 5000, ["creado"] = Ahora });
            // Ilegibles: sin fecha, forma rara, importe de texto, de otro lugar, sin concepto, máximo de texto
            almacen.Poner(col + "/x1", new Dictionary<string, object> { ["lugarId"] = "bar", ["conceptoId"] = "menu", ["forma"] = "fijo", ["importeCent"] = 1000 });
            almacen.Poner(col + "/x2", new Dictionary<string, object> { ["lugarId"] = "bar", ["conceptoId"] = "menu", ["forma"] = "rango", ["importeCent"] = 1000, ["creado"] = Ahora });
            almacen.Poner(col + "/x3", new Dictionary<string, object> { ["lugarId"] = "bar", ["conceptoId"] = "menu", ["forma"] = "fijo", ["importeCent"] = "10", ["creado"] = Ahora });
            almacen.Poner(col + "/x4", new Dictionary<string, object> { ["lugarId"] = "otro", ["conceptoId"] = "menu", ["forma"] = "fijo", ["importeCent"] = 1000, ["creado"] = Ahora });
            almacen.Poner(col + "/x5", new Dictionary<string, object> { ["lugarId"] = "bar", ["forma"] = "fijo", ["importeCent"] = 1000, ["creado"] = Ahora });
            almacen.Poner(col + "/x6", new Dictionary<string, object> { ["lugarId"] = "bar", ["conceptoId"] = "gasto-persona", ["forma"] = "tramo", ["minCent"] = 1000, ["maxCent"] = "20", ["creado"] = Ahora });

            var aportes = servicio.De("bar");
            Assert.AreEqual(3, aportes.Count);
            var fijo = aportes.Single(a => !a.EsTramo);
            Assert.AreEqual(("menu", 1250, Ahora.AddDays(-1)), (fijo.ConceptoId, fijo.ImporteCent, fijo.Creado));
            Assert.IsTrue(aportes.Where(a => a.EsTramo).All(a => a.MinCent == 5000 && a.MaxCent == null), "Nulo o sin clave: abierto.");
        }

        [Test]
        public void UnAporteNuevoDeOtroUsuarioLlegaAlMomento()
        {
            Escuchar("clinica");
            cambiados.Clear();
            Fijo("clinica", "fisio/sesion", 3000);
            CollectionAssert.AreEqual(new[] { "clinica" }, cambiados, "Avisa del lugar al llegar la foto.");
            Assert.AreEqual(1, servicio.De("clinica").Count);
        }

        [Test]
        public void NuncaSeEscribeNada()
        {
            Escuchar("clinica", "bar", "barberia");
            for (int i = 0; i < 3; i++) { Fijo("clinica", "fisio/sesion", 3000); Tramo("bar", 1000, 2000); Fijo("barberia", "corte-de-pelo", 1000); }
            servicio.ConAportes(Clinica()); servicio.ConAportes(Bar()); servicio.ConAportes(Barberia());
            Escuchar();
            servicio.Parar();
            Assert.IsEmpty(almacen.Escrituras, "Ninguna escritura (Poner es el servidor, no la app).");
            Assert.IsEmpty(almacen.Borrados);
        }

        // ── Qué se escucha ──

        static IEnumerable<string> Ids(int n) => Enumerable.Range(0, n).Select(i => "lugar-" + i);

        [Test]
        public void ConCuarentaVisiblesSeEscuchanTreintaLaFichaPrimero()
        {
            servicio.Actualizar("ficha", () => Ids(40), 0);
            Assert.AreEqual(ParametrosNegocio.AportesEscuchasMaximo, servicio.Escuchados.Count);
            Assert.AreEqual(30, almacen.Escuchando);
            Assert.AreEqual("ficha", servicio.Escuchados[0]);
            CollectionAssert.AreEqual(Ids(29), servicio.Escuchados.Skip(1), "Los más cercanos al centro, en su orden.");
        }

        [Test]
        public void LaFichaYaVisibleNoSeCuentaDosVeces()
        {
            servicio.Actualizar("lugar-3", () => Ids(40), 0);
            Assert.AreEqual(30, servicio.Escuchados.Count);
            Assert.AreEqual(30, servicio.Escuchados.Distinct().Count());
            Assert.AreEqual("lugar-3", servicio.Escuchados[0]);
        }

        [Test]
        public void AlSalirDeLaVistaSeDejaDeEscucharYSeOlvida()
        {
            Escuchar("clinica", "bar");
            for (int i = 0; i < 3; i++) Fijo("clinica", "fisio/sesion", 3000);
            cambiados.Clear();
            servicio.Actualizar(null, () => new[] { "bar" }, 5);
            Assert.AreEqual(1, almacen.Escuchando);
            CollectionAssert.AreEqual(new[] { "bar" }, servicio.Escuchados);
            Assert.IsEmpty(servicio.De("clinica"));
            CollectionAssert.AreEqual(new[] { "clinica" }, cambiados, "Su marcador vuelve a lo empaquetado.");
            Fijo("clinica", "fisio/sesion", 3000);
            Assert.IsEmpty(servicio.De("clinica"), "Ya no se escucha.");
        }

        [Test]
        public void LaListaSeRehaceComoMuchoUnaVezPorSegundoSalvoAlCambiarLaFicha()
        {
            int pedidas = 0;
            IEnumerable<string> Visibles() { pedidas++; return new[] { "a", "b" }; }
            Assert.IsTrue(servicio.Actualizar(null, Visibles, 10));
            Assert.IsFalse(servicio.Actualizar(null, Visibles, 10.5));
            Assert.AreEqual(1, pedidas, "Los visibles ni se piden.");
            Assert.IsTrue(servicio.Actualizar("ficha", Visibles, 10.6), "Ficha nueva: al momento.");
            Assert.AreEqual("ficha", servicio.Escuchados[0]);
            Assert.IsFalse(servicio.Actualizar("ficha", Visibles, 11.2));
            Assert.IsTrue(servicio.Actualizar("ficha", Visibles, 11.6));
        }

        // ── Lugar de la pregunta de llegada (historia 4.10, parte 3) ──

        [Test]
        public void ElLugarDeLaPreguntaSeEscuchaTrasLaFichaAunqueNoSeVea()
        {
            servicio.Actualizar("ficha", () => Ids(40), 0, "pregunta");
            Assert.AreEqual(ParametrosNegocio.AportesEscuchasMaximo, servicio.Escuchados.Count, "Dentro del máximo.");
            Assert.AreEqual("ficha", servicio.Escuchados[0]);
            Assert.AreEqual("pregunta", servicio.Escuchados[1]);
            CollectionAssert.AreEqual(Ids(28), servicio.Escuchados.Skip(2));
            Fijo("pregunta", "menu", 1450);
            Assert.AreEqual(1, servicio.De("pregunta").Count);
            CollectionAssert.Contains(cambiados, "pregunta");
        }

        [Test]
        public void AlAbrirYCerrarLaPreguntaLaListaSeRehaceAlMomento()
        {
            Assert.IsTrue(servicio.Actualizar(null, () => new[] { "a" }, 10));
            Assert.IsTrue(servicio.Actualizar(null, () => new[] { "a" }, 10.1, "pregunta"), "Pregunta nueva: al momento.");
            CollectionAssert.AreEqual(new[] { "pregunta", "a" }, servicio.Escuchados);
            Assert.IsFalse(servicio.Actualizar(null, () => new[] { "a" }, 10.2, "pregunta"));
            Assert.IsTrue(servicio.Actualizar(null, () => new[] { "a" }, 10.3), "Al cerrarla, vuelve la lista normal.");
            CollectionAssert.AreEqual(new[] { "a" }, servicio.Escuchados);
        }

        [Test]
        public void LaPreguntaDelLugarDeLaFichaNoSeCuentaDosVeces()
        {
            servicio.Actualizar("clinica", () => new[] { "clinica", "bar" }, 0, "clinica");
            CollectionAssert.AreEqual(new[] { "clinica", "bar" }, servicio.Escuchados);
        }

        [Test]
        public void ElResumenDelServicioDeLugaresUsaLosAportes()
        {
            var repo = new RepositorioFijo(Clinica());
            var lugares = new ServicioLugares(repo);
            Assert.IsTrue(lugares.Cargar().Ok);
            var conLugares = Nuevo(new AportesPublicosAlmacen(almacen), lugares);
            Assert.AreEqual(4000, lugares.Resumen("clinica", Ahora).Valor.PrecioAnunciado.Value.MinCent);
            conLugares.Actualizar(null, () => new[] { "clinica" }, 0);
            for (int i = 0; i < 3; i++) Fijo("clinica", "fisio/sesion", 1000);
            Assert.AreEqual(1000, lugares.Resumen("clinica", Ahora).Valor.PrecioAnunciado.Value.MinCent, "El «desde» baja.");
            Assert.AreSame(repo.Lugar, lugares.Buscar("clinica"), "Buscar sigue dando el lugar cargado.");
        }

        sealed class RepositorioFijo : IRepositorioLugares
        {
            public readonly Lugar Lugar;
            public RepositorioFijo(Lugar lugar) { Lugar = lugar; }
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[] { Lugar });
        }

        // ── Fallos ──

        /// <summary>Puerto que falla al escuchar (o, con Lanzar, lanza).</summary>
        sealed class PuertoQueFalla : IAportesPublicos
        {
            public int Veces;
            public bool Lanzar;
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<AportePrecio>>> alCambiar)
            {
                Veces++;
                if (Lanzar) throw new InvalidOperationException("roto");
                alCambiar(Resultado<IReadOnlyList<AportePrecio>>.Fallo(ErroresServidor.NoDisponible));
                return null;
            }
        }

        [Test]
        public void SiLaEscuchaFallaSeVeLoEmpaquetadoYSeReintentaMasTarde()
        {
            var puerto = new PuertoQueFalla();
            var s = Nuevo(puerto);
            var lugar = Clinica();
            Assert.DoesNotThrow(() => s.Actualizar("clinica", null, 0));
            Assert.AreSame(lugar, s.ConAportes(lugar));
            Assert.AreEqual(1, puerto.Veces);
            s.Actualizar("clinica", null, 5);
            Assert.AreEqual(1, puerto.Veces, "Aún no toca reintentar.");
            s.Actualizar("clinica", null, ParametrosNegocio.AportesSegundosReintento + 0.5);
            Assert.AreEqual(2, puerto.Veces);
            puerto.Lanzar = true;
            Assert.DoesNotThrow(() => s.Actualizar("clinica", null, 30));
            Assert.AreSame(lugar, s.ConAportes(lugar));
        }

        [Test]
        public void UnFalloTrasLlegarOlvidaLosAportes()
        {
            var puerto = new PuertoManual();
            var s = Nuevo(puerto);
            var avisos = new List<string>();
            s.Cambiado += avisos.Add;
            s.Actualizar("clinica", null, 0);
            puerto.Aviso(Resultado<IReadOnlyList<AportePrecio>>.Exito(Enumerable.Range(0, 3)
                .Select(_ => AportePrecio.Fijo("fisio/sesion", 1000, Ahora)).ToList()));
            Assert.AreEqual(3, s.De("clinica").Count);
            puerto.Aviso(Resultado<IReadOnlyList<AportePrecio>>.Fallo(ErroresServidor.SinConexion));
            Assert.IsEmpty(s.De("clinica"));
            Assert.AreEqual(2, avisos.Count);
            Assert.IsTrue(puerto.Parada, "La escucha se suelta.");
        }

        sealed class PuertoManual : IAportesPublicos, IDisposable
        {
            public Action<Resultado<IReadOnlyList<AportePrecio>>> Aviso;
            public bool Parada;
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<AportePrecio>>> alCambiar) { Aviso = alCambiar; return this; }
            public void Dispose() => Parada = true;
        }
    }
}
