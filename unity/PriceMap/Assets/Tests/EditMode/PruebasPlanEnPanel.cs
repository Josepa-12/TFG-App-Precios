using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using UnityEngine.UIElements;

namespace PriceMap.Tests.EditMode
{
    /// <summary>
    /// Historia 9.1: plan de tarde. Servicio (escucha sin re-subir, solo clientes, cola), fila de la ficha, botón «Plan»,
    /// tarjeta «Tu plan», números sobre marcadores y chinchetas, TalkBack y 200 %. Parcial de <see cref="PruebasCuentas"/>,
    /// prefijo Plan_.
    /// </summary>
    public partial class PruebasCuentas
    {
        static readonly Coordenada PlazaPlan = new Coordenada(36.7780, -6.3520);

        AlmacenEnMemoria ClientePlan(string tipo = "cliente", Dictionary<string, object> plan = null)
        {
            var almacen = new AlmacenEnMemoria();
            var campos = new Dictionary<string, object> { ["tipo"] = tipo, ["creado"] = System.DateTime.UtcNow };
            if (plan != null) campos["plan"] = plan;
            almacen.Poner(ServicioCuentas.RutaUsuario(CuentasFalsas.Ana.Uid), campos);
            ConAlmacen(almacen);
            return almacen;
        }

        ServicioPlan NuevoPlan() => new ServicioPlan(cuentas, new PlanFirestore(cuentas.Almacen), registro.Add);

        static Dictionary<string, object> MapaPlan(long personas, params object[] paradas) =>
            new Dictionary<string, object> { ["personas"] = personas, ["paradas"] = paradas.ToList() };

        static Dictionary<string, object> ParadaLugar(string id, params string[] conceptos) =>
            new Dictionary<string, object> { ["lugarId"] = id, ["conceptos"] = conceptos.Cast<object>().ToList() };

        // ───────────────────────── Servicio ─────────────────────────

        [Test]
        public void Plan_Anadir_EscribeElPlanEnteroEnElDocumentoDelUsuario()
        {
            var almacen = ClientePlan();
            using var plan = NuevoPlan();
            google.Poner(CuentasFalsas.Ana);
            ResultadoPlan? resultado = null;
            plan.Anadir(Parada.DeLugar("bar-pepe"), r => resultado = r);
            Assert.AreEqual(ResultadoPlan.Hecho, resultado);
            Assert.AreEqual(1, plan.Cuenta);
            var (ruta, campos) = almacen.Escrituras.Last();
            Assert.AreEqual("usuarios/falsa", ruta);
            CollectionAssert.AreEqual(new[] { "plan" }, campos.Keys);
            var mapa = (IReadOnlyDictionary<string, object>)campos["plan"];
            CollectionAssert.AreEquivalent(new[] { "personas", "paradas" }, mapa.Keys);
            Assert.AreEqual(1L, mapa["personas"]);
        }

        [Test]
        public void Plan_LoQueLlegaDeOtroMovil_SeAplicaSinVolverASubir()
        {
            var almacen = ClientePlan(plan: MapaPlan(3, ParadaLugar("bar-pepe", "menu")));
            using var plan = NuevoPlan();
            google.Poner(CuentasFalsas.Ana);
            int cambios = 0; plan.Cambiado += () => cambios++;
            Assert.AreEqual(3, plan.Plan.Personas);
            CollectionAssert.AreEqual(new[] { "menu" }, plan.Plan.Paradas[0].Conceptos);
            Assert.IsEmpty(almacen.Escrituras, "Leer no escribe.");
            almacen.Poner(ServicioCuentas.RutaUsuario("falsa"), new Dictionary<string, object>
            { ["tipo"] = "cliente", ["plan"] = MapaPlan(5, ParadaLugar("bar-pepe"), ParadaLugar("otro")) });
            Assert.AreEqual(5, plan.Plan.Personas);
            Assert.AreEqual(2, plan.Cuenta);
            Assert.Greater(cambios, 0);
            Assert.IsEmpty(almacen.Escrituras, "Lo que llega no se vuelve a subir.");
        }

        [Test]
        public void Plan_Negocio_SinPlanNiEscrituras()
        {
            var almacen = ClientePlan("negocio");
            using var plan = NuevoPlan();
            google.Poner(CuentasFalsas.Ana);
            Assert.IsFalse(plan.Activo);
            ResultadoPlan? r = null;
            plan.Anadir(Parada.DeLugar("bar-pepe"), x => r = x);
            Assert.AreEqual(ResultadoPlan.NoValido, r);
            Assert.IsEmpty(almacen.Escrituras);
        }

        [Test]
        public void Plan_SinCuenta_AnadirPideLaHojaYAlEntrarLoHace()
        {
            ClientePlan();
            using var plan = NuevoPlan();
            ResultadoPlan? r = null;
            plan.Anadir(Parada.DeLugar("bar-pepe"), x => r = x);
            Assert.AreNotEqual(EntradaCuenta.Cerrada, cuentas.Entrada);
            Assert.IsNull(r);
            google.Poner(CuentasFalsas.Ana);
            cuentas.Abrir(); // por si la hoja siguiera: la acción pendiente corre al entrar
        }

        [Test]
        public void Plan_LasOperacionesAntesDeLaPrimeraLectura_EsperanAEllaYNoPisan()
        {
            var almacen = ClientePlan(plan: MapaPlan(2, ParadaLugar("a")));
            using var plan = NuevoPlan();
            google.Poner(CuentasFalsas.Ana);
            plan.Personas(4);
            Assert.AreEqual(4, plan.Plan.Personas);
            CollectionAssert.AreEqual(new[] { "a" }, plan.Plan.Paradas.Select(p => p.Id).ToArray(), "Sin perder las paradas del servidor.");
        }

        // ───────────────────────── Ficha ─────────────────────────

        ServicioPlan AbrirConPlan(string tipo = "cliente", Dictionary<string, object> plan = null)
        {
            ClientePlan(tipo, plan);
            var servicio = NuevoPlan();
            google.Poner(CuentasFalsas.Ana);
            Abrir();
            return servicio;
        }

        [Test]
        public void Plan_Ficha_AnadirYQuitar_ConToastVerPlan()
        {
            using var plan = AbrirConPlan();
            pantalla.AbrirFicha(BarPepe);
            var ficha = pantalla.Ficha;
            Assert.IsTrue(ficha.PlanVisible);
            Assert.AreEqual("Añadir al plan", ficha.AnadirPlan.Titulo.text);
            ficha.TocarPlan();
            Assert.AreEqual(1, plan.Cuenta);
            Assert.AreEqual("En tu plan · parada 1", ficha.AnadirPlan.Titulo.text);
            Assert.IsTrue(ficha.AnadirPlan.ClassListContains(BotonAnadirPlan.ClaseEnPlan));
            Assert.AreEqual("Añadido al plan", pantalla.Toast.Texto.text);
            Assert.AreEqual("Ver plan", pantalla.Toast.Accion.text);
            pantalla.Toast.PulsarAccion();
            Assert.IsTrue(pantalla.PlanAbierto);
            pantalla.Atras();
            Assert.IsFalse(pantalla.PlanAbierto);
            ficha.TocarPlan();
            Assert.AreEqual(0, plan.Cuenta);
            Assert.AreEqual("Quitado del plan", pantalla.Toast.Texto.text);
        }

        [Test]
        public void Plan_Ficha_Negocio_SinFila()
        {
            using var plan = AbrirConPlan("negocio");
            pantalla.AbrirFicha(BarPepe);
            Assert.IsFalse(pantalla.Ficha.PlanVisible);
            Assert.AreEqual(DisplayStyle.None, pantalla.Ficha.FilaPlan.style.display.value);
            Assert.IsFalse(pantalla.BotonPlanDebeVerse);
        }

