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
    /// <summary>
    /// Historia 8.3: validación y slug de las declaraciones, mezcla con el lugar y con los aportes, adaptador de Firestore (en
    /// memoria) y servicio. Cada fila de la matriz de entrada y salida del spec tiene su prueba.
    /// </summary>
    public class PruebasDeclaraciones
    {
        static readonly DateTime Ahora = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

        static ConceptoDeclarado Fijo(string nombre = "Corte de pelo", int cent = 1200, string id = "") =>
            new ConceptoDeclarado { Id = id, Nombre = nombre, Unidad = "corte", Forma = FormaDeclarada.Fijo, ImporteCent = cent, Actualizado = Ahora };

        static ConceptoDeclarado Antigua(ConceptoDeclarado c) { c.Actualizado = Ahora.AddDays(-30); return c; }

        static VarianteDeclarada Horario(int desde, int hasta, int cent = 2400) =>
            new VarianteDeclarada { Tipo = TipoCondicion.Horario, DesdeMinutos = desde, HastaMinutos = hasta, ImporteCent = cent };

        static Lugar Peluqueria(params Concepto[] conceptos) =>
            new Lugar("pelu", "Peluquería Ana", "Peluquería", Plantilla.ServicioLocal, new Coordenada(36.78, -6.35), "Calle Ancha 10", false, conceptos);

        static Concepto DeLaWeb(string id, string nombre, int cent) =>
            new Concepto(id, "Peluquería", nombre, "corte", new FuentesPrecio(Plantilla.ServicioLocal,
                new PrecioWeb(ValorPrecio.Fijo(cent), "https://ejemplo.es/precios", Ahora.AddDays(-60))));

        static IReadOnlyList<ErrorDeclaracion> Errores(ConceptoDeclarado c, params string[] otros) =>
            ReglaDeclaracion.Validar(c, otros).Select(f => f.Error).ToList();

        // ---- Validación (matriz del spec)

        [Test] public void Valida_Fijo() => Assert.IsEmpty(ReglaDeclaracion.Validar(Fijo()));

        [Test] public void Rango_ValidoYPorPersona()
        {
            var c = Fijo("Menú del día"); c.Forma = FormaDeclarada.Rango; c.ImporteCent = 1500; c.MaxCent = 2500;
            Assert.IsEmpty(ReglaDeclaracion.Validar(c));
        }

        [Test] public void Consultar_NoNecesitaImporte()
        {
            var c = Fijo(); c.Forma = FormaDeclarada.Consultar; c.ImporteCent = 0;
            Assert.IsEmpty(ReglaDeclaracion.Validar(c));
        }

        [TestCase(0)] [TestCase(-5)]
        public void PrecioCeroONegativo_ErrorJuntoAlCampo(int cent) =>
            CollectionAssert.AreEqual(new[] { ErrorDeclaracion.ImporteCero }, Errores(Fijo(cent: cent)));

        [Test] public void PrecioEnorme_Error() =>
            CollectionAssert.AreEqual(new[] { ErrorDeclaracion.ImporteAlto }, Errores(Fijo(cent: ParametrosNegocio.AporteMaximoCent + 1)));

        [Test] public void RangoInvertido_Y_RangoIgual_Error()
        {
            var c = Fijo(); c.Forma = FormaDeclarada.Rango; c.ImporteCent = 2500; c.MaxCent = 1500;
            CollectionAssert.AreEqual(new[] { ErrorDeclaracion.RangoInvertido }, Errores(c));
            c.MaxCent = 2500; CollectionAssert.AreEqual(new[] { ErrorDeclaracion.RangoInvertido }, Errores(c));
        }

        [Test] public void Rango_ConMinimoYMaximoMalos_DaLosDosErroresALaVez()
        {
            var c = Fijo(); c.Forma = FormaDeclarada.Rango; c.ImporteCent = 0; c.MaxCent = 0;
            CollectionAssert.AreEquivalent(new[] { ErrorDeclaracion.ImporteCero, ErrorDeclaracion.MaximoCero }, Errores(c));
        }

        [Test] public void VariasCosasMal_SeDanTodasA_LaVez()
        {
            var c = Fijo("Me", 0); c.Variantes.Add(Horario(1320, 1320, 0));
            CollectionAssert.AreEquivalent(new[] { ErrorDeclaracion.NombreCorto, ErrorDeclaracion.ImporteCero, ErrorDeclaracion.HorasIguales, ErrorDeclaracion.ImporteCero }, Errores(c));
        }

        [Test] public void HorasIguales_ErrorEnLaVariante()
        {
            var c = Fijo(); c.Variantes.Add(Horario(22 * 60, 22 * 60));
            var f = ReglaDeclaracion.Validar(c);
            Assert.AreEqual(1, f.Count); Assert.AreEqual(ErrorDeclaracion.HorasIguales, f[0].Error); Assert.AreEqual(0, f[0].Variante);
        }

        [Test] public void FranjaNocturna_22a02_EsValidaYVigenteDeNocheYNoDeDia()
        {
            var v = Horario(22 * 60, 2 * 60);
            Assert.IsEmpty(ReglaDeclaracion.ValidarVariante(v));
            var condicion = ReglaDeclaracion.Condicion(v);
            Assert.IsTrue(condicion.SeCumple(new DateTime(2026, 12, 3, 23, 0, 0)));
            Assert.IsTrue(condicion.SeCumple(new DateTime(2026, 12, 4, 1, 0, 0)));
            Assert.IsFalse(condicion.SeCumple(new DateTime(2026, 12, 3, 12, 0, 0)));
        }

        [TestCase(-30)] [TestCase(1440)]
        public void HoraFueraDelDia_Error(int minutos) =>
            Assert.AreEqual(ErrorDeclaracion.HorasIguales, ReglaDeclaracion.ValidarVariante(Horario(minutos, 60))[0].Error);

        [Test] public void DiasVacios_Y_ClienteVacioOLargo_Error()
        {
            Assert.AreEqual(ErrorDeclaracion.SinDias, ReglaDeclaracion.ValidarVariante(new VarianteDeclarada { Tipo = TipoCondicion.Dia, ImporteCent = 100 })[0].Error);
            Assert.AreEqual(ErrorDeclaracion.SinTipoCliente, ReglaDeclaracion.ValidarVariante(new VarianteDeclarada { Tipo = TipoCondicion.TipoCliente, TipoCliente = "  ", ImporteCent = 100 })[0].Error);
            Assert.AreEqual(ErrorDeclaracion.TipoClienteLargo, ReglaDeclaracion.ValidarVariante(new VarianteDeclarada { Tipo = TipoCondicion.TipoCliente, TipoCliente = new string('a', 31), ImporteCent = 100 })[0].Error);
            Assert.IsEmpty(ReglaDeclaracion.ValidarVariante(new VarianteDeclarada { Tipo = TipoCondicion.TipoCliente, TipoCliente = "Jubilados", ImporteCent = 800 }));
        }

        [TestCase("Me", ErrorDeclaracion.NombreCorto)]
        [TestCase("   ", ErrorDeclaracion.NombreCorto)]
        [TestCase("!!!", ErrorDeclaracion.NombreCorto)]
        public void NombreCorto_Error(string nombre, ErrorDeclaracion esperado) =>
            CollectionAssert.AreEqual(new[] { esperado }, Errores(Fijo(nombre)));

        [Test] public void NombreLargo_Error() =>
            CollectionAssert.AreEqual(new[] { ErrorDeclaracion.NombreLargo }, Errores(Fijo(new string('a', 61))));

        [Test] public void NombreRepetido_SoloEnUnoNuevo()
        {
            CollectionAssert.AreEqual(new[] { ErrorDeclaracion.NombreRepetido }, Errores(Fijo("Corte de pelo"), "corte-de-pelo"));
            Assert.IsEmpty(Errores(Fijo("Corte de pelo", id: "corte-de-pelo"), "corte-de-pelo"), "Editar el propio concepto no lo repite.");
        }

        [Test] public void UnidadLarga_Y_TopeDeVariantes()
        {
            var c = Fijo(); c.Unidad = new string('u', 31);
            CollectionAssert.AreEqual(new[] { ErrorDeclaracion.UnidadLarga }, Errores(c));
            c.Unidad = "corte";
            for (int i = 0; i <= ParametrosNegocio.DeclaracionVariantesMaximo; i++) c.Variantes.Add(Horario(i * 30, i * 30 + 60));
            CollectionAssert.Contains(Errores(c), ErrorDeclaracion.DemasiadasVariantes);
        }

        // ---- Id (slug)

        [TestCase("Corte de pelo", "corte-de-pelo")]
        [TestCase("  Menú del día!  ", "menu-del-dia")]
        [TestCase("Niño & Niña", "nino-nina")]
        [TestCase("Tinte 2x1", "tinte-2x1")]
        [TestCase("!!!", "")]
        public void Slug_SinTildesNiSignos(string nombre, string esperado) => Assert.AreEqual(esperado, ReglaDeclaracion.IdConcepto(nombre));

        [Test] public void Slug_Como_Mucho60_YSinGuionAlFinal()
        {
            var id = ReglaDeclaracion.IdConcepto(string.Join(" ", Enumerable.Repeat("palabra", 20)));
            Assert.LessOrEqual(id.Length, 60); Assert.IsFalse(id.EndsWith("-"));
            StringAssert.IsMatch("^[a-z0-9-]{1,60}$", id);
        }

        [Test] public void IdVariante_UnicoDentroDelConcepto()
        {
            var c = Fijo(); var a = Horario(60, 120); var b = Horario(180, 240);
            c.Variantes.Add(a); c.Variantes.Add(b);
            ReglaDeclaracion.PonerIds(c);
            Assert.AreEqual("corte-de-pelo", c.Id); Assert.AreEqual("horario", a.Id); Assert.AreEqual("horario-2", b.Id);
            var cliente = new VarianteDeclarada { Tipo = TipoCondicion.TipoCliente, TipoCliente = "Jubilados", ImporteCent = 800 };
            Assert.AreEqual("cliente-jubilados", ReglaDeclaracion.IdVariante(c, cliente));
        }

        // ---- Mezcla con el lugar y cálculo

        [Test] public void ConceptoExistenteDeLaWeb_MismoId_ManaLoDeclarado()
        {
            var lugar = Peluqueria(DeLaWeb("corte-de-pelo", "Corte de pelo", 1000));
            var mezclado = ReglaDeclaracionesLugar.Mezclar(lugar, new[] { Fijo(id: "corte-de-pelo") });
            Assert.AreEqual(1, mezclado.Conceptos.Count);
            var precio = CalculadoraPrecio.Calcular(mezclado.Conceptos[0].Fuentes, Ahora);
            Assert.AreEqual(ValorPrecio.Fijo(1200), precio.Valor); Assert.AreEqual(TipoOrigen.Declarado, precio.Origen.Tipo);
            Assert.AreEqual("Peluquería", mezclado.Conceptos[0].Area, "Conserva lo de la web.");
        }

        [Test] public void ConceptoNuevo_AlFinal_ConSuNombreYUnidad()
        {
            var lugar = Peluqueria(DeLaWeb("corte-de-pelo", "Corte de pelo", 1000));
            var d = Fijo("Tinte", 3500, "tinte");
            var mezclado = ReglaDeclaracionesLugar.Mezclar(lugar, new[] { d });
            Assert.AreEqual(2, mezclado.Conceptos.Count);
            var nuevo = mezclado.Conceptos[1];
            Assert.AreEqual("tinte", nuevo.Id); Assert.AreEqual("Tinte", nuevo.Nombre); Assert.AreEqual("corte", nuevo.Unidad);
            Assert.AreEqual(ValorPrecio.Fijo(3500), CalculadoraPrecio.Calcular(nuevo.Fuentes, Ahora).Valor);
        }

        [Test] public void Rango_ConsultarYDesde_SeCalculan()
        {
            var rango = Fijo("Menú del día", id: "menu-del-dia"); rango.Forma = FormaDeclarada.Rango; rango.ImporteCent = 1500; rango.MaxCent = 2500;
            var consultar = Fijo("Peinado", id: "peinado"); consultar.Forma = FormaDeclarada.Consultar;
            var desde = Fijo("Tinte", id: "tinte"); desde.Forma = FormaDeclarada.Desde; desde.ImporteCent = 3000;
            var l = ReglaDeclaracionesLugar.Mezclar(Peluqueria(), new[] { rango, consultar, desde });
            Assert.AreEqual(ValorPrecio.Rango(1500, 2500), CalculadoraPrecio.Calcular(l.Conceptos[0].Fuentes, Ahora).Valor);
            var c = CalculadoraPrecio.Calcular(l.Conceptos[1].Fuentes, Ahora);
            Assert.IsTrue(c.EsConsultar); Assert.IsFalse(c.TienePrecio); Assert.AreEqual(TipoOrigen.Declarado, c.Origen.Tipo);
            Assert.AreEqual(ValorPrecio.Desde(3000), CalculadoraPrecio.Calcular(l.Conceptos[2].Fuentes, Ahora).Valor);
        }

        [Test] public void Variante_ConLuz_VigenteEnSuHorario()
        {
            var d = Fijo(id: "corte-de-pelo"); d.Variantes.Add(Horario(20 * 60, 0, 2400)); d.Variantes[0].Id = "horario";
            var l = ReglaDeclaracionesLugar.Mezclar(Peluqueria(DeLaWeb("corte-de-pelo", "Corte de pelo", 1000)), new[] { d });
            var variantes = l.Conceptos[0].Variantes;
            Assert.AreEqual(1, variantes.Count); Assert.AreEqual("corte-de-pelo@horario", variantes[0].Id);
            Assert.AreEqual(ValorPrecio.Fijo(2400), CalculadoraPrecio.Calcular(variantes[0].Fuentes, Ahora).Valor);
            Assert.AreSame(variantes[0], ReglaVariantes.Vigente(variantes, new DateTime(2026, 12, 3, 21, 0, 0)));
            Assert.IsNull(ReglaVariantes.Vigente(variantes, new DateTime(2026, 12, 3, 11, 0, 0)));
        }

        [Test] public void Variante_SobreVarianteExistente_SeSumaALaDeclaracion()
        {
            var existente = new Variante("corte-de-pelo@horario", CondicionVariante.Horario(TimeSpan.FromHours(20), TimeSpan.Zero),
                new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(2000), "https://ejemplo.es", Ahora.AddDays(-10))));
            var web = new Concepto("corte-de-pelo", "", "Corte de pelo", "corte", new FuentesPrecio(Plantilla.ServicioLocal), new[] { existente });
            var d = Fijo(id: "corte-de-pelo"); d.Variantes.Add(Horario(20 * 60, 0, 2400)); d.Variantes[0].Id = "horario";
            var l = ReglaDeclaracionesLugar.Mezclar(Peluqueria(web), new[] { d });
            Assert.AreEqual(1, l.Conceptos[0].Variantes.Count);
            Assert.AreEqual(ValorPrecio.Fijo(2400), CalculadoraPrecio.Calcular(l.Conceptos[0].Variantes[0].Fuentes, Ahora).Valor);
        }

        [Test] public void MandanLosClientes_ConTresAportesRecientes_SegunTresClientes()
        {
            var lugar = ReglaDeclaracionesLugar.Mezclar(Peluqueria(DeLaWeb("corte-de-pelo", "Corte de pelo", 1000)), new[] { Antigua(Fijo(id: "corte-de-pelo")) });
            var aportes = new[]
            {
                AportePrecio.Fijo("corte-de-pelo", 1300, Ahora.AddDays(-1)), AportePrecio.Fijo("corte-de-pelo", 1300, Ahora.AddDays(-2)),
                AportePrecio.Fijo("corte-de-pelo", 1400, Ahora.AddDays(-1)),
            };
            lugar = ReglaAportesLugar.Mezclar(lugar, aportes, null, "Gasto", "persona", Ahora);
            var precio = CalculadoraPrecio.Calcular(lugar.Conceptos[0].Fuentes, Ahora);
            Assert.AreEqual(TipoOrigen.Clientes, precio.Origen.Tipo); Assert.AreEqual(3, precio.Origen.NClientes);
        }

        [Test] public void DeclaracionDeUnConceptoNuevo_NoLaDuplicanLosAportes()
        {
            var lugar = ReglaDeclaracionesLugar.Mezclar(Peluqueria(), new[] { Antigua(Fijo("Tinte", 3500, "tinte")) });
            var sugeridos = new[] { new ConceptoSugerido("tinte", "Tinte", "servicio") };
            var aportes = Enumerable.Range(1, 3).Select(i => AportePrecio.Fijo("tinte", 3000, Ahora.AddDays(-i))).ToArray();
            var l = ReglaAportesLugar.Mezclar(lugar, aportes, sugeridos, "Gasto", "persona", Ahora);
            Assert.AreEqual(1, l.Conceptos.Count);
            Assert.AreEqual(TipoOrigen.Clientes, CalculadoraPrecio.Calcular(l.Conceptos[0].Fuentes, Ahora).Origen.Tipo);
        }

        [Test] public void LugarPublico_YDeclaracionInvalida_SeIgnoran()
        {
            var publico = new Lugar("parque", "Parque", "Parque", Plantilla.Ocio, default, publico: true);
            Assert.AreSame(publico, ReglaDeclaracionesLugar.Mezclar(publico, new[] { Fijo(id: "x") }));
            var lugar = Peluqueria();
            Assert.AreSame(lugar, ReglaDeclaracionesLugar.Mezclar(lugar, new[] { Fijo("Tinte", 0, "tinte") }));
            Assert.AreSame(lugar, ReglaDeclaracionesLugar.Mezclar(lugar, null));
        }

        [Test] public void FechaPosterior_GanaALaWeb_YLaDeclaracionConsultarNoDaImporte()
        {
            var fuentes = new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(1000), "https://e.es", Ahora.AddDays(-30)),
                new[] { Declaracion.AConsultar(Ahora.AddDays(-1)) });
            var p = CalculadoraPrecio.Calcular(fuentes, Ahora);
            Assert.IsTrue(p.EsConsultar); Assert.IsFalse(p.TienePrecio);
        }

        // ---- Adaptador (almacén en memoria)

        [Test] public async Task Adaptador_EscribeTodasLasClaves_YLasLeeIgual()
        {
            var almacen = new AlmacenEnMemoria(); var puerto = new DeclaracionesFirestore(almacen);
            var c = Fijo(id: "corte-de-pelo"); c.Area = "Peluquería";
            var v = Horario(22 * 60, 2 * 60, 2400); v.Id = "horario"; c.Variantes.Add(v);
            c.Variantes.Add(new VarianteDeclarada { Id = "dias", Tipo = TipoCondicion.Dia, Dias = { DayOfWeek.Monday, DayOfWeek.Sunday }, Forma = FormaDeclarada.Rango, ImporteCent = 700, MaxCent = 900 });
            c.Variantes.Add(new VarianteDeclarada { Id = "cliente-jubilados", Tipo = TipoCondicion.TipoCliente, TipoCliente = "Jubilados", Forma = FormaDeclarada.Consultar });
            Assert.IsTrue((await puerto.Guardar("pelu", c)).Ok);

            var escrito = (await almacen.Leer("lugares/pelu/declaraciones/corte-de-pelo")).Valor.Campos;
            CollectionAssert.AreEquivalent(new[] { "area", "nombre", "unidad", "forma", "importeCent", "minCent", "maxCent", "consultar", "variantes", "actualizado" }, escrito.Keys);
            Assert.AreEqual("fijo", escrito["forma"]); Assert.IsNull(escrito["minCent"]); Assert.AreEqual(false, escrito["consultar"]);

            ConceptoDeclarado leido = null;
            using (puerto.Escuchar("pelu", r => leido = r.Valor.Single())) { }
            Assert.AreEqual("corte-de-pelo", leido.Id); Assert.AreEqual(1200, leido.ImporteCent); Assert.AreEqual("Peluquería", leido.Area);
            Assert.AreEqual(3, leido.Variantes.Count);
            Assert.AreEqual(TipoCondicion.Horario, leido.Variantes[0].Tipo); Assert.AreEqual(22 * 60, leido.Variantes[0].DesdeMinutos); Assert.AreEqual(2 * 60, leido.Variantes[0].HastaMinutos);
            CollectionAssert.AreEquivalent(new[] { DayOfWeek.Monday, DayOfWeek.Sunday }, leido.Variantes[1].Dias);
            Assert.AreEqual(FormaDeclarada.Rango, leido.Variantes[1].Forma); Assert.AreEqual(900, leido.Variantes[1].MaxCent);
            Assert.AreEqual("Jubilados", leido.Variantes[2].TipoCliente); Assert.AreEqual(FormaDeclarada.Consultar, leido.Variantes[2].Forma);
        }

        [Test] public async Task Adaptador_CambiarDeFormaNoDejaClavesViejas()
        {
            var almacen = new AlmacenEnMemoria(); var puerto = new DeclaracionesFirestore(almacen);
            var c = Fijo(id: "menu"); c.Forma = FormaDeclarada.Rango; c.ImporteCent = 1500; c.MaxCent = 2500;
            await puerto.Guardar("pelu", c);
            c.Forma = FormaDeclarada.Fijo; c.ImporteCent = 1200; await puerto.Guardar("pelu", c);
            var campos = (await almacen.Leer("lugares/pelu/declaraciones/menu")).Valor.Campos;
            Assert.IsNull(campos["minCent"]); Assert.IsNull(campos["maxCent"]); Assert.AreEqual(1200L, campos["importeCent"]);
        }

        [Test] public async Task Adaptador_IgnoraIlegiblesYQueNoValen()
        {
            var almacen = new AlmacenEnMemoria(); var puerto = new DeclaracionesFirestore(almacen);
            await puerto.Guardar("pelu", Fijo(id: "bueno"));
            almacen.Poner("lugares/pelu/declaraciones/sin-forma", new Dictionary<string, object> { ["nombre"] = "Sin forma", ["actualizado"] = Ahora });
            almacen.Poner("lugares/pelu/declaraciones/cero", new Dictionary<string, object> { ["nombre"] = "Precio cero", ["forma"] = "fijo", ["importeCent"] = 0L, ["actualizado"] = Ahora });
            almacen.Poner("lugares/pelu/declaraciones/sin-fecha", new Dictionary<string, object> { ["nombre"] = "Sin fecha", ["forma"] = "fijo", ["importeCent"] = 100L });
            IReadOnlyList<ConceptoDeclarado> leidos = null;
            using (puerto.Escuchar("pelu", r => leidos = r.Valor)) { }
            CollectionAssert.AreEqual(new[] { "bueno" }, leidos.Select(x => x.Id));
        }

        [Test] public async Task Adaptador_RutasNoValidas_Fallan()
        {
            var almacen = new AlmacenEnMemoria(); var puerto = new DeclaracionesFirestore(almacen);
            Assert.IsFalse((await puerto.Guardar("a/b", Fijo(id: "x"))).Ok);
            Assert.IsFalse((await puerto.Guardar("pelu", Fijo(id: ""))).Ok);
            Assert.IsFalse((await puerto.Borrar("pelu", "a/b")).Ok);
            Resultado<IReadOnlyList<ConceptoDeclarado>> r = default; puerto.Escuchar("a/b", x => r = x);
            Assert.AreEqual(ErroresServidor.NoValido, r.Error);
        }

        // ---- Servicio

        sealed class PuertoFalso : IDeclaraciones
        {
            public readonly List<(string lugar, ConceptoDeclarado c)> Guardados = new List<(string, ConceptoDeclarado)>();
            public readonly List<(string lugar, string id)> Borrados = new List<(string, string)>();
            public readonly Dictionary<string, Action<Resultado<IReadOnlyList<ConceptoDeclarado>>>> Escuchas = new Dictionary<string, Action<Resultado<IReadOnlyList<ConceptoDeclarado>>>>();
            public int Altas, Bajas;
            public Func<Task<Resultado<bool>>> Responder = () => Task.FromResult(Resultado<bool>.Exito(true));
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<ConceptoDeclarado>>> alCambiar)
            { Altas++; Escuchas[lugarId] = alCambiar; return new Baja(this); }
            public Task<Resultado<bool>> Guardar(string lugarId, ConceptoDeclarado c) { Guardados.Add((lugarId, c)); return Responder(); }
            public Task<Resultado<bool>> Borrar(string lugarId, string conceptoId) { Borrados.Add((lugarId, conceptoId)); return Responder(); }
            sealed class Baja : IDisposable { readonly PuertoFalso p; public Baja(PuertoFalso p) { this.p = p; } public void Dispose() { p.Bajas++; } }
        }

        PuertoFalso puerto;
        ServicioDeclaraciones servicio;

        [SetUp] public void Preparar()
        {
            puerto = new PuertoFalso();
            servicio = new ServicioDeclaraciones(puerto, esperar: _ => Task.CompletedTask);
        }

        static IReadOnlyList<ConceptoDeclarado> Lista(params ConceptoDeclarado[] c) => c;

        [Test] public async Task Guardar_Valido_PoneElId_YEscribe()
        {
            var r = await servicio.Guardar("pelu", Fijo());
            Assert.AreEqual(EstadoGuardado.Guardada, r.Estado); Assert.AreEqual("corte-de-pelo", r.Id);
            Assert.AreEqual("corte-de-pelo", puerto.Guardados.Single().c.Id);
        }

        [Test] public async Task Guardar_Invalido_NoEscribe_YDaLosFallos()
        {
            var r = await servicio.Guardar("pelu", Fijo("Corte de pelo", 0));
            Assert.AreEqual(EstadoGuardado.Invalida, r.Estado); Assert.IsEmpty(puerto.Guardados);
            CollectionAssert.AreEqual(new[] { ErrorDeclaracion.ImporteCero }, r.Fallos.Select(f => f.Error));
        }

        [Test] public async Task Guardar_NombreRepetido_NoEscribe()
        {
            var r = await servicio.Guardar("pelu", Fijo(), otrosIds: new[] { "corte-de-pelo" });
            Assert.AreEqual(EstadoGuardado.Invalida, r.Estado); Assert.IsEmpty(puerto.Guardados);
        }

        [Test] public async Task Guardar_NoCambiaElConceptoDelLlamador()
        {
            var c = Fijo(); await servicio.Guardar("pelu", c);
            Assert.AreEqual("", c.Id, "El servicio trabaja con una copia.");
        }

        [Test] public async Task Renombrar_EscribeElNuevo_YBorraElViejo()
        {
            var r = await servicio.Guardar("pelu", Fijo("Corte caballero"), idAnterior: "corte-de-pelo");
            Assert.AreEqual("corte-caballero", r.Id);
            Assert.AreEqual("corte-de-pelo", puerto.Borrados.Single().id);
        }

        [Test] public async Task Renombrar_SiFallaElNuevo_NoBorraElViejo()
        {
            puerto.Responder = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            var r = await servicio.Guardar("pelu", Fijo("Corte caballero"), idAnterior: "corte-de-pelo");
            Assert.AreEqual(EstadoGuardado.Fallo, r.Estado); Assert.IsEmpty(puerto.Borrados);
        }

        [Test] public async Task SinConexion_QuedaEnCola_YSeVe()
        {
            var pendiente = new TaskCompletionSource<Resultado<bool>>();
            puerto.Responder = () => pendiente.Task;
            var r = await servicio.Guardar("pelu", Fijo());
            Assert.AreEqual(EstadoGuardado.EnCola, r.Estado); Assert.IsTrue(r.Ok);
        }

        [Test] public async Task SinPermiso_DaNoPermitido()
        {
            puerto.Responder = () => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
            Assert.AreEqual(EstadoGuardado.NoPermitido, (await servicio.Guardar("pelu", Fijo())).Estado);
            Assert.AreEqual(EstadoGuardado.NoPermitido, (await servicio.Borrar("pelu", "corte-de-pelo")).Estado);
        }

        [Test] public async Task Borrar_Y_RutasMalas()
        {
            Assert.AreEqual(EstadoGuardado.Guardada, (await servicio.Borrar("pelu", "tinte")).Estado);
            Assert.AreEqual("tinte", puerto.Borrados.Single().id);
            Assert.AreEqual(EstadoGuardado.Fallo, (await servicio.Borrar("a/b", "tinte")).Estado);
            Assert.AreEqual(EstadoGuardado.Fallo, (await servicio.Guardar("a/b", Fijo())).Estado);
        }

        [Test] public void Fijar_EscuchaLosLugares_Avisa_YOlvidaLosQueSalen()
        {
            var avisos = new List<string>(); servicio.Cambiado += avisos.Add;
            servicio.Fijar(new[] { "pelu", "bar" }, 0);
            Assert.AreEqual(2, puerto.Altas);
            puerto.Escuchas["pelu"](Resultado<IReadOnlyList<ConceptoDeclarado>>.Exito(Lista(Fijo(id: "corte-de-pelo"))));
            CollectionAssert.AreEqual(new[] { "pelu" }, avisos);
            Assert.AreEqual(1, servicio.De("pelu").Count);
            servicio.Fijar(new[] { "bar" }, 1);
            Assert.AreEqual(1, puerto.Bajas); Assert.IsEmpty(servicio.De("pelu"));
            CollectionAssert.AreEqual(new[] { "pelu", "pelu" }, avisos);
        }

        [Test] public void Fijar_Repetido_NoEscuchaDeNuevo()
        {
            servicio.Fijar(new[] { "pelu" }, 0); servicio.Fijar(new[] { "pelu" }, 0.5);
            Assert.AreEqual(1, puerto.Altas);
        }

        [Test] public void Fallo_DejaElLugarSinLoDeclarado_YReintentaPasadoElTiempo()
        {
            servicio.Fijar(new[] { "pelu" }, 0);
            puerto.Escuchas["pelu"](Resultado<IReadOnlyList<ConceptoDeclarado>>.Exito(Lista(Fijo(id: "corte-de-pelo"))));
            puerto.Escuchas["pelu"](Resultado<IReadOnlyList<ConceptoDeclarado>>.Fallo(ErroresServidor.SinConexion));
            Assert.IsEmpty(servicio.De("pelu"));
            servicio.Fijar(new[] { "pelu" }, 5); Assert.AreEqual(1, puerto.Altas, "Aún no toca reintentar.");
            servicio.Fijar(new[] { "pelu" }, ParametrosNegocio.AportesSegundosReintento + 1); Assert.AreEqual(2, puerto.Altas);
        }

        [Test] public void ConDeclaraciones_RehaceElLugar_Y_Parar_LoOlvida()
        {
            servicio.Fijar(new[] { "pelu" }, 0);
            puerto.Escuchas["pelu"](Resultado<IReadOnlyList<ConceptoDeclarado>>.Exito(Lista(Fijo("Tinte", 3500, "tinte"))));
            var lugar = Peluqueria();
            Assert.AreEqual(1, servicio.ConDeclaraciones(lugar).Conceptos.Count);
            servicio.Parar();
            Assert.AreSame(lugar, servicio.ConDeclaraciones(lugar)); Assert.AreEqual(1, puerto.Bajas);
        }

        [Test] public void ServicioAportesLugares_UsaLoDeclarado_Y_ReenviaSusCambios()
        {
            var lugares = new ServicioLugares(new RepositorioFalso(Peluqueria(DeLaWeb("corte-de-pelo", "Corte de pelo", 1000))));
            lugares.Cargar();
            var aportes = new ServicioAportesLugares(new AportesVacios(), lugares, declaraciones: servicio);
            var avisos = new List<string>(); aportes.Cambiado += avisos.Add;
            aportes.Actualizar("pelu", () => new string[0], 0);
            Assert.AreEqual(1, puerto.Altas, "La ficha abierta también se escucha para lo declarado.");
            puerto.Escuchas["pelu"](Resultado<IReadOnlyList<ConceptoDeclarado>>.Exito(Lista(Fijo(id: "corte-de-pelo"))));
            CollectionAssert.Contains(avisos, "pelu");
            var resumen = lugares.Resumen("pelu", Ahora);
            Assert.AreEqual(1200, resumen.Valor.PrecioAnunciado.Value.ImporteCent);
            aportes.Parar(); Assert.AreEqual(1, puerto.Bajas);
        }

        // ---- Revisión de la 8.3: «a consultar» con fecha, conceptos de la web, renombrar, cola, lectura, ids, públicos, permisos y claves

        static Lugar ConClientes(ConceptoDeclarado declarado)
        {
            var lugar = ReglaDeclaracionesLugar.Mezclar(Peluqueria(DeLaWeb("corte-de-pelo", "Corte de pelo", 1000)), new[] { declarado });
            var aportes = new[]
            {
                AportePrecio.Fijo("corte-de-pelo", 1300, Ahora.AddDays(-5)), AportePrecio.Fijo("corte-de-pelo", 1300, Ahora.AddDays(-6)),
                AportePrecio.Fijo("corte-de-pelo", 1400, Ahora.AddDays(-7)),
            };
            return ReglaAportesLugar.Mezclar(lugar, aportes, null, "Gasto", "persona", Ahora);
        }

        [Test] public void Consultar_DeclaradoDespuesDeLosAportes_Manda()
        {
            var c = Fijo(id: "corte-de-pelo"); c.Forma = FormaDeclarada.Consultar; c.Actualizado = Ahora.AddDays(-1);
            var precio = CalculadoraPrecio.Calcular(ConClientes(c).Conceptos[0].Fuentes, Ahora);
            Assert.AreEqual(TipoOrigen.Declarado, precio.Origen.Tipo); Assert.IsTrue(precio.EsConsultar);
            Assert.AreEqual(c.Actualizado, precio.Frescura.Value.UltimaConfirmacion);
        }

        [Test] public void Consultar_DeclaradoAntesDeLosAportes_MandanLosClientes()
        {
            var c = Fijo(id: "corte-de-pelo"); c.Forma = FormaDeclarada.Consultar; c.Actualizado = Ahora.AddDays(-30);
            var precio = CalculadoraPrecio.Calcular(ConClientes(c).Conceptos[0].Fuentes, Ahora);
            Assert.AreEqual(TipoOrigen.Clientes, precio.Origen.Tipo); Assert.AreEqual(3, precio.Origen.NClientes);
        }

        [Test] public void ConceptoDeLaWeb_NoValidaNombreNiUnidadHeredados()
        {
            var c = new ConceptoDeclarado { Id = "te", Area = new string('a', 80), Nombre = "Té", Unidad = new string('u', 50), ImporteCent = 150 };
            Assert.IsEmpty(ReglaDeclaracion.Validar(c, null, false));
            CollectionAssert.AreEquivalent(new[] { ErrorDeclaracion.NombreCorto, ErrorDeclaracion.UnidadLarga }, ReglaDeclaracion.Validar(c).Select(f => f.Error));
            c.ImporteCent = 0;
            CollectionAssert.AreEqual(new[] { ErrorDeclaracion.ImporteCero }, ReglaDeclaracion.Validar(c, null, false).Select(f => f.Error), "Lo que sí se edita sigue validándose.");
        }

        [Test] public async Task ConceptoDeLaWeb_Te_SeGuardaYSeLee_RecortandoLoHeredado()
        {
            var almacen = new AlmacenEnMemoria(); var puerto = new DeclaracionesFirestore(almacen);
            var s = new ServicioDeclaraciones(puerto, esperar: _ => Task.CompletedTask);
            var c = new ConceptoDeclarado { Id = "te", Area = new string('a', 80), Nombre = "Té", Unidad = new string('u', 50), ImporteCent = 150 };
            Assert.AreEqual(EstadoGuardado.Invalida, (await s.Guardar("pelu", c)).Estado, "Como concepto nuevo, el nombre corto sí se rechaza.");
            Assert.AreEqual(EstadoGuardado.Guardada, (await s.Guardar("pelu", c, nombreEditable: false)).Estado);
            var doc = almacen.Escrituras.Last().campos;
            Assert.AreEqual("Té", doc["nombre"]); Assert.AreEqual(60, ((string)doc["area"]).Length); Assert.AreEqual(30, ((string)doc["unidad"]).Length);
            IReadOnlyList<ConceptoDeclarado> leidos = null;
            using (puerto.Escuchar("pelu", r => leidos = r.Valor)) { }
            Assert.AreEqual("Té", leidos.Single().Nombre);
        }

        [Test] public void Mezclar_VarianteConElMismoIdYOtraCondicion_UsaLaDeclarada()
        {
            var web = new Variante("corte-de-pelo@horario", CondicionVariante.Horario(TimeSpan.FromHours(18), TimeSpan.FromHours(23)),
                new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(2000), "https://ejemplo.es", Ahora.AddDays(-10))));
            var concepto = new Concepto("corte-de-pelo", "", "Corte de pelo", "corte", new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(1000), "https://ejemplo.es", Ahora.AddDays(-10))), new[] { web });
            var c = Fijo(id: "corte-de-pelo"); c.Variantes.Add(Horario(22 * 60, 2 * 60, 2400));
            c.Variantes[0].Id = "horario";
            var mezclado = ReglaDeclaracionesLugar.Mezclar(Peluqueria(concepto), new[] { c }).Conceptos[0].Variantes.Single();
            Assert.IsTrue(mezclado.Condicion.SeCumple(new DateTime(2026, 12, 3, 23, 0, 0)), "Rige la franja declarada 22→02.");
            Assert.IsFalse(mezclado.Condicion.SeCumple(new DateTime(2026, 12, 3, 20, 30, 0)), "No la de la web 18→23.");
        }

        // Respuestas por turnos para el puerto falso: la primera, la segunda…
        static Func<Task<Resultado<bool>>> Turnos(params Task<Resultado<bool>>[] respuestas)
        {
            int n = 0; return () => respuestas[Math.Min(n++, respuestas.Length - 1)];
        }
        static Task<Resultado<bool>> Bien() => Task.FromResult(Resultado<bool>.Exito(true));
        static Task<Resultado<bool>> Mal() => Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));

        [Test] public async Task Renombrar_SiFallaElBorrado_SeReintentaUnaVez_YSeAvisa()
        {
            puerto.Responder = Turnos(Bien(), Mal(), Mal());
            var r = await servicio.Guardar("pelu", Fijo("Corte caballero"), idAnterior: "corte-de-pelo");
            Assert.AreEqual(EstadoGuardado.Guardada, r.Estado); Assert.IsTrue(r.ViejoSinBorrar);
            Assert.AreEqual(2, puerto.Borrados.Count, "Un reintento.");
        }

        [Test] public async Task Renombrar_SiElReintentoDelBorradoSale_NoHayAviso()
        {
            puerto.Responder = Turnos(Bien(), Mal(), Bien());
            var r = await servicio.Guardar("pelu", Fijo("Corte caballero"), idAnterior: "corte-de-pelo");
            Assert.IsFalse(r.ViejoSinBorrar); Assert.AreEqual(2, puerto.Borrados.Count);
        }

        [Test] public async Task Renombrar_EnCola_BorraElViejoCuandoElServidorConfirma()
        {
            var pendiente = new TaskCompletionSource<Resultado<bool>>();
            puerto.Responder = Turnos(pendiente.Task, Bien());
            var rechazos = new List<string>(); servicio.Rechazada += rechazos.Add;
            var r = await servicio.Guardar("pelu", Fijo("Corte caballero"), idAnterior: "corte-de-pelo");
            Assert.AreEqual(EstadoGuardado.EnCola, r.Estado); Assert.IsEmpty(puerto.Borrados);
            pendiente.SetResult(Resultado<bool>.Exito(true)); await Task.Yield();
            Assert.AreEqual("corte-de-pelo", puerto.Borrados.Single().id); Assert.IsEmpty(rechazos);
        }

        [Test] public async Task Renombrar_EnCola_SiFallaElBorradoPosterior_Avisa()
        {
            var pendiente = new TaskCompletionSource<Resultado<bool>>();
            puerto.Responder = Turnos(pendiente.Task, Mal());
            var rechazos = new List<string>(); servicio.Rechazada += rechazos.Add;
            await servicio.Guardar("pelu", Fijo("Corte caballero"), idAnterior: "corte-de-pelo");
            pendiente.SetResult(Resultado<bool>.Exito(true)); await Task.Yield();
            Assert.AreEqual(1, rechazos.Count);
        }

        [Test] public async Task EnCola_RechazadaDespues_LanzaRechazada_YNoBorra()
        {
            var pendiente = new TaskCompletionSource<Resultado<bool>>();
            puerto.Responder = () => pendiente.Task;
            var rechazos = new List<string>(); servicio.Rechazada += rechazos.Add;
            var r = await servicio.Guardar("pelu", Fijo("Corte caballero"), idAnterior: "corte-de-pelo");
            Assert.AreEqual(EstadoGuardado.EnCola, r.Estado); Assert.IsEmpty(rechazos);
            pendiente.SetResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso)); await Task.Yield();
            CollectionAssert.AreEqual(new[] { ErroresServidor.SinPermiso }, rechazos); Assert.IsEmpty(puerto.Borrados);
        }

        [Test] public async Task Borrar_EnCola_RechazadoDespues_LanzaRechazada()
        {
            var pendiente = new TaskCompletionSource<Resultado<bool>>();
            puerto.Responder = () => pendiente.Task;
            var rechazos = new List<string>(); servicio.Rechazada += rechazos.Add;
            Assert.AreEqual(EstadoGuardado.EnCola, (await servicio.Borrar("pelu", "tinte")).Estado);
            pendiente.SetResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido)); await Task.Yield();
            Assert.AreEqual(1, rechazos.Count);
        }

        [Test] public void Lectura_Estados_Cargando_Cargada_Fallida_Reintentar()
        {
            var cambios = new List<string>(); servicio.EstadoCambiado += cambios.Add;
            Assert.AreEqual(EstadoLectura.NoEscuchada, servicio.Estado("pelu"));
            servicio.Fijar(new[] { "pelu" }, 0);
            Assert.AreEqual(EstadoLectura.Cargando, servicio.Estado("pelu"), "Escuchado pero sin respuesta: aún no se sabe qué hay.");
            puerto.Escuchas["pelu"](Resultado<IReadOnlyList<ConceptoDeclarado>>.Exito(Lista()));
            Assert.AreEqual(EstadoLectura.Cargada, servicio.Estado("pelu"), "Cargada y vacía: de verdad no hay nada.");
            puerto.Escuchas["pelu"](Resultado<IReadOnlyList<ConceptoDeclarado>>.Fallo(ErroresServidor.SinConexion));
            Assert.AreEqual(EstadoLectura.Fallida, servicio.Estado("pelu"));
            servicio.Reintentar("pelu");
            Assert.AreEqual(2, puerto.Altas); Assert.AreEqual(EstadoLectura.Cargando, servicio.Estado("pelu"));
            Assert.GreaterOrEqual(cambios.Count, 3);
            servicio.Reintentar("pelu"); Assert.AreEqual(2, puerto.Altas, "Si no falló, no se vuelve a escuchar.");
        }

        [Test] public void Retener_EscuchaYMantieneElLugarAunqueLaFichaNoLoPida()
        {
            servicio.Retener("pelu"); Assert.AreEqual(1, puerto.Altas);
            servicio.Fijar(new[] { "bar" }, 0);
            Assert.AreNotEqual(EstadoLectura.NoEscuchada, servicio.Estado("pelu"));
            servicio.Retener(null); servicio.Fijar(new[] { "bar" }, 1);
            Assert.AreEqual(EstadoLectura.NoEscuchada, servicio.Estado("pelu"));
        }

        sealed class RepositorioVarios : IRepositorioLugares
        {
            readonly Lugar[] lugares;
            public RepositorioVarios(params Lugar[] lugares) { this.lugares = lugares; }
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(lugares);
        }

        [Test] public void ServicioAportesLugares_NoEscuchaDeclaracionesDeLugaresPublicos()
        {
            var parque = new Lugar("parque", "Parque", "Parque", Plantilla.Ocio, default, publico: true);
            var lugares = new ServicioLugares(new RepositorioVarios(Peluqueria(), parque)); lugares.Cargar();
            var aportes = new ServicioAportesLugares(new AportesVacios(), lugares, declaraciones: servicio);
            aportes.Actualizar("parque", () => new[] { "pelu" }, 0);
            CollectionAssert.AreEqual(new[] { "pelu" }, puerto.Escuchas.Keys.ToList(), "El parque no tiene declaraciones: no se escucha.");
        }

        sealed class Prefs : IPreferencias
        {
            public string Leer(string clave) => null;
            public void Guardar(string clave, string valor) { }
            public void Borrar(string clave) { }
        }

        [TestCase("cliente")] [TestCase("sinSesion")] [TestCase("borrando")]
        public async Task Puede_ConCuentasReales_ClienteSinSesionOBorrando_NoLlegaAlPuerto(string caso)
        {
            var almacen = new AlmacenEnMemoria(); var auth = new CuentasFalsas();
            var cuentas = new ServicioCuentas(auth, null, new Prefs(), Task.Delay, almacen);
            var s = new ServicioDeclaraciones(puerto, cuentas, _ => Task.CompletedTask);
            Task borrado = null; var confirmar = new TaskCompletionSource<Resultado<bool>>();
            if (caso != "sinSesion")
            {
                almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = caso == "cliente" ? "cliente" : "negocio" });
                auth.Poner(CuentasFalsas.Ana);
            }
            if (caso == "borrando") { auth.ResponderConfirmar = (_, __) => confirmar.Task; borrado = cuentas.BorrarCuenta("clave"); }
            Assert.IsFalse(s.Puede);
            Assert.AreEqual(EstadoGuardado.NoPermitido, (await s.Guardar("pelu", Fijo())).Estado);
            Assert.AreEqual(EstadoGuardado.NoPermitido, (await s.Borrar("pelu", "corte-de-pelo")).Estado);
            Assert.IsEmpty(puerto.Guardados); Assert.IsEmpty(puerto.Borrados);
            if (borrado != null) { confirmar.SetResult(Resultado<bool>.Fallo(ErroresCuenta.Cancelado)); await borrado; }
        }

        [Test] public void Puede_ConUnNegocioConSesion()
        {
            var almacen = new AlmacenEnMemoria(); var auth = new CuentasFalsas();
            var cuentas = new ServicioCuentas(auth, null, new Prefs(), Task.Delay, almacen);
            var s = new ServicioDeclaraciones(puerto, cuentas, _ => Task.CompletedTask);
            almacen.Poner("usuarios/falsa", new Dictionary<string, object> { ["tipo"] = "negocio" }); auth.Poner(CuentasFalsas.Ana);
            Assert.IsTrue(s.Puede);
        }

        [Test] public async Task Adaptador_EscribeExactamenteLasClavesYTiposDeLasReglas()
        {
            var almacen = new AlmacenEnMemoria(); var s = new DeclaracionesFirestore(almacen);
            var c = Fijo(id: "corte-de-pelo"); c.Area = "Servicios"; c.Unidad = "corte";
            var horario = Horario(22 * 60, 2 * 60, 2400); horario.Id = "horario";
            var dias = new VarianteDeclarada { Id = "dias", Tipo = TipoCondicion.Dia, Dias = new List<DayOfWeek> { DayOfWeek.Sunday, DayOfWeek.Monday }, Forma = FormaDeclarada.Rango, ImporteCent = 1000, MaxCent = 2000 };
            var cliente = new VarianteDeclarada { Id = "cliente-jubilados", Tipo = TipoCondicion.TipoCliente, TipoCliente = "Jubilados", Forma = FormaDeclarada.Consultar };
            c.Variantes.AddRange(new[] { horario, dias, cliente });
            Assert.IsTrue((await s.Guardar("pelu", c)).Ok);
            var d = almacen.Escrituras.Last().campos;
            CollectionAssert.AreEquivalent(new[] { "area", "nombre", "unidad", "forma", "importeCent", "minCent", "maxCent", "consultar", "variantes", "actualizado" }, d.Keys);
            Assert.AreEqual(1200, d["importeCent"]); Assert.IsInstanceOf<int>(d["importeCent"]); Assert.IsNull(d["minCent"]); Assert.IsNull(d["maxCent"]);
            Assert.AreEqual(false, d["consultar"]); Assert.IsInstanceOf<HoraServidor>(d["actualizado"]);
            var variantes = ((List<object>)d["variantes"]).Cast<Dictionary<string, object>>().ToList();
            Assert.AreEqual(3, variantes.Count);
            foreach (var v in variantes)
            {
                CollectionAssert.AreEquivalent(new[] { "id", "condicion", "forma", "importeCent", "minCent", "maxCent" }, v.Keys, "Seis claves, sin «consultar».");
                Assert.IsInstanceOf<string>(v["id"]);
                foreach (var clave in new[] { "importeCent", "minCent", "maxCent" }) Assert.IsTrue(v[clave] == null || v[clave] is int, clave + " entero o null");
                var cond = (Dictionary<string, object>)v["condicion"];
                CollectionAssert.AreEquivalent(new[] { "tipo", "desde", "hasta", "dias", "tipoCliente" }, cond.Keys, "Cinco claves en la condición.");
                Assert.IsInstanceOf<List<object>>(cond["dias"]); Assert.IsInstanceOf<string>(cond["tipoCliente"]);
                Assert.IsTrue(cond["desde"] == null || cond["desde"] is int); Assert.IsTrue(cond["hasta"] == null || cond["hasta"] is int);
            }
            var h = (Dictionary<string, object>)variantes[0]["condicion"];
            Assert.AreEqual("horario", h["tipo"]); Assert.AreEqual(1320, h["desde"]); Assert.AreEqual(120, h["hasta"]); Assert.IsEmpty((List<object>)h["dias"]);
            var dd = (Dictionary<string, object>)variantes[1]["condicion"];
            Assert.AreEqual("dia", dd["tipo"]); CollectionAssert.AreEquivalent(new object[] { 7, 1 }, (List<object>)dd["dias"]); Assert.IsNull(dd["desde"]);
            Assert.AreEqual("rango", variantes[1]["forma"]); Assert.AreEqual(1000, variantes[1]["minCent"]); Assert.AreEqual(2000, variantes[1]["maxCent"]); Assert.IsNull(variantes[1]["importeCent"]);
            var cc = (Dictionary<string, object>)variantes[2]["condicion"];
            Assert.AreEqual("cliente", cc["tipo"]); Assert.AreEqual("Jubilados", cc["tipoCliente"]); Assert.AreEqual("consultar", variantes[2]["forma"]);
        }

        sealed class RepositorioFalso : IRepositorioLugares
        {
            readonly Lugar lugar;
            public RepositorioFalso(Lugar lugar) { this.lugar = lugar; }
            public Resultado<IReadOnlyList<Lugar>> Cargar() => Resultado<IReadOnlyList<Lugar>>.Exito(new[] { lugar });
        }

        sealed class AportesVacios : IAportesPublicos
        {
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<AportePrecio>>> alCambiar)
            { alCambiar(Resultado<IReadOnlyList<AportePrecio>>.Exito(new AportePrecio[0])); return null; }
        }
    }
}
