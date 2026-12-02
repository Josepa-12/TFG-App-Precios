using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 7.2: precios en revisión. La regla pura (matriz del spec y decisiones), la lectura de los avisos públicos, el
    /// servicio con falsos y el flujo de la pregunta de llegada. La ficha y la pregunta pintadas, en PruebasRevisionEnPanel.
    /// </summary>
    public class PruebasRevision
    {
        static readonly DateTime Ahora = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        const string IdLugar = "clinica-areas", Sesion = "sesion";

        static Aviso Av(string concepto, double peso, double diasAtras, TipoAviso tipo = TipoAviso.PrecioCambiado) =>
            new Aviso(IdLugar, concepto, tipo, peso, Ahora.AddDays(-diasAtras));
        static Aviso Cierre(double peso, double diasAtras) => Av(Aviso.TodoElNegocio, peso, diasAtras, TipoAviso.Cerrado);
        static AportePrecio Ap(string concepto, double diasAtras) => AportePrecio.Fijo(concepto, 4000, Ahora.AddDays(-diasAtras));
        static Revision Calc(IEnumerable<Aviso> avisos, params AportePrecio[] aportes) => ReglaRevision.Calcular(avisos, aportes, Ahora);

        // ── Matriz del spec ──

        [Test] public void DosAvisosX1_NoEnRevision() =>
            Assert.False(Calc(new[] { Av(Sesion, 1, 3), Av(Sesion, 1, 2) }, Ap(Sesion, 10)).EnRevision(Sesion));

        [Test] public void TresAvisosX1_EnRevision() =>
            Assert.True(Calc(new[] { Av(Sesion, 1, 3), Av(Sesion, 1, 2), Av(Sesion, 1, 1) }, Ap(Sesion, 10)).EnRevision(Sesion));

        [Test] public void DosAvisosFiables_Suman3_EnRevision() =>
            Assert.True(Calc(new[] { Av(Sesion, 1.5, 3), Av(Sesion, 1.5, 2) }, Ap(Sesion, 10)).EnRevision(Sesion));

        [Test] public void AvisosAnterioresAlUltimoAporte_NoCuentan() =>
            Assert.False(Calc(new[] { Av(Sesion, 1, 5), Av(Sesion, 1, 4), Av(Sesion, 1, 3) }, Ap(Sesion, 1)).EnRevision(Sesion));

        [Test] public void DosAvisosDeCierreDeExpertas_TodosEnRevision_YPosibleCierre()
        {
            var r = Calc(new[] { Cierre(2, 3), Cierre(2, 2) }, Ap(Sesion, 10));
            Assert.True(r.PosibleCierre);
            Assert.True(r.EnRevision(Sesion)); Assert.True(r.EnRevision("otro")); Assert.True(r.EnRevision("otro@variante"));
        }

        [Test] public void UnAvisoDeCierreDeExperta_NoBasta() => Assert.False(Calc(new[] { Cierre(2, 1) }).PosibleCierre);

        [Test] public void SinAportes_TresAvisosEnSeisMeses_EnRevision() =>
            Assert.True(Calc(new[] { Av(Sesion, 1, 150), Av(Sesion, 1, 100), Av(Sesion, 1, 5) }).EnRevision(Sesion));

        [Test] public void SinAportes_UnAvisoDeHaceMasDeSeisMeses_NoCuenta() =>
            Assert.False(Calc(new[] { Av(Sesion, 1, 400), Av(Sesion, 1, 100), Av(Sesion, 1, 5) }).EnRevision(Sesion));

        [Test] public void OfertaCaducada_NoAfectaALosPrecios()
        {
            var r = Calc(new[] { Av(Sesion, 2, 3, TipoAviso.OfertaCaducada), Av(Sesion, 2, 2, TipoAviso.OfertaCaducada),
                Av(Sesion, 2, 1, TipoAviso.OfertaCaducada) });
            Assert.False(r.HayAlgo); Assert.False(r.EnRevision(Sesion)); Assert.False(r.PosibleCierre);
        }

        [Test] public void AporteNuevoDespuesDeLosAvisos_CierraLaRevision()
        {
            var avisos = new[] { Av(Sesion, 1, 3), Av(Sesion, 1, 2), Av(Sesion, 1, 1) };
            Assert.True(Calc(avisos, Ap(Sesion, 10)).EnRevision(Sesion));
            Assert.False(Calc(avisos, Ap(Sesion, 10), AportePrecio.Fijo(Sesion, 4000, Ahora)).EnRevision(Sesion), "Tras confirmar.");
        }

        // ── Decisiones 1-4 ──

        [Test] public void Cierre_SeCompara_ConElUltimoAporteDeCualquierConcepto()
        {
            var avisos = new[] { Cierre(2, 3), Cierre(2, 2) };
            Assert.True(Calc(avisos, Ap("otro", 10), Ap(Sesion, 10)).PosibleCierre);
            Assert.False(Calc(avisos, Ap("otro", 1)).PosibleCierre, "Un aporte de otro concepto, posterior, desmiente el cierre.");
        }

        [Test] public void AvisoDeConcepto_SeCompara_ConElUltimoAporteDeESE_Concepto()
        {
            var avisos = new[] { Av(Sesion, 1, 3), Av(Sesion, 1, 2), Av(Sesion, 1, 1) };
            Assert.True(Calc(avisos, Ap("otro", 0.5)).EnRevision(Sesion), "Un aporte de otro concepto no cierra este.");
            Assert.False(Calc(avisos, Ap(Sesion, 0.5)).EnRevision(Sesion));
        }

        [Test] public void IdExacto_UnaVarianteNoMarcaAlConcepto_NiAlReves()
        {
            var r = Calc(new[] { Av("sesion@bono", 1, 3), Av("sesion@bono", 1, 2), Av("sesion@bono", 1, 1) });
            Assert.True(r.EnRevision("sesion@bono")); Assert.False(r.EnRevision(Sesion));
            r = Calc(new[] { Av(Sesion, 1, 3), Av(Sesion, 1, 2), Av(Sesion, 1, 1) });
            Assert.True(r.EnRevision(Sesion)); Assert.False(r.EnRevision("sesion@bono"));
        }

        [Test] public void NoSeOfrece_CuentaComoPrecioCambiado()
        {
            var r = Calc(new[] { Av(Sesion, 1, 3, TipoAviso.NoSeOfrece), Av(Sesion, 1, 2), Av(Sesion, 1, 1, TipoAviso.NoSeOfrece) });
            Assert.True(r.EnRevision(Sesion));
        }

        [Test] public void LosAvisosDeCierre_NoSumanALosDelConcepto()
        {
            var r = Calc(new[] { Av(Sesion, 1, 3), Av(Sesion, 1, 2), Cierre(1, 1) });
            Assert.False(r.EnRevision(Sesion)); Assert.False(r.PosibleCierre);
        }

        [Test] public void AvisoConLaMismaHoraQueElAporte_NoCuenta() =>
            Assert.False(Calc(new[] { Av(Sesion, 2, 2), Av(Sesion, 2, 2) }, Ap(Sesion, 2)).HayAlgo);

        [Test] public void FechasDelFuturo_SeLimitanAAhora()
        {
            // Un aviso y un aporte «de mañana» (reloj desfasado) valen «ahora»
            var futuro = Ahora.AddDays(1);
            var aviso = new Aviso(IdLugar, Sesion, TipoAviso.PrecioCambiado, 2, futuro);
            var aviso2 = new Aviso(IdLugar, Sesion, TipoAviso.PrecioCambiado, 1, futuro);
            Assert.True(Calc(new[] { aviso, aviso2 }, Ap(Sesion, 1)).EnRevision(Sesion), "Cuenta como ahora y es posterior.");
            Assert.False(Calc(new[] { aviso, aviso2 }, AportePrecio.Fijo(Sesion, 4000, futuro)).EnRevision(Sesion), "Las dos como ahora: igual de nuevos.");
        }

        [Test] public void FechasEnHoraLocal_SeComparanEnUtc()
        {
            var local = Ahora.AddDays(-2).ToLocalTime();
            Assert.AreEqual(DateTimeKind.Local, local.Kind);
            var avisos = new[] { Av(Sesion, 1, 3), Av(Sesion, 1, 2.5), Av(Sesion, 1, 2.2) };
            Assert.False(Calc(avisos, AportePrecio.Fijo(Sesion, 4000, local)).EnRevision(Sesion), "El aporte (hace 2 días) es posterior a los tres.");
        }

        [Test] public void AporteNoValido_NoCuentaComoUltimo() =>
            Assert.True(Calc(new[] { Av(Sesion, 1, 3), Av(Sesion, 1, 2), Av(Sesion, 1, 1) }, AportePrecio.Fijo(Sesion, 0, Ahora)).EnRevision(Sesion));

        [Test] public void SinAvisosONulos_NadaEnRevision()
        {
            Assert.AreSame(Revision.Ninguna, ReglaRevision.Calcular(null, null, Ahora));
            Assert.False(ReglaRevision.Calcular(new Aviso[0], null, Ahora).HayAlgo);
            Assert.False(ReglaRevision.Calcular(new Aviso[] { null }, new AportePrecio[] { null }, Ahora).HayAlgo);
            Assert.False(Revision.Ninguna.EnRevision(null));
        }

        [Test] public void NuncaSeGuarda_PrecioMostradoLoMarcaEnUnaCopia()
        {
            var p = CalculadoraPrecio.Calcular(new FuentesPrecio(default, new PrecioWeb(ValorPrecio.Fijo(4000), "https://x", Ahora)), Ahora);
            Assert.False(p.EnRevision); Assert.False(p.PosibleCierre);
            var c = p.ConRevision(true, false);
            Assert.True(c.EnRevision); Assert.False(c.PosibleCierre); Assert.False(p.EnRevision, "El original no cambia.");
            Assert.AreEqual(p.Valor, c.Valor); Assert.AreEqual(p.Frescura, c.Frescura);
            var cierre = p.ConRevision(false, true);
            Assert.True(cierre.EnRevision, "El cierre implica revisión."); Assert.True(cierre.PosibleCierre);
        }

        // ── Lectura de avisos públicos ──

        static Dictionary<string, object> Doc(string concepto = Sesion, string tipo = "precio_cambiado", object peso = null, object creado = null) =>
            new Dictionary<string, object>
            {
                ["lugarId"] = IdLugar, ["conceptoId"] = concepto, ["tipo"] = tipo, ["peso"] = peso ?? 1.5, ["creado"] = creado ?? Ahora.AddDays(-1),
            };

        const string IdAviso = "abcdefghij0123456789";

        [Test] public void Lector_LeeElAvisoConElIdDelDocumento()
        {
            var a = AvisosPublicosAlmacen.Aviso(IdLugar, IdAviso, Doc(peso: 1.5));
            Assert.NotNull(a);
            Assert.AreEqual(IdAviso, a.Id); Assert.AreEqual(Sesion, a.ConceptoId);
            Assert.AreEqual(TipoAviso.PrecioCambiado, a.Tipo); Assert.AreEqual(1.5, a.Peso);
            Assert.AreEqual(Ahora.AddDays(-1), a.Creado);
        }

        [Test] public void Lector_AceptaPesoEntero_YCierre()
        {
            Assert.AreEqual(2, AvisosPublicosAlmacen.Aviso(IdLugar, IdAviso, Doc(peso: 2L)).Peso);
            var c = AvisosPublicosAlmacen.Aviso(IdLugar, IdAviso, Doc("*", "cerrado", 1));
            Assert.True(c.EsDelNegocio); Assert.AreEqual(TipoAviso.Cerrado, c.Tipo);
        }

        [TestCase("peso", 4.0)] [TestCase("peso", "x")] [TestCase("tipo", "raro")] [TestCase("creado", null)] [TestCase("conceptoId", "a/b")]
        [TestCase("lugarId", "otro")]
        public void Lector_IgnoraLosIlegibles(string campo, object valor)
        {
            var d = Doc(); d[campo] = valor;
            Assert.IsNull(AvisosPublicosAlmacen.Aviso(IdLugar, IdAviso, d));
        }

        [Test] public void Lector_IgnoraIdMalFormado_Y_CierreConOtroMotivo()
        {
            Assert.IsNull(AvisosPublicosAlmacen.Aviso(IdLugar, "corto", Doc()));
            Assert.IsNull(AvisosPublicosAlmacen.Aviso(IdLugar, IdAviso, Doc("*", "precio_cambiado")));
        }

        // ── Servicio con el almacén en memoria ──

        sealed class AvisosFalsos : IAvisosPublicos
        {
            public readonly List<Action<Resultado<IReadOnlyList<Aviso>>>> Escuchas = new List<Action<Resultado<IReadOnlyList<Aviso>>>>();
            public readonly List<string> Lugares = new List<string>();
            public int Liberadas;
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<Aviso>>> alCambiar)
            {
                Lugares.Add(lugarId); Escuchas.Add(alCambiar);
                return new Libera(this);
            }
            sealed class Libera : IDisposable { readonly AvisosFalsos o; public Libera(AvisosFalsos o) { this.o = o; } public void Dispose() => o.Liberadas++; }
        }

        sealed class AvisosFalsosQueLanza : IAvisosPublicos
        {
            public IDisposable Escuchar(string lugarId, Action<Resultado<IReadOnlyList<Aviso>>> alCambiar) => throw new InvalidOperationException();
        }

        AlmacenEnMemoria almacen;
        int siguiente;

        [SetUp] public void Preparar() { almacen = new AlmacenEnMemoria(); siguiente = 0; }

        void PonerAviso(string lugar, string concepto, double peso, double diasAtras, string tipo = "precio_cambiado") =>
            almacen.Poner(AvisosPublicosAlmacen.Coleccion(lugar) + "/" + (siguiente++).ToString("D20"), new Dictionary<string, object>
            {
                ["lugarId"] = lugar, ["conceptoId"] = concepto, ["tipo"] = tipo, ["peso"] = peso, ["creado"] = Ahora.AddDays(-diasAtras),
            });

        static ServicioRevision Servicio(IAvisosPublicos puerto, Func<string, IReadOnlyList<AportePrecio>> aportes = null) =>
            new ServicioRevision(puerto, aportes, () => Ahora);

        [Test] public void Servicio_EscuchaFichaYPregunta_YCalculaLaRevision()
        {
            var aportes = new List<AportePrecio> { Ap(Sesion, 20) };
            var s = Servicio(new AvisosPublicosAlmacen(almacen), _ => aportes);
            var cambiados = new List<string>(); s.Cambiado += cambiados.Add;
            s.Actualizar(IdLugar, "otro-lugar", 0);
            CollectionAssert.AreEqual(new[] { IdLugar, "otro-lugar" }, s.Escuchados);
            Assert.False(s.De(IdLugar).HayAlgo);
            for (int i = 0; i < 3; i++) PonerAviso(IdLugar, Sesion, 1, 3 - i);
            Assert.True(s.De(IdLugar).EnRevision(Sesion));
            Assert.False(s.De("otro-lugar").HayAlgo);
            Assert.AreEqual(3, s.AvisosDe(IdLugar).Count);
            CollectionAssert.Contains(cambiados, IdLugar);
            // Un aporte posterior (los aportes los da otro servicio) cierra la revisión sin tocar los avisos
            aportes.Add(AportePrecio.Fijo(Sesion, 4000, Ahora));
            Assert.False(s.De(IdLugar).EnRevision(Sesion));
        }

        [Test] public void Servicio_NoEscuchaLosMarcadores_SoloFichaYPregunta()
        {
            var falso = new AvisosFalsos();
            var s = Servicio(falso);
            s.Actualizar(null, null, 0);
            Assert.AreEqual(0, falso.Lugares.Count);
            s.Actualizar("a", null, 1); s.Actualizar("a", null, 2); s.Actualizar("a", "b", 3);
            CollectionAssert.AreEqual(new[] { "a", "b" }, falso.Lugares, "Una escucha por lugar, aunque se llame cada fotograma.");
        }

        [Test] public void Servicio_AlSalirElLugar_DejaDeEscucharYOlvida()
        {
            var s = Servicio(new AvisosPublicosAlmacen(almacen));
            for (int i = 0; i < 3; i++) PonerAviso(IdLugar, Sesion, 1, 1);
            s.Actualizar(IdLugar, null, 0);
            Assert.True(s.De(IdLugar).EnRevision(Sesion));
            var cambiados = new List<string>(); s.Cambiado += cambiados.Add;
            s.Actualizar("otro", null, 1);
            Assert.False(s.De(IdLugar).HayAlgo); Assert.AreEqual(0, s.AvisosDe(IdLugar).Count);
            CollectionAssert.Contains(cambiados, IdLugar);
            PonerAviso(IdLugar, Sesion, 1, 1); // ya no se escucha
            Assert.AreEqual(0, s.AvisosDe(IdLugar).Count);
        }

        [Test] public void Servicio_Fallo_SinRevision_YReintentoPasadoElTiempo()
        {
            var falso = new AvisosFalsos();
            var s = Servicio(falso);
            s.Actualizar(IdLugar, null, 0);
            falso.Escuchas[0](Resultado<IReadOnlyList<Aviso>>.Exito(new[] { Av(Sesion, 1, 1), Av(Sesion, 1, 1), Av(Sesion, 1, 1) }));
            Assert.True(s.De(IdLugar).EnRevision(Sesion));
            falso.Escuchas[0](Resultado<IReadOnlyList<Aviso>>.Fallo(ErroresServidor.SinConexion));
            Assert.False(s.De(IdLugar).HayAlgo, "Tras un fallo, lo empaquetado: sin revisión.");
            Assert.AreEqual(1, falso.Liberadas);
            s.Actualizar(IdLugar, null, ParametrosNegocio.AportesSegundosReintento - 1);
            Assert.AreEqual(1, falso.Lugares.Count, "Aún no toca.");
            s.Actualizar(IdLugar, null, ParametrosNegocio.AportesSegundosReintento + 1);
            Assert.AreEqual(2, falso.Lugares.Count, "Reintento.");
        }

        [Test] public void Servicio_LectorQueLanza_NoRompe_Y_AportesQueLanzan_SeIgnoran()
        {
            var s = Servicio(new AvisosFalsosQueLanza());
            Assert.DoesNotThrow(() => s.Actualizar(IdLugar, null, 0));
            Assert.False(s.De(IdLugar).HayAlgo);

            var s2 = Servicio(new AvisosPublicosAlmacen(almacen), _ => throw new InvalidOperationException());
            for (int i = 0; i < 3; i++) PonerAviso(IdLugar, Sesion, 1, 1);
            s2.Actualizar(IdLugar, null, 0);
            Assert.True(s2.De(IdLugar).EnRevision(Sesion), "Sin aportes legibles cuentan los avisos de seis meses.");
        }

        [Test] public void Servicio_Parar_OlvidaTodo_YSeEnlazaConElServicioDeAportes()
        {
            var aportes = new ServicioAportesLugares(new AportesPublicosAlmacen(almacen));
            var s = new ServicioRevision(new AvisosPublicosAlmacen(almacen), aportes, () => Ahora);
            Assert.AreSame(s, aportes.Revisiones);
            for (int i = 0; i < 3; i++) PonerAviso(IdLugar, Sesion, 1, 1);
            s.Actualizar(IdLugar, null, 0);
            Assert.True(s.De(IdLugar).EnRevision(Sesion));
            aportes.Parar();
            Assert.False(s.De(IdLugar).HayAlgo); Assert.AreEqual(0, s.Escuchados.Count);
        }

        // ── Flujo de la pregunta de llegada ──

        static Lugar LugarCon(params Concepto[] c) => PruebasFlujoPregunta.Lugar(c);
        static Concepto Fijo(string id, int cent = 4000) => PruebasFlujoPregunta.Concepto(id, ValorPrecio.Fijo(cent));
        static Func<Revision> En(params string[] ids)
        {
            var avisos = new List<Aviso>();
            foreach (var id in ids) for (int i = 0; i < 3; i++) avisos.Add(Av(id, 1, 1));
            return () => ReglaRevision.Calcular(avisos, null, Ahora);
        }

        static FlujoPregunta Flujo(Lugar lugar, Func<Revision> revision = null) =>
            new FlujoPregunta(lugar, PruebasFlujoPregunta.Ahora, null, revision);

        [Test] public void Flujo_ElConceptoEnRevision_SaleElPrimero_YMarcado()
        {
            var f = Flujo(LugarCon(Fijo("a"), Fijo("b"), Fijo("c")), En("b"));
            f.HasIdo(true);
            Assert.AreEqual(PasoPregunta.QueUsaste, f.Paso);
            CollectionAssert.AreEqual(new[] { "b", "a", "c" }, f.Opciones.Select(o => o.ConceptoId));
            Assert.True(f.Opciones[0].EnRevision); Assert.False(f.Opciones[1].EnRevision); Assert.False(f.Opciones[2].EnRevision);
        }

        [Test] public void Flujo_SinRevision_ElOrdenNoCambia()
        {
            var f = Flujo(LugarCon(Fijo("a"), Fijo("b")), En());
            f.HasIdo(true);
            CollectionAssert.AreEqual(new[] { "a", "b" }, f.Opciones.Select(o => o.ConceptoId));
            Assert.False(f.Opciones.Any(o => o.EnRevision));
            var g = Flujo(LugarCon(Fijo("a"), Fijo("b"))); g.HasIdo(true);
            CollectionAssert.AreEqual(new[] { "a", "b" }, g.Opciones.Select(o => o.ConceptoId));
        }

        [Test] public void Flujo_PosibleCierre_TodosEnRevision_SinMoverElOrden()
        {
            var avisos = new[] { Cierre(2, 2), Cierre(2, 1) };
            var f = Flujo(LugarCon(Fijo("a"), Fijo("b")), () => ReglaRevision.Calcular(avisos, null, Ahora));
            f.HasIdo(true);
            Assert.True(f.PosibleCierre);
            CollectionAssert.AreEqual(new[] { "a", "b" }, f.Opciones.Select(o => o.ConceptoId));
            Assert.True(f.Opciones.All(o => o.EnRevision));
        }

        [Test] public void Flujo_PrecioFijoEnRevision_PideConfirmar_YSiConfirmaConElMismoValor()
        {
            var f = Flujo(LugarCon(Fijo("a", 4000)), En("a"));
            f.HasIdo(true);
            Assert.AreEqual(PasoPregunta.TeCosto, f.Paso);
            Assert.True(f.EnRevision); Assert.True(f.PideConfirmar);
            Assert.AreEqual(4000, f.ImporteCent);
            f.Confirmar(); Assert.AreEqual(PasoPregunta.Gracias, f.Paso);
        }

        [Test] public void Flujo_PrecioFijoEnRevision_OtroPrecioVaALaRegla()
        {
            var f = Flujo(LugarCon(Fijo("a", 4000)), En("a"));
            f.HasIdo(true); f.OtroPrecio();
            Assert.AreEqual(PasoPregunta.OtroPrecio, f.Paso); Assert.AreEqual(4000, f.ImporteInicial);
        }

        [Test] public void Flujo_Desde_OTramo_EnRevision_NoPideConfirmar()
        {
            var desde = PruebasFlujoPregunta.Concepto("d", ValorPrecio.Desde(4000));
            var f = Flujo(LugarCon(desde), En("d"));
            f.HasIdo(true);
            Assert.True(f.EnRevision, "Se muestra la etiqueta y el orden.");
            Assert.False(f.PideConfirmar, "Pero la pregunta de precio es la normal.");
            var rango = PruebasFlujoPregunta.Concepto("r", ValorPrecio.Rango(3000, 5000));
            var g = Flujo(LugarCon(rango, Fijo("x")), En("r"));
            g.HasIdo(true); g.Elegir("r");
            Assert.AreEqual(PasoPregunta.OtroPrecio, g.Paso); Assert.False(g.PideConfirmar);
        }

        [Test] public void Flujo_SinRevision_NoPideConfirmar()
        {
            var f = Flujo(LugarCon(Fijo("a")), En());
            f.HasIdo(true);
            Assert.False(f.EnRevision); Assert.False(f.PideConfirmar);
        }

        [Test] public void Flujo_LaRevisionSeLeeAlDecirSi_NoAlCrear()
        {
            var avisos = new List<Aviso>();
            var f = Flujo(LugarCon(Fijo("a"), Fijo("b")), () => ReglaRevision.Calcular(avisos, null, Ahora));
            for (int i = 0; i < 3; i++) avisos.Add(Av("b", 1, 1)); // los avisos llegan con la pregunta ya creada
            f.HasIdo(true);
            Assert.AreEqual("b", f.Opciones[0].ConceptoId); Assert.True(f.Opciones[0].EnRevision);
        }

        [Test] public void Flujo_RevisionQueLanza_SeIgnora()
        {
            var f = Flujo(LugarCon(Fijo("a"), Fijo("b")), () => throw new InvalidOperationException());
            Assert.DoesNotThrow(() => f.HasIdo(true));
            CollectionAssert.AreEqual(new[] { "a", "b" }, f.Opciones.Select(o => o.ConceptoId));
        }

        [Test] public void Flujo_Atras_YOtraVezSi_VuelveAAplicarLaRevision()
        {
            var f = Flujo(LugarCon(Fijo("a"), Fijo("b")), En("b"));
            f.HasIdo(true); f.Elegir("b"); Assert.True(f.Atras()); Assert.True(f.Atras());
            Assert.AreEqual(PasoPregunta.HasIdo, f.Paso);
            f.HasIdo(true);
            CollectionAssert.AreEqual(new[] { "b", "a" }, f.Opciones.Select(o => o.ConceptoId));
        }

        [Test] public void Flujo_NoFui_NoLeeLaRevision()
        {
            int llamadas = 0;
            var f = Flujo(LugarCon(Fijo("a")), () => { llamadas++; return Revision.Ninguna; });
            f.HasIdo(false);
            Assert.AreEqual(0, llamadas);
        }
    }
}