        [Test]
        public void Plan_Ficha_PuntoLibre_NombreAutomaticoYRepetidoACuatroMetros()
        {
            using var plan = AbrirConPlan();
            pantalla.AbrirPunto(PlazaPlan);
            pantalla.Ficha.TocarPlan();
            Assert.AreEqual(1, plan.Cuenta);
            Assert.IsTrue(plan.Plan.Paradas[0].EsPunto);
            Assert.AreEqual("Punto del mapa", plan.Plan.Paradas[0].Nombre);
            Assert.IsTrue(ReglaPlan.IdPuntoValido(plan.Plan.Paradas[0].Id));
            pantalla.AbrirPunto(new Coordenada(PlazaPlan.Latitud + 4.0 / 111195.0, PlazaPlan.Longitud));
            Assert.AreEqual(1, pantalla.Ficha.ParadaDePlan, "A menos de 5 m es el mismo punto.");
        }

        [Test]
        public void Plan_Ficha_Novena_AvisaDelMaximo()
        {
            var p = new List<object>();
            for (int i = 0; i < 8; i++)
                p.Add(new Dictionary<string, object> { ["id"] = new string((char)('a' + i), 20), ["nombre"] = "P" + i, ["lat"] = 36.0 + i * 0.01, ["lon"] = -6.0, ["direccion"] = "" });
            using var plan = AbrirConPlan(plan: new Dictionary<string, object> { ["personas"] = 1L, ["paradas"] = p });
            Assert.AreEqual(8, plan.Cuenta);
            pantalla.AbrirFicha(BarPepe);
            pantalla.Ficha.TocarPlan();
            Assert.AreEqual(8, plan.Cuenta);
            Assert.AreEqual("El plan admite 8 paradas", pantalla.Toast.Texto.text);
        }

        // ───────────────────────── Botón y tarjeta ─────────────────────────

        [Test]
        public void Plan_Boton_SoloConParadas_ConSuNumero()
        {
            using var plan = AbrirConPlan();
            var boton = pantalla.BotonPlanMapa;
            Assert.IsFalse(boton.Visible);
            plan.Anadir(Parada.DeLugar("bar-pepe"));
            pantalla.ActualizarBotonPlan();
            Assert.IsTrue(boton.Visible);
            Assert.AreEqual("Plan · 1 parada", boton.Texto.text);
            plan.Anadir(Parada.DeLugar("otro"));
            Assert.AreEqual("Plan · 2 paradas", boton.Texto.text);
            plan.Vaciar();
            pantalla.ActualizarBotonPlan();
            Assert.IsFalse(boton.Visible);
            Assert.IsTrue(pantalla.Accesibilidad.Recorrido().All(x => !x.StartsWith("Plan ·")));
        }

        [Test]
        public void Plan_Tarjeta_FilasCompactas_SoloLaTocadaSeAbre()
        {
            using var plan = AbrirConPlan(plan: MapaPlan(4, ParadaLugar("bar-pepe"), ParadaLugar("no-existe")));
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            Assert.AreEqual("Tu plan", t.Titulo.text);
            Assert.AreEqual("4", t.Personas.text);
            Assert.AreEqual(2, t.Filas.Count);
            Assert.AreEqual("Bar Pepe", t.Filas[0].Nombre.text);
            Assert.IsNull(t.Filas[0].Subir, "Cerrada: sin acciones.");
            Assert.IsTrue(t.Filas[1].Datos.Huerfana);
            Assert.AreEqual("Lugar no disponible", t.Filas[1].Nombre.text);
            Assert.IsNotNull(t.Filas[1].QuitarLinea, "La huérfana lleva «Quitar» en su línea.");
            Assert.IsNull(t.Filas[1].Asa);
            t.TocarFila(2);
            Assert.IsNull(t.Filas[1].Subir, "Una huérfana no se abre.");
            t.TocarFila(1);
            Assert.IsNotNull(t.Filas[0].Subir);
            Assert.IsFalse(t.Filas[0].Subir.enabledSelf, "La primera no sube.");
            Assert.IsTrue(t.Filas[0].Bajar.enabledSelf);
            Assert.IsEmpty(plan.Plan.Paradas[0].Conceptos);
            Assert.AreEqual(0, t.Filas[0].Casillas.Count(c => c.boton.ClassListContains(TarjetaPlan.ClaseMarcada)), "Nace sin marcar.");
        }

        [Test]
        public void Plan_Tarjeta_SubirBajarQuitarPersonasYVaciar()
        {
            using var plan = AbrirConPlan(plan: MapaPlan(1, ParadaLugar("a"), ParadaLugar("b"), ParadaLugar("c")));
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            t.Mas.SetEnabled(true);
            t.CambiarPersonas(3);
            Assert.AreEqual(3, plan.Plan.Personas);
            t.TocarFila(3);
            t.Subir(2);
            CollectionAssert.AreEqual(new[] { "a", "c", "b" }, plan.Plan.Paradas.Select(p => p.Id).ToArray());
            t.Bajar(0);
            CollectionAssert.AreEqual(new[] { "c", "a", "b" }, plan.Plan.Paradas.Select(p => p.Id).ToArray());
            t.Quitar(0);
            Assert.AreEqual(2, plan.Cuenta);
            t.PreguntarVaciar();
            Assert.IsTrue(t.ConfirmandoVaciar);
            t.NoVaciar();
            Assert.AreEqual(2, plan.Cuenta);
            t.PreguntarVaciar();
            t.SiVaciar();
            Assert.AreEqual(0, plan.Cuenta);
            Assert.IsFalse(pantalla.PlanAbierto);
            Assert.AreEqual(3, plan.Plan.Personas, "Vaciar deja las personas.");
        }

        [Test]
        public void Plan_Tarjeta_PersonasLimites()
        {
            using var plan = AbrirConPlan();
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            Assert.IsFalse(t.Menos.enabledSelf, "Con 1, − desactivado.");
            plan.Personas(20);
            Assert.IsFalse(t.Mas.enabledSelf, "Con 20, + desactivado.");
            Assert.IsTrue(t.Menos.enabledSelf);
        }

        [Test]
        public void Plan_Tarjeta_Conceptos_SeGuardanEnLaParada()
        {
            using var plan = AbrirConPlan(plan: MapaPlan(1, ParadaLugar("bar-pepe")));
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            t.TocarFila(1);
            plan.AlternarConcepto("bar-pepe", "menu");
            CollectionAssert.AreEqual(new[] { "menu" }, plan.Plan.Paradas[0].Conceptos);
        }

        [Test]
        public void Plan_Tarjeta_Punto_RenombrarValidaYGuarda()
        {
            using var plan = AbrirConPlan();
            pantalla.AbrirPunto(PlazaPlan);
            pantalla.Ficha.TocarPlan();
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            t.TocarFila(1);
            Assert.IsNotNull(t.Filas[0].Campo);
            Assert.AreEqual(40, t.Filas[0].Campo.maxLength);
            t.Renombrar(0, "Plaza del Cabildo");
            Assert.AreEqual("Plaza del Cabildo", plan.Plan.Paradas[0].Nombre);
            Assert.IsNotNull(t.Filas[0].Campo, "Sigue abierta tras guardar.");
            t.Renombrar(0, "   ");
            Assert.AreEqual("Plaza del Cabildo", plan.Plan.Paradas[0].Nombre, "Vacío no se acepta.");
            Assert.AreEqual("Plaza del Cabildo", t.Filas[0].Campo.value);
        }

