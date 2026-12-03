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

        AlmacenEnMemoria almacenPlan() => (AlmacenEnMemoria)cuentas.Almacen;
    }
}