        [Test]
        public void Plan_Arrastrar_IndiceDestinoPorCentros()
        {
            var centros = new float[] { 30, 90, 150 };
            Assert.AreEqual(2, TarjetaPlan.IndiceDestino(centros, 0, 140));
            Assert.AreEqual(0, TarjetaPlan.IndiceDestino(centros, 2, -140));
            Assert.AreEqual(1, TarjetaPlan.IndiceDestino(centros, 1, 20));
            Assert.AreEqual(0, TarjetaPlan.IndiceDestino(centros, 0, -50));
        }

        // ───────────────────────── Mapa ─────────────────────────

        [Test]
        public void Plan_NumerosSobreMarcadoresYChinchetas_SoloConLaTarjetaAbierta()
        {
            var punto = new Dictionary<string, object> { ["id"] = new string('x', 20), ["nombre"] = "Plaza", ["lat"] = 36.7780, ["lon"] = -6.3520, ["direccion"] = "" };
            using var plan = AbrirConPlan(plan: MapaPlan(2, ParadaLugar("bar-pepe"), punto));
            var marcador = pantalla.Capa.Marcadores.First(m => m.Lugar.Id == "bar-pepe");
            Assert.AreEqual(0, marcador.NumeroParada);
            pantalla.AbrirPlan();
            Assert.AreEqual(1, marcador.NumeroParada);
            Assert.AreEqual("1", marcador.Numero.text);
            StringAssert.Contains("parada 1 del plan", marcador.Anuncio);
            Assert.AreEqual(1, pantalla.ChinchetasPlan.Count);
            Assert.AreEqual("2", pantalla.ChinchetasPlan[0].Numero.text);
            pantalla.CerrarPlan();
            Assert.AreEqual(0, marcador.NumeroParada);
            Assert.IsNull(pantalla.ChinchetasPlan[0].Numero);
        }

        // ───────────────────────── TalkBack y 200 % ─────────────────────────

        [Test]
        public void Plan_TalkBack_ParadaNDeM_ConSusAcciones()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            using var plan = AbrirConPlan(plan: MapaPlan(1, ParadaLugar("bar-pepe"), ParadaLugar("otro")));
            pantalla.AbrirPlan();
            var r = pantalla.Accesibilidad.Recorrido();
            CollectionAssert.Contains(r, "Parada 1 de 2, Bar Pepe, sin precio");
            CollectionAssert.Contains(r, "Bajar Bar Pepe");
            CollectionAssert.Contains(r, "Quitar Bar Pepe del plan");
            Assert.IsFalse(r.Contains("Subir Bar Pepe"), "La primera no sube.");
        }

        [Test]
        public void Plan_FuenteAl200_AbreSinRomperse()
        {
            EscalaFuente.Forzada = () => 2f;
            using var plan = AbrirConPlan(plan: MapaPlan(2, ParadaLugar("bar-pepe"), ParadaLugar("no-existe")));
            pantalla.AbrirPlan();
            pantalla.PlanVista.TocarFila(1);
            Assert.IsTrue(pantalla.PlanAbierto);
            Assert.AreEqual(2, pantalla.PlanVista.Filas.Count);
        }

        // ───────────────────────── Revisión de la 9.1 ─────────────────────────

        sealed class PlanFalso : IPlan
        {
            public System.Action<Resultado<Plan>> Aviso;
            public readonly List<Plan> Guardados = new List<Plan>();
            public System.IDisposable Escuchar(string uid, System.Action<Resultado<Plan>> alCambiar) { Aviso = alCambiar; return new Nada(); }
            public System.Threading.Tasks.Task<Resultado<bool>> Guardar(string uid, Plan plan)
            { Guardados.Add(plan); return System.Threading.Tasks.Task.FromResult(Resultado<bool>.Exito(true)); }
            sealed class Nada : System.IDisposable { public void Dispose() { } }
        }

        [Test]
        public void Plan_SinConexion_LoPedidoAntesDeLeerEsperaYSeAplicaAlLeer()
        {
            ClientePlan();
            var falso = new PlanFalso();
            using var plan = new ServicioPlan(cuentas, falso, registro.Add);
            google.Poner(CuentasFalsas.Ana);
            ResultadoPlan? r = null;
            plan.Anadir(Parada.DeLugar("a"), x => r = x);
            Assert.IsNull(r, "Espera a la primera lectura.");
            Assert.IsEmpty(falso.Guardados);
            falso.Aviso(Resultado<Plan>.Exito(new Plan(2, new[] { Parada.DeLugar("otro") })));
            Assert.AreEqual(ResultadoPlan.Hecho, r);
            Assert.AreEqual(2, falso.Guardados.Last().Cuenta, "Suma a lo del servidor, no lo pisa.");
            Assert.AreEqual(2, falso.Guardados.Last().Personas);
        }

        [Test]
        public void Plan_EscuchaCaidaAntesDeLeer_AvisaALasPeticionesEnEspera()
        {
            ClientePlan();
            var falso = new PlanFalso();
            using var plan = new ServicioPlan(cuentas, falso, registro.Add);
            google.Poner(CuentasFalsas.Ana);
            ResultadoPlan? r = null; string fallo = null;
            plan.Fallo += c => fallo = c;
            plan.Anadir(Parada.DeLugar("a"), x => r = x);
            falso.Aviso(Resultado<Plan>.Fallo(ErroresServidor.Desconocido));
            Assert.AreEqual(ResultadoPlan.Error, r, "No se pierde en silencio.");
            Assert.AreEqual(ErroresServidor.Desconocido, fallo);
            Assert.IsEmpty(falso.Guardados);
        }

        [Test]
        public void Plan_Borrando_NoSeEscribe()
        {
            var almacen = ClientePlan();
            using var plan = NuevoPlan();
            google.Poner(CuentasFalsas.Ana);
            google.ResponderConfirmar = (_, t) => new System.Threading.Tasks.TaskCompletionSource<Resultado<bool>>().Task;
            _ = cuentas.BorrarCuenta(null);
            Assert.IsTrue(cuentas.Borrando);
            ResultadoPlan? r = null;
            plan.Anadir(Parada.DeLugar("a"), x => r = x);
            Assert.AreEqual(ResultadoPlan.NoValido, r);
            plan.Personas(4);
            Assert.IsEmpty(almacen.Escrituras.Where(e => e.campos.ContainsKey("plan")));
        }

        [Test]
        public void Plan_CambioDeSesionOTipo_CierraLaTarjetaYVaciaElPlan()
        {
            var almacen = ClientePlan(plan: MapaPlan(1, ParadaLugar("bar-pepe")));
            using var plan = NuevoPlan();
            google.Poner(CuentasFalsas.Ana);
            Abrir();
            pantalla.AbrirPlan();
            Assert.IsTrue(pantalla.PlanAbierto);
            google.Poner(null);
            Assert.IsFalse(pantalla.PlanAbierto, "Sin sesión no hay plan abierto.");
            Assert.AreEqual(0, plan.Cuenta);
            Assert.IsFalse(pantalla.BotonPlanMapa.Visible);
            almacen.Poner(ServicioCuentas.RutaUsuario("falsa"), new Dictionary<string, object> { ["tipo"] = "negocio" });
            google.Poner(CuentasFalsas.Ana);
            Assert.IsFalse(plan.Activo, "Un negocio no tiene plan.");
        }

        [Test]
        public void Plan_Boton_OcultoConRutaEnCursoYVuelveAlTerminar()
        {
            using var plan = AbrirConPlan(plan: MapaPlan(1, ParadaLugar("bar-pepe")));
            pantalla.ActualizarBotonPlan();
            Assert.IsTrue(pantalla.BotonPlanMapa.Visible);
            var campo = typeof(PriceMap.UI.PantallaMapa).GetField("rutaActiva", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(campo, "El campo rutaActiva sigue existiendo.");
            campo.SetValue(pantalla, true);
            pantalla.ActualizarBotonPlan();
            Assert.IsFalse(pantalla.BotonPlanMapa.Visible, "Con la ruta en curso el botón se oculta.");
            Assert.IsFalse(pantalla.BotonPlanDebeVerse);
            campo.SetValue(pantalla, false);
            pantalla.ActualizarBotonPlan();
            Assert.IsTrue(pantalla.BotonPlanMapa.Visible, "Al terminar vuelve.");
        }

        [Test]
        public void Plan_PorId_UnCambioRemotoDuranteElArrastreNoMueveOtraParada()
        {
            using var plan = AbrirConPlan(plan: MapaPlan(1, ParadaLugar("bar-pepe"), ParadaLugar("b"), ParadaLugar("c")));
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            t.IniciarArrastre(0); // arrastra «bar-pepe»
            // otro móvil mete una delante: «bar-pepe» ya no es la primera
            almacenPlan().Poner(ServicioCuentas.RutaUsuario("falsa"), new Dictionary<string, object>
            { ["tipo"] = "cliente", ["plan"] = MapaPlan(1, ParadaLugar("z"), ParadaLugar("bar-pepe"), ParadaLugar("b"), ParadaLugar("c")) });
            Assert.AreEqual("z", plan.Plan.Paradas[0].Id);
            t.SoltarEn(2); // lo que se veía al soltar: «bar-pepe» a la tercera
            CollectionAssert.AreEqual(new[] { "z", "b", "bar-pepe", "c" }, plan.Plan.Paradas.Select(p => p.Id).ToArray(),
                "Se movió «bar-pepe» (por id), no «z».");
        }

        [Test]
        public void Plan_Servicio_PorId_IdDesconocidoNoHaceNada()
        {
            var almacen = ClientePlan(plan: MapaPlan(1, ParadaLugar("bar-pepe"), ParadaLugar("b")));
            using var plan = NuevoPlan();
            google.Poner(CuentasFalsas.Ana);
            plan.Subir("nada"); plan.Mover("nada", 0); plan.Renombrar("nada", "x");
            Assert.IsEmpty(almacen.Escrituras);
            plan.Bajar("bar-pepe");
            CollectionAssert.AreEqual(new[] { "b", "bar-pepe" }, plan.Plan.Paradas.Select(p => p.Id).ToArray());
        }

        // ───────────────────────── Gasto estimado (9.2) ─────────────────────────

        static Concepto ConceptoGasto(string id, string nombre, string unidad, ValorPrecio valor, Plantilla plantilla) =>
            new Concepto(id, "Area", nombre, unidad, new FuentesPrecio(plantilla, new PrecioWeb(valor, "https://ejemplo.es", Ahora.AddDays(-2))));

        static readonly Lugar CuevaGasto = new Lugar("cueva", "Cueva", "Ocio", Plantilla.Ocio, Usuario, conceptos: new[]
        {
            ConceptoGasto("cueva/entrada", "Entrada", "persona", ValorPrecio.Fijo(800), Plantilla.Ocio),
            ConceptoGasto("cueva/guiada", "Visita guiada", "visita", ValorPrecio.Fijo(1200), Plantilla.Ocio),
        });
        static readonly Lugar PistasGasto = new Lugar("pistas", "Pistas", "Ocio", Plantilla.Ocio, Usuario, conceptos: new[]
            { ConceptoGasto("pistas/pista", "Pista", "hora de pista", ValorPrecio.Fijo(2000), Plantilla.Ocio) });
        static readonly Lugar BarGasto = new Lugar("bar-gasto", "Bar Gasto", "Bar", Plantilla.Hosteleria, Usuario, conceptos: new[]
            { ConceptoGasto("bar-gasto/gasto-persona", "Gasto por persona", "persona", ValorPrecio.Rango(1000, 2000), Plantilla.Hosteleria) });

        static GastoPlan GastoDe(Plan plan, params Lugar[] lugares) =>
            CalculadoraPlan.Calcular(plan, id => lugares.FirstOrDefault(l => l.Id == id), Ahora, Ahora);

        static DatosParada DatosGasto(Parada p, params Lugar[] lugares)
        {
            var l = lugares.FirstOrDefault(x => x.Id == p.Id);
            if (l == null) return new DatosParada { Nombre = p.Nombre };
            return new DatosParada
            {
                Nombre = l.Nombre,
                Conceptos = l.Conceptos.Select(c => (c.Id, c.Nombre, "")).ToList(),
            };
        }

        [Test]
        public void Plan_Gasto_Tarjeta_CosteDeCadaParada_TotalYRecalculoAlCambiarPersonas()
        {
            var lugares = new[] { BarGasto, CuevaGasto, PistasGasto };
            var plan = new Plan(4, new[] { Parada.DeLugar("bar-gasto"), Parada.DeLugar("cueva", new[] { "cueva/entrada" }), Parada.DeLugar("pistas") });
            var t = new TarjetaPlan(() => { }, T);
            t.Poner(plan, p => DatosGasto(p, lugares), GastoDe(plan, lugares));
            var e = "\u00A0€";
            Assert.AreEqual("40–80" + e, t.Filas[0].Coste.text);
            Assert.AreEqual("×4", t.Filas[0].CosteNota.text);
            Assert.AreEqual("32" + e, t.Filas[1].Coste.text);
            Assert.AreEqual("20" + e, t.Filas[2].Coste.text);
            Assert.AreEqual("por grupo", t.Filas[2].CosteNota.text);
            Assert.AreEqual("Entre 92 y 132" + e, t.TotalImporte.text);
            Assert.AreEqual("para 4 personas", t.TotalPara.text);
            Assert.AreEqual(DisplayStyle.Flex, t.CajaTotal.style.display.value);
            Assert.IsEmpty(t.Avisos);
            Assert.AreEqual("Parada 1 de 3, Bar Gasto, 40 a 80 euros", t.Filas[0].Anuncio);
            Assert.AreEqual("Parada 3 de 3, Pistas, 20 euros, por grupo", t.Filas[2].Anuncio);
            t.TocarFila(2);
            Assert.AreEqual("8" + e + " × 4 personas · 32" + e, t.Filas[1].Desgloses.Single().text);
            // Dos personas: el total se recalcula
            var dos = ReglaPlan.Personas(plan, 2);
            t.Poner(dos, p => DatosGasto(p, lugares), GastoDe(dos, lugares));
            Assert.AreEqual("Entre 56 y 76" + e, t.TotalImporte.text);
            Assert.AreEqual("para 2 personas", t.TotalPara.text);
            Assert.AreEqual("20" + e, t.Filas[2].Coste.text, "Por grupo no cambia con las personas.");
        }

        [Test]
        public void Plan_Gasto_Tarjeta_Avisos_SinPrecioYDesde()
        {
            var gim = new Lugar("gim", "Gimnasio", "Gimnasio", Plantilla.ServicioLocal, Usuario, conceptos: new[]
                { ConceptoGasto("gim/cuota", "Cuota", "persona", ValorPrecio.Desde(1500), Plantilla.ServicioLocal) });
            var punto = Parada.DePunto(ReglaPlan.NuevoIdPunto(), "Mirador", Usuario);
            var plan = new Plan(4, new[] { Parada.DeLugar("bar-gasto"), punto, Parada.DeLugar("gim"), Parada.DeLugar("vacio") });
            var lugares = new[] { BarGasto, gim, new Lugar("vacio", "Bar vacío", "Bar", Plantilla.Hosteleria, Usuario) };
            var t = new TarjetaPlan(() => { }, T);
            t.Poner(plan, p => DatosGasto(p, lugares), GastoDe(plan, lugares));
            Assert.AreEqual("Sin precio", t.Filas[1].Coste.text);
            Assert.AreEqual("desde 60\u00A0€", t.Filas[2].Coste.text);
            Assert.AreEqual("Entre 100 y 140\u00A0€", t.TotalImporte.text);
            CollectionAssert.AreEqual(new[] { "No incluye 2 paradas sin precio", "Algunos precios son «desde»: el gasto real puede ser mayor." },
                t.Avisos.Select(a => a.text).ToArray());
            Assert.AreEqual("Parada 2 de 4, Mirador, sin precio", t.Filas[1].Anuncio);
        }

        [Test]
        public void Plan_Gasto_Tarjeta_TramoAbierto_OMas()
        {
            var m = new Lugar("m", "Marisquería", "Bar", Plantilla.Hosteleria, Usuario, conceptos: new[]
                { ConceptoGasto("m/gasto-persona", "Gasto", "persona", ValorPrecio.Rango(5000, null), Plantilla.Hosteleria) });
            var plan = new Plan(2, new[] { Parada.DeLugar("m"), Parada.DeLugar("pistas") });
            var t = new TarjetaPlan(() => { }, T);
            t.Poner(plan, p => DatosGasto(p, m, PistasGasto), GastoDe(plan, m, PistasGasto));
            Assert.AreEqual("120\u00A0€ o más", t.TotalImporte.text);
            CollectionAssert.AreEqual(new[] { "Un precio es «más de»: el gasto real puede ser mayor." }, t.Avisos.Select(a => a.text).ToArray());
        }

        [Test]
        public void Plan_Gasto_Tarjeta_SinGastoCalculado_NoHayCajaNiCoste()
        {
            var t = new TarjetaPlan(() => { }, T);
            t.Poner(new Plan(2, new[] { Parada.DeLugar("bar-gasto") }), p => DatosGasto(p, BarGasto));
            Assert.AreEqual(DisplayStyle.None, t.CajaTotal.style.display.value);
            Assert.IsNull(t.Filas[0].Coste);
            Assert.IsFalse(t.TotalMostrado.HasValue);
        }

        [Test]
        public void Plan_Gasto_Pantalla_ConPrecio_PintaTotal_GuardaElUltimoEnElMovil_YBorraAlVaciar()
        {
            using var plan = AbrirConPlan(plan: MapaPlan(4, ParadaLugar("bar-pepe"), ParadaLugar("pistas")));
            pantalla.PreferenciasPlan = prefs;
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            Assert.AreEqual(DisplayStyle.None, t.CajaTotal.style.display.value, "Sin ningún precio no hay caja.");
            CollectionAssert.AreEqual(new[] { "No incluye 1 parada sin precio" }, t.Avisos.Select(a => a.text).ToArray(), "La huérfana no cuenta.");
            Assert.IsNull(prefs.Leer(PantallaMapa.ClaveUltimoTotalPlan));
            lugaresPantalla.PonerAltas(new[] { PistasGasto }); // llega el lugar (y su precio): la tarjeta se recalcula
            t = pantalla.PlanVista;
            Assert.AreEqual("20\u00A0€", t.TotalImporte.text);
            CollectionAssert.AreEqual(new[] { "No incluye 1 parada sin precio" }, t.Avisos.Select(a => a.text).ToArray());
            Assert.AreEqual(new TotalPlan(2000, 2000, false, 1, 4).ACadena(), prefs.Leer(PantallaMapa.ClaveUltimoTotalPlan));
            // TalkBack: el total y el aviso se leen
            AccesibilidadPantalla.LectorForzado = () => true;
            pantalla.Accesibilidad.Reconstruir();
            var r = pantalla.Accesibilidad.Recorrido();
            CollectionAssert.Contains(r, "Gasto estimado 20 euros, para 4 personas");
            CollectionAssert.Contains(r, "No incluye 1 parada sin precio");
            // Vaciar el plan borra el total guardado
            plan.Vaciar();
            Assert.IsNull(prefs.Leer(PantallaMapa.ClaveUltimoTotalPlan));
        }

        [Test]
        public void Plan_Gasto_UltimoTotal_SoloEscribeSiCambia_YSeBorraSinPreciosAlVaciarOAlCerrarSesion()
        {
            using var plan = AbrirConPlan(plan: MapaPlan(4, ParadaLugar("pistas")));
            pantalla.PreferenciasPlan = prefs;
            lugaresPantalla.PonerAltas(new[] { PistasGasto });
            pantalla.AbrirPlan();
            Assert.AreEqual(new TotalPlan(2000, 2000, false, 0, 4).ACadena(), prefs.Leer(PantallaMapa.ClaveUltimoTotalPlan));
            // Repintar con el mismo total no vuelve a escribir
            prefs.Guardar(PantallaMapa.ClaveUltimoTotalPlan, "marca");
            pantalla.ServicioPlan.Cambiado += () => { };
            lugaresPantalla.PonerAltas(new[] { PistasGasto, CuevaGasto }); // repinta la tarjeta, el total sigue igual
            Assert.AreEqual("marca", prefs.Leer(PantallaMapa.ClaveUltimoTotalPlan), "El mismo total no se reescribe.");
            plan.Personas(2); // cambia: se escribe
            Assert.AreEqual(new TotalPlan(2000, 2000, false, 0, 2).ACadena(), prefs.Leer(PantallaMapa.ClaveUltimoTotalPlan));
            // Sin ningún precio que sumar (el lugar desaparece como alta pero queda un punto): se borra
            plan.Anadir(Parada.DePunto(ReglaPlan.NuevoIdPunto(), "Mirador", Usuario));
            lugaresPantalla.PonerAltas(null);
            plan.Quitar("pistas");
            Assert.IsNull(prefs.Leer(PantallaMapa.ClaveUltimoTotalPlan), "Sin precios no hay total guardado.");
        }

        [Test]
        public void Plan_Gasto_UltimoTotal_SeBorraAlCerrarSesion()
        {
            using var plan = AbrirConPlan(plan: MapaPlan(4, ParadaLugar("pistas")));
            pantalla.PreferenciasPlan = prefs;
            lugaresPantalla.PonerAltas(new[] { PistasGasto });
            pantalla.AbrirPlan();
            Assert.IsNotNull(prefs.Leer(PantallaMapa.ClaveUltimoTotalPlan));
            google.Poner(null);
            Assert.IsNull(prefs.Leer(PantallaMapa.ClaveUltimoTotalPlan));
        }

        // ───────────────────────── Recorrer el plan (9.3) ─────────────────────────

        static readonly Lugar OtroBar = new Lugar("otro-bar", "Otro Bar", "Bar", Plantilla.Hosteleria, new Coordenada(36.7795, -6.3540), "Calle Real, 1");

        /// <summary>La app con rutas y navegación, el plan con esas paradas (bar-pepe y otro-bar existen) y la cuenta de Ana.</summary>
        ServicioPlan AbrirRecorrido(params object[] paradas)
        {
            ClientePlan(plan: MapaPlan(2, paradas.Length > 0 ? paradas : new object[] { ParadaLugar("bar-pepe"), ParadaLugar("otro-bar") }));
            var servicio = NuevoPlan();
            google.Poner(CuentasFalsas.Ana);
            Abrir(conRutas: true);
            lugaresPantalla.PonerAltas(new[] { OtroBar });
            pantalla.PreferenciasPlan = prefs;
            return servicio;
        }

        /// <summary>«Empezar ruta», «Iniciar», llega y «Finalizar ruta» de «Has llegado»: la parada de ahora queda hecha.</summary>
        void RecorrerLaActual(Lugar lugar)
        {
            pantalla.AbrirPlan();
            if (pantalla.Recorrido.Activo) pantalla.PlanVista.PulsarContinuar(); else pantalla.PlanVista.PulsarEmpezar();
            pantalla.Iniciar();
            gps.Mover(lugar.Posicion);
            Assert.IsTrue(pantalla.HaLlegado);
            pantalla.HojaLlegada.PulsarFinalizar();
        }

        [Test]
        public void Recorrido_Tarjeta_SinRecorrido_ModoYEmpezarRuta()
        {
            using var plan = AbrirRecorrido();
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            Assert.IsTrue(SeVe(t.Empezar));
            Assert.AreEqual("Empezar ruta", t.Empezar.text);
            Assert.IsTrue(SeVe(t.CajaModo));
            Assert.IsTrue(t.ModoCoche.Elegido);
            Assert.IsFalse(t.ModoAPie.Elegido);
            Assert.IsFalse(SeVe(t.Continuar));
            Assert.IsFalse(SeVe(t.Saltar));
            Assert.IsFalse(SeVe(t.Terminar));
            Assert.IsFalse(SeVe(t.CajaConexion), "Con conexión no hay aviso.");
            Assert.IsTrue(t.Filas.All(f => f.Estado == EstadoParada.Pendiente));
        }

        [Test]
        public void Recorrido_Tarjeta_SinServicioDeRutas_NoOfreceRuta()
        {
            using var plan = AbrirConPlan(plan: MapaPlan(1, ParadaLugar("bar-pepe")));
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            Assert.IsFalse(SeVe(t.Empezar));
            Assert.IsFalse(SeVe(t.CajaModo));
        }

        [Test]
        public void Recorrido_Empezar_AbreComoLlegarALaPrimera_ConElModoDelRecorrido()
        {
            using var plan = AbrirRecorrido();
            pantalla.AbrirPlan();
            pantalla.PlanVista.ModoAPie.Pulsar();
            Assert.AreEqual(ModoViaje.APie, pantalla.Recorrido.Modo);
            Assert.IsTrue(pantalla.PlanVista.ModoAPie.Elegido);
            pantalla.PlanVista.PulsarEmpezar();
            Assert.IsTrue(pantalla.Recorrido.Activo);
            Assert.IsFalse(pantalla.PlanAbierto, "Se cierra la tarjeta.");
            Assert.IsTrue(pantalla.EligiendoRuta);
            Assert.AreEqual("bar-pepe", pantalla.Ficha.Lugar.Id);
            Assert.AreEqual(ModoViaje.APie, pantalla.Ficha.Acciones.Elegido);
            pantalla.CambiarModoRuta(ModoViaje.Coche); // se cambia en el propio «Cómo llegar»
            Assert.AreEqual(ModoViaje.Coche, pantalla.Recorrido.Modo);
            Assert.AreEqual("coche", prefs.Leer(RecorridoPlan.ClaveModo));
        }

        [Test]
        public void Recorrido_Llegar_ToastParadaHecha_ElPlanQuedaEnPausa_YElChipLoDice()
        {
            using var plan = AbrirRecorrido();
            RecorrerLaActual(BarPepe);
            Assert.IsFalse(pantalla.Navegando);
            Assert.IsFalse(pantalla.EligiendoRuta, "No se ofrece la siguiente.");
            Assert.IsTrue(pantalla.Toast.Visible);
            Assert.AreEqual("Parada 1 hecha", pantalla.Toast.Texto.text);
            pantalla.ActualizarBotonPlan(); // Update lo hace en cada fotograma
            Assert.IsTrue(pantalla.BotonPlanMapa.Visible);
            Assert.AreEqual("Plan · parada 2 de 2", pantalla.BotonPlanMapa.Texto.text);
            Assert.AreEqual("otro-bar", pantalla.Recorrido.Siguiente.Id);
        }

        [Test]
        public void Recorrido_Tarjeta_EnRecorrido_FilasConEstado_Continuar_Saltar_Terminar()
        {
            using var plan = AbrirRecorrido(ParadaLugar("bar-pepe"), ParadaLugar("otro-bar"), ParadaLugar("no-existe"));
            RecorrerLaActual(BarPepe);
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            Assert.AreEqual(EstadoParada.Hecha, t.Filas[0].Estado);
            Assert.AreEqual("Hecha", t.Filas[0].Etiqueta.text);
            Assert.IsTrue(t.Filas[0].Raiz.ClassListContains(TarjetaPlan.ClaseHecha));
            Assert.AreEqual(EstadoParada.Ahora, t.Filas[1].Estado);
            Assert.AreEqual("Ahora", t.Filas[1].Etiqueta.text);
            Assert.IsTrue(t.Filas[1].Raiz.ClassListContains(TarjetaPlan.ClaseAhora));
            Assert.AreEqual(EstadoParada.Pendiente, t.Filas[2].Estado);
            Assert.IsNull(t.Filas[2].Etiqueta);
            Assert.IsFalse(SeVe(t.Empezar));
            Assert.IsFalse(SeVe(t.CajaModo), "El modo se cambia en cada «Cómo llegar».");
            Assert.IsTrue(SeVe(t.Continuar));
            Assert.IsTrue(SeVe(t.Saltar));
            Assert.IsTrue(SeVe(t.Terminar));
            Assert.AreEqual("Siguiente: Otro Bar", t.Siguiente.text);
            t.PulsarSaltar();
            Assert.AreEqual(EstadoParada.Saltada, pantalla.PlanVista.Filas[1].Estado);
            Assert.AreEqual("Saltada", pantalla.PlanVista.Filas[1].Etiqueta.text);
            Assert.AreEqual("Plan · parada 3 de 3", pantalla.BotonPlanMapa.Texto.text);
            Assert.IsFalse(SeVe(pantalla.PlanVista.Saltar), "Solo queda la última.");
            pantalla.PlanVista.PulsarTerminar();
            Assert.IsFalse(pantalla.Recorrido.Activo);
            Assert.AreEqual(3, plan.Cuenta, "El plan se conserva.");
            Assert.IsTrue(SeVe(pantalla.PlanVista.Empezar));
            Assert.AreEqual("Plan · 3 paradas", pantalla.BotonPlanMapa.Texto.text);
        }

        [Test]
        public void Recorrido_Continuar_AbreComoLlegarALaSiguiente()
        {
            using var plan = AbrirRecorrido();
            RecorrerLaActual(BarPepe);
            pantalla.AbrirPlan();
            pantalla.PlanVista.PulsarContinuar();
            Assert.IsFalse(pantalla.PlanAbierto);
            Assert.IsTrue(pantalla.EligiendoRuta);
            Assert.AreEqual("otro-bar", pantalla.Ficha.Lugar.Id);
        }

        [Test]
        public void Recorrido_Ultima_PlanTerminado_ConResumen_CerrarConserva_VaciarVacia()
        {
            using var plan = AbrirRecorrido();
            RecorrerLaActual(BarPepe);
            RecorrerLaActual(OtroBar);
            Assert.IsFalse(pantalla.Recorrido.Activo);
            Assert.IsTrue(pantalla.PlanTerminadoAbierto);
            var h = pantalla.PlanTerminadoVista;
            Assert.AreEqual("¡Plan terminado!", h.Titulo.text);
            Assert.AreEqual("Has recorrido 2 paradas", h.Resumen.text);
            Assert.IsFalse(pantalla.BotonPlanDebeVerse, "Con la hoja delante no sale el chip.");
            pantalla.CerrarPlanTerminado();
            Assert.IsFalse(pantalla.PlanTerminadoAbierto);
            Assert.AreEqual(2, plan.Cuenta, "Cerrar conserva el plan.");
            RecorrerPlanTerminadoOtraVez(plan);
        }

        void RecorrerPlanTerminadoOtraVez(ServicioPlan plan)
        {
            pantalla.AbrirPlan();
            pantalla.PlanVista.PulsarEmpezar();
            pantalla.CerrarComoLlegar();
            pantalla.Recorrido.Terminar();
            pantalla.MostrarPlanTerminado(1);
            Assert.AreEqual("Has recorrido 1 parada", pantalla.PlanTerminadoVista.Resumen.text);
            pantalla.PlanTerminadoVista.PulsarVaciar();
            Assert.AreEqual(0, plan.Cuenta);
            Assert.IsFalse(pantalla.PlanTerminadoAbierto);
            Assert.AreEqual("Plan vaciado", pantalla.Toast.Texto.text);
        }

        [Test]
        public void Recorrido_PlanTerminado_AtrasLoCierra()
        {
            using var plan = AbrirRecorrido();
            pantalla.MostrarPlanTerminado(2);
            Assert.IsTrue(pantalla.ModalUbicacionAbierta);
            pantalla.Atras();
            Assert.IsFalse(pantalla.PlanTerminadoAbierto);
            Assert.AreEqual(2, plan.Cuenta);
        }

        [Test]
        public void Recorrido_ParadaDePunto_NavegaASuCoordenada_SinVisita()
        {
            var punto = new Dictionary<string, object> { ["id"] = new string('x', 20), ["nombre"] = "Plaza", ["lat"] = 36.7780, ["lon"] = -6.3520, ["direccion"] = "" };
            using var plan = AbrirRecorrido(punto, ParadaLugar("bar-pepe"));
            pantalla.AbrirPlan();
            pantalla.PlanVista.PulsarEmpezar();
            Assert.IsTrue(pantalla.EligiendoRuta);
            Assert.IsNull(pantalla.Ficha.Lugar);
            Assert.AreEqual(PlazaPlan, pantalla.Ficha.Punto);
            pantalla.Iniciar();
            Assert.AreEqual(PlazaPlan, pantalla.Navegacion.PuntoDestino);
            Assert.IsNull(pantalla.Navegacion.LugarDestino, "Sin lugar: ServicioVisitas no crea visita.");
            gps.Mover(PlazaPlan);
            pantalla.HojaLlegada.PulsarFinalizar();
            Assert.AreEqual("Parada 1 hecha", pantalla.Toast.Texto.text);
            Assert.AreEqual("bar-pepe", pantalla.Recorrido.Siguiente.Id);
        }

        [Test]
        public void Recorrido_ParadaHuerfana_SeSaltaSolaConAviso()
        {
            using var plan = AbrirRecorrido(ParadaLugar("no-existe"), ParadaLugar("bar-pepe"));
            pantalla.AbrirPlan();
            pantalla.PlanVista.PulsarEmpezar();
            Assert.AreEqual(EstadoParada.Saltada, pantalla.Recorrido.EstadoDe("no-existe"));
            Assert.AreEqual("bar-pepe", pantalla.Ficha.Lugar.Id);
            Assert.IsTrue(pantalla.EligiendoRuta);
            Assert.AreEqual("Una parada ya no está disponible y se ha saltado", pantalla.Toast.Texto.text);
        }

        [Test]
        public void Recorrido_TodasHuerfanas_TerminaSinPlanTerminado()
        {
            using var plan = AbrirRecorrido(ParadaLugar("no-existe"), ParadaLugar("tampoco"));
            pantalla.AbrirPlan();
            pantalla.PlanVista.PulsarEmpezar();
            Assert.IsFalse(pantalla.Recorrido.Activo);
            Assert.IsFalse(pantalla.PlanTerminadoAbierto, "Sin ninguna hecha no hay «¡Plan terminado!».");
            Assert.IsFalse(pantalla.EligiendoRuta);
        }

        [Test]
        public void Recorrido_AlAbrirLaApp_ToastContinuarElPlan_QueAbreLaTarjeta_SinNavegar()
        {
            ClientePlan(plan: MapaPlan(2, ParadaLugar("bar-pepe"), ParadaLugar("otro-bar")));
            var guardado = "1|falsa|bar-pepe|";
            prefs.Guardar(RecorridoPlan.Clave, guardado);
            using var plan = NuevoPlan();
            google.Poner(CuentasFalsas.Ana);
            Abrir(conRutas: true);
            lugaresPantalla.PonerAltas(new[] { OtroBar });
            pantalla.PreferenciasPlan = prefs;
            Assert.IsTrue(pantalla.Recorrido.Activo);
            Assert.AreEqual("Continuar el plan: parada 2 de 2", pantalla.Toast.Texto.text);
            Assert.AreEqual("Ver plan", pantalla.Toast.Accion.text);
            Assert.AreEqual("Plan · parada 2 de 2", pantalla.BotonPlanMapa.Texto.text);
            Assert.IsFalse(pantalla.Navegando);
            Assert.IsFalse(pantalla.EligiendoRuta);
            pantalla.Toast.PulsarAccion();
            Assert.IsTrue(pantalla.PlanAbierto);
            Assert.IsTrue(SeVe(pantalla.PlanVista.Continuar));
        }

        [Test]
        public void Recorrido_SinConexion_AvisaDeLaRutaAproximada_YElUltimoTotalSigueAhi()
        {
            using var plan = AbrirRecorrido(ParadaLugar("pistas"), ParadaLugar("otro-bar"));
            lugaresPantalla.PonerAltas(new[] { OtroBar, PistasGasto });
            pantalla.SinConexionPlan = () => true;
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            Assert.AreEqual("20\u00A0€", t.TotalImporte.text, "La tarjeta enseña el total de siempre.");
            Assert.AreEqual(new TotalPlan(2000, 2000, false, 1, 2).ACadena(), prefs.Leer(PantallaMapa.ClaveUltimoTotalPlan), "Y lo guarda en el móvil.");
            Assert.IsTrue(SeVe(t.CajaConexion));
            Assert.AreEqual("Sin conexión: la ruta será aproximada, por las calles guardadas.", t.AvisoConexion.text);
            Assert.IsTrue(SeVe(t.Empezar), "Empezar ruta sigue disponible: usa la ruta aproximada.");
            t.PulsarEmpezar();
            Assert.IsTrue(pantalla.EligiendoRuta);
        }

        [Test]
        public void Recorrido_CierreAutomatico_ElToastSeMuestraUnaVez_YNoReapareceEnOtraRuta()
        {
            using var plan = AbrirRecorrido(ParadaLugar("bar-pepe"), ParadaLugar("otro-bar"), ParadaLugar("pistas"));
            lugaresPantalla.PonerAltas(new[] { OtroBar, PistasGasto });
            pantalla.AbrirPlan();
            pantalla.PlanVista.PulsarEmpezar();
            pantalla.Iniciar();
            gps.Mover(BarPepe.Posicion);
            Assert.IsTrue(pantalla.HaLlegado);
            pantalla.Navegacion.Terminar(MotivoFinRuta.Automatico); // el cierre al minuto de llegar
            Assert.AreEqual("Parada 1 hecha", pantalla.Toast.Texto.text);
            Assert.IsTrue(pantalla.Toast.Visible);
            // Otra ruta que se quita antes de llegar: QuitarRuta oculta el toast y no vuelve «Parada 1 hecha»
            pantalla.AbrirPlan();
            pantalla.PlanVista.PulsarContinuar();
            pantalla.Iniciar();
            pantalla.QuitarRuta();
            Assert.IsFalse(pantalla.Toast.Visible, pantalla.Toast.Texto.text);
        }

        [Test]
        public void Recorrido_PlanTerminado_NoSeAbreAMitadDeEmpezarOtraRuta_EsperaAQueAcabe()
        {
            using var plan = AbrirRecorrido();
            RecorrerLaActual(BarPepe);
            pantalla.AbrirPlan();
            pantalla.PlanVista.PulsarContinuar();
            pantalla.Iniciar();
            gps.Mover(OtroBar.Posicion);
            Assert.IsTrue(pantalla.HaLlegado);
            // Sin pulsar «Finalizar ruta», se elige y se inicia otra ruta: eso termina la anterior (ya había llegado)
            pantalla.AbrirFicha(BarPepe);
            pantalla.Ir();
            Assert.IsTrue(pantalla.EligiendoRuta);
            pantalla.Iniciar();
            Assert.IsFalse(pantalla.Recorrido.Activo);
            Assert.IsFalse(pantalla.PlanTerminadoAbierto, "No se abre a mitad de empezar la otra ruta.");
            pantalla.QuitarRuta();
            Assert.IsTrue(pantalla.PlanTerminadoAbierto, "Sale cuando esa ruta termina.");
            Assert.AreEqual("Has recorrido 2 paradas", pantalla.PlanTerminadoVista.Resumen.text);
        }

        SitiosSinLeer sitiosSinLeer;

        sealed class SitiosSinLeer : ISitios
        {
            public System.Action<Resultado<IReadOnlyList<Sitio>>> Aviso;
            public System.Threading.Tasks.Task<Resultado<bool>> Crear(string uid, Sitio sitio, string dia) =>
                System.Threading.Tasks.Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            public System.Threading.Tasks.Task<Resultado<bool>> Votar(string uid, string lugarId, bool existe) =>
                System.Threading.Tasks.Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            public System.Threading.Tasks.Task<Resultado<bool>> Premiar(string uid, string lugarId) =>
                System.Threading.Tasks.Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.Desconocido));
            public System.IDisposable Escuchar(System.Action<Resultado<IReadOnlyList<Sitio>>> alCambiar) { Aviso = alCambiar; return new Nada(); }
            sealed class Nada : System.IDisposable { public void Dispose() { } }
        }

        [Test]
        public void Recorrido_MientrasLosLugaresCargan_NoSeSaltaComoHuerfana()
        {
            using var plan = AbrirRecorrido(ParadaLugar("llega-despues"), ParadaLugar("bar-pepe"));
            var falso = sitiosSinLeer;
            using var sitios = new ServicioSitios(cuentas, falso, lugaresPantalla);
            Assert.IsFalse(sitios.EsperarLectura().IsCompleted);
            pantalla.AbrirPlan();
            pantalla.PlanVista.PulsarEmpezar();
            Assert.AreEqual(EstadoParada.Ahora, pantalla.Recorrido.EstadoDe("llega-despues"), "No se salta: aún puede llegar.");
            Assert.IsFalse(pantalla.EligiendoRuta);
            Assert.IsTrue(pantalla.PlanAbierto, "No pasa nada: se vuelve a pulsar cuando carguen.");
            Assert.IsNotNull(falso.Aviso, "El servicio de sitios escucha.");
            falso.Aviso(Resultado<IReadOnlyList<Sitio>>.Exito(new Sitio[0])); // terminó de cargar: ya no está
            Assert.IsTrue(sitios.EsperarLectura().IsCompleted);
            Assert.IsTrue(sitios.EsperarLectura().Result.Ok);
            pantalla.PlanVista.PulsarContinuar();
            Assert.AreEqual(EstadoParada.Saltada, pantalla.Recorrido.EstadoDe("llega-despues"));
            Assert.AreEqual("bar-pepe", pantalla.Ficha.Lugar.Id);
        }

        [Test]
        public void Recorrido_TalkBack_FilasConEstado_Y_BotonesDeRuta()
        {
            AccesibilidadPantalla.LectorForzado = () => true;
            using var plan = AbrirRecorrido();
            pantalla.SinConexionPlan = () => true;
            pantalla.AbrirPlan();
            var r = pantalla.Accesibilidad.Recorrido();
            CollectionAssert.Contains(r, "Empezar ruta");
            CollectionAssert.Contains(r, "Sin conexión: la ruta será aproximada, por las calles guardadas.");
            CollectionAssert.Contains(r, "Coche");
            CollectionAssert.Contains(r, "A pie");
            pantalla.CerrarPlan();
            RecorrerLaActual(BarPepe);
            AccesibilidadPantalla.LectorForzado = () => true;
            pantalla.AbrirPlan();
            r = pantalla.Accesibilidad.Recorrido();
            Assert.IsTrue(r.Any(x => x.StartsWith("Parada 1 de 2, Bar Pepe") && x.EndsWith(", hecha")), string.Join(" | ", r));
            Assert.IsTrue(r.Any(x => x.StartsWith("Parada 2 de 2, Otro Bar") && x.EndsWith(", ahora")));
            CollectionAssert.Contains(r, "Continuar plan: Otro Bar");
            CollectionAssert.Contains(r, "Terminar el plan");
            CollectionAssert.Contains(r, "Siguiente: Otro Bar");
        }

        [Test]
        public void Plan_Gasto_FuenteAl200_ElCostePasaDebajoDelNombreAunqueLaEscalaCambieConLaTarjetaAbierta()
        {
            var lugares = new[] { BarGasto };
            var plan = new Plan(2, new[] { Parada.DeLugar("bar-gasto") });
            var t = new TarjetaPlan(() => { }, T);
            t.Poner(plan, p => DatosGasto(p, lugares), GastoDe(plan, lugares));
            Assert.IsFalse(t.Filas[0].Coste.parent.ClassListContains("plan-parada__coste--debajo"), "Con letra normal el coste va a la derecha.");
            EscalaFuente.Forzada = () => 2f;
            t.AjustarEscala();
            Assert.IsTrue(t.Filas[0].Coste.parent.ClassListContains("plan-parada__coste--debajo"), "Con la letra al 200 % el coste pasa debajo del nombre y no le quita ancho.");
            Assert.AreSame(t.Filas[0].Nombre.parent, t.Filas[0].Coste.parent.parent);
        }

        [Test]
        public void Recorrido_FuenteAl200_EnRecorrido_NoSeSolapan()
        {
            EscalaFuente.Forzada = () => 2f;
            using var plan = AbrirRecorrido();
            RecorrerLaActual(BarPepe);
            pantalla.AbrirPlan();
            var t = pantalla.PlanVista;
            Assert.IsTrue(t.Filas[0].Etiqueta.ClassListContains("plan-parada__etiqueta--debajo"), "Con letra grande la etiqueta pasa debajo.");
            Assert.IsTrue(SeVe(t.Continuar));
            Assert.AreEqual(2, t.Filas.Count);
        }

        AlmacenEnMemoria almacenPlan() => (AlmacenEnMemoria)cuentas.Almacen;
    }
}
