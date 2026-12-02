using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PriceMap.Adaptadores.Firebase;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using PriceMap.Vectorial;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.Arranque
{
    public partial class CapturaPruebas
    {

        IEnumerator Preguntas()
        {
            if (pantalla?.Cuentas == null || pantalla.Capa == null || cuentasCaptura == null || almacenCaptura == null || tema == null)
            { Debug.LogError("PriceMap: faltan pantalla, cuentas, almacén, capa o tema en la captura de preguntas."); yield break; }
            PonerTipoCaptura(true); cuentasCaptura.Poner(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana);
            var servicio = pantalla.Cuentas?.Visitas; var aportes = pantalla.Cuentas?.Aportes;
            if (servicio == null || aportes == null || pantalla.Cuentas.Usuario == null)
            { Debug.LogError("PriceMap: faltan los servicios de preguntas en la captura."); yield break; }
            var campo = typeof(PantallaMapa).GetField("lugaresPreguntas", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var lugares = campo?.GetValue(pantalla) as ServicioLugares;
            var campoIndice = typeof(ServicioLugares).GetField("porId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var indice = lugares == null ? null : campoIndice?.GetValue(lugares) as Dictionary<string, Lugar>;
            if (indice == null)
            { Debug.LogError("PriceMap: faltan los campos de lugares en la captura de preguntas."); yield break; }
            var lugaresPendientes = pantalla.Capa.Marcadores.Select(m => m.Lugar).Where(l => !l.Publico).Take(3).ToArray();
            if (lugaresPendientes.Length < 3)
            { Debug.LogError("PriceMap: faltan lugares para la captura de pendientes."); yield break; }
            var rutasPendientes = new List<string>();
            void PonerPendientes(int cantidad)
            {
                foreach (var pendiente in rutasPendientes) almacenCaptura.Poner(pendiente, null);
                rutasPendientes.Clear();
                for (int i = 0; i < cantidad; i++)
                {
                    var creado = DateTime.UtcNow.AddHours(-2 - i);
                    var pendiente = new Visita(lugaresPendientes[i].Id, creado, EstadoVisita.Pendiente);
                    var documento = ServicioVisitas.Coleccion(pantalla.Cuentas.Usuario.Uid) + "/" + pendiente.Id;
                    rutasPendientes.Add(documento);
                    almacenCaptura.Poner(documento, new Dictionary<string, object> {
                        ["lugarId"] = pendiente.LugarId, ["estado"] = "pendiente", ["creado"] = creado, ["aporteHecho"] = false });
                }
            }
            FuentesPrecio Fuente(int precio) => new FuentesPrecio(Plantilla.ServicioLocal, new PrecioWeb(ValorPrecio.Fijo(precio), "https://ejemplo.es", DateTime.UtcNow));
            var lugar = new Lugar("preguntas-captura", "Clínica Areas", "Clínica", Plantilla.ServicioLocal, PantallaMapa.VistaInicial, conceptos: new[] {
                new Concepto("sesion", "", "Sesión de fisioterapia", "sesión", Fuente(4000), new[] {
                    new Variante("sesion@con-bono", CondicionVariante.DeCliente("con-bono"), Fuente(3500)) }),
                new Concepto("consulta", "", "Primera consulta", "consulta", new FuentesPrecio(Plantilla.ServicioLocal)) });
            indice[lugar.Id] = lugar;
            var visita = new Visita(lugar.Id, DateTime.UtcNow.AddHours(-2), EstadoVisita.Pendiente);
            string ruta = ServicioVisitas.Coleccion(pantalla.Cuentas.Usuario.Uid) + "/" + visita.Id;
            void Abrir()
            {
                almacenCaptura.Poner(ruta, new Dictionary<string, object> { ["lugarId"] = lugar.Id, ["estado"] = "pendiente", ["creado"] = visita.Creado.Value, ["aporteHecho"] = false });
                servicio.AbrirPregunta(visita.Id);
            }
            // 4.6: un bar (hostelería) con su visita para el paso de los tramos.
            var bar = new Lugar("tramos-captura", "Bar Cachón", "Bar", Plantilla.Hosteleria, PantallaMapa.VistaInicial);
            indice[bar.Id] = bar;
            var visitaBar = new Visita(bar.Id, DateTime.UtcNow.AddHours(-2), EstadoVisita.Pendiente);
            string rutaBar = ServicioVisitas.Coleccion(pantalla.Cuentas.Usuario.Uid) + "/" + visitaBar.Id;
            void AbrirBar()
            {
                almacenCaptura.Poner(rutaBar, new Dictionary<string, object> { ["lugarId"] = bar.Id, ["estado"] = "pendiente", ["creado"] = visitaBar.Creado.Value, ["aporteHecho"] = false });
                servicio.AbrirPregunta(visitaBar.Id);
            }
            // 4.7b: un sitio de servicios sin conceptos, con sugeridos del catálogo.
            var pionero = new Lugar("pionero-captura", "ChemaBarber", "Barbería", Plantilla.ServicioLocal, PantallaMapa.VistaInicial);
            indice[pionero.Id] = pionero;
            var visitaPionero = new Visita(pionero.Id, DateTime.UtcNow.AddHours(-2), EstadoVisita.Pendiente);
            string rutaPionero = ServicioVisitas.Coleccion(pantalla.Cuentas.Usuario.Uid) + "/" + visitaPionero.Id;
            void AbrirPionero()
            {
                almacenCaptura.Poner(rutaPionero, new Dictionary<string, object> { ["lugarId"] = pionero.Id, ["estado"] = "pendiente", ["creado"] = visitaPionero.Creado.Value, ["aporteHecho"] = false });
                servicio.AbrirPregunta(visitaPionero.Id);
            }
            // 4.10c: aportes públicos de «Sesión de fisioterapia» (42 € ×3, 40 € ×2, 38 €, 45 €) solo durante su captura
            var rutasPastillas = new List<string>();
            void PonerAportesPastillas(bool poner)
            {
                foreach (var r in rutasPastillas) almacenCaptura.Poner(r, null);
                rutasPastillas.Clear();
                if (!poner) return;
                int[] importes = { 4200, 4200, 4200, 4000, 4000, 3800, 4500 };
                for (int i = 0; i < importes.Length; i++)
                {
                    string r = AportesPublicosAlmacen.Coleccion(lugar.Id) + "/pastilla" + i;
                    rutasPastillas.Add(r);
                    almacenCaptura.Poner(r, new Dictionary<string, object> { ["lugarId"] = lugar.Id, ["conceptoId"] = "sesion",
                        ["forma"] = "fijo", ["importeCent"] = importes[i], ["creado"] = DateTime.UtcNow.AddDays(-1 - i) });
                }
            }
            try
            {
                foreach (bool oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    string sufijo = oscuro ? "-oscuro" : "";
                    PonerPendientes(1);
                    yield return new WaitForSeconds(.5f); yield return Capturar("preguntas-una" + sufijo);
                    pantalla.AbrirPendientes();
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta" + sufijo);
                    pantalla.Atras(); PonerPendientes(3);
                    yield return new WaitForSeconds(.5f); yield return Capturar("preguntas-tres" + sufijo);
                    pantalla.AbrirPendientes();
                    yield return new WaitForSeconds(.5f); yield return Capturar("preguntas-lista" + sufijo);
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("preguntas-lista-200" + sufijo);
                    var lista = pantalla.PendientesVista;
                    lista.Lista.ScrollTo(lista.Nota); yield return new WaitForSeconds(.3f);
                    if (lista.Nota.worldBound.yMax > lista.Lista.contentViewport.worldBound.yMax + 1f)
                        Debug.LogError("PriceMap: no se puede alcanzar el final de pendientes al 200 %.");
                    yield return Capturar("preguntas-lista-200-final" + sufijo);
                    pantalla.Atras(); RestaurarAnchoYFuente(); PonerPendientes(0);
                    Abrir(); yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-has-ido" + sufijo);
                    aportes.HasIdo(true); yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-que-usaste" + sufijo);
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-que-usaste-200" + sufijo);
                    var vista = pantalla.PreguntaVista; var ultimo = vista.Botones.Last().boton;
                    vista.Contenido.ScrollTo(ultimo); yield return new WaitForSeconds(.3f);
                    if (ultimo.worldBound.yMax > vista.Contenido.contentViewport.worldBound.yMax + 1f) Debug.LogError("PriceMap: final de opciones inaccesible al 200 %.");
                    yield return Capturar("pregunta-que-usaste-200-final" + sufijo); RestaurarAnchoYFuente();
                    aportes.Elegir("sesion"); yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-te-costo" + sufijo);
                    aportes.OtroPrecio(); yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-otro-precio" + sufijo);
                    // 4.10c: aportes inventados solo en la captura → pastillas encima de la regla; se toca la primera (en
                    // oscuro, 40 €: cuenta también el 40 € que confirmó la vuelta en claro)
                    PonerAportesPastillas(true); yield return new WaitForSeconds(.8f);
                    var conPastillas = pantalla.PreguntaVista;
                    if (conPastillas?.Pastillas.Count != 3) Debug.LogError("PriceMap: el paso «otro precio» no tiene tres pastillas.");
                    else
                    {
                        conPastillas.ElegirPastilla(0); yield return new WaitForSeconds(.3f);
                        if (conPastillas.Aviso.worldBound.yMax > conPastillas.RotuloPastillas.worldBound.yMin + 1f
                            || conPastillas.RotuloPastillas.worldBound.yMax > conPastillas.FilaPastillas.worldBound.yMin + 1f
                            || conPastillas.FilaPastillas.worldBound.yMax > conPastillas.Regla.worldBound.yMin + 1f)
                            Debug.LogError("PriceMap: las pastillas se solapan con el texto de ayuda o con la regla.");
                        if (conPastillas.Pastillas.Any(p => p.worldBound.height < 44f - .5f)) Debug.LogError("PriceMap: pastilla menor de 44 dp.");
                        if (!conPastillas.PastillaElegida(0) || conPastillas.Valor != conPastillas.Aportados[0].ImporteCent)
                            Debug.LogError("PriceMap: tocar la pastilla no pone su importe.");
                    }
                    yield return Capturar("pregunta-pastillas" + sufijo);
                    PonerAportesPastillas(false); yield return new WaitForSeconds(.3f);
                    var precio = pantalla.PreguntaVista;
                    precio.EditarPrecio(); precio.Campo.value = "14,5";
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-otro-precio-teclado" + sufijo);
                    precio.Campo.value = "0";
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-otro-precio-aviso" + sufijo);
                    precio.Campo.value = "14,5"; precio.TerminarEdicion();
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-otro-precio-200" + sufijo);
                    precio.Contenido.ScrollTo(precio.Enviar); yield return new WaitForSeconds(.3f);
                    if (precio.Enviar.worldBound.yMax > precio.Contenido.contentViewport.worldBound.yMax + 1f)
                        Debug.LogError("PriceMap: Enviar precio inaccesible al 200 %.");
                    yield return Capturar("pregunta-otro-precio-200-final" + sufijo);
                    RestaurarAnchoYFuente(); aportes.Atras();
                    var envio = aportes.Confirmar(); yield return new WaitUntil(() => envio.IsCompleted);
                    yield return new WaitForSeconds(.8f); yield return Capturar("pregunta-gracias" + sufijo);
                    pantalla.RecompensaVista?.Cerrar();
                    // XP previa al envío: la cuenta se actualiza al confirmar el lote.
                    almacenCaptura.Poner("usuarios/" + pantalla.Cuentas.Usuario.Uid, new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = 140L });
                    Abrir(); aportes.HasIdo(true); aportes.Elegir("sesion");
                    envio = aportes.Confirmar(); yield return new WaitUntil(() => envio.IsCompleted);
                    yield return new WaitForSeconds(.8f); yield return Capturar("recompensa-nivel" + sufijo);
                    pantalla.RecompensaVista?.Cerrar();
                    // Se deja el lote sin respuesta hasta después de la captura sin conexión.
                    var pendienteRecompensa = new System.Threading.Tasks.TaskCompletionSource<Resultado<bool>>();
                    almacenCaptura.ResponderLote = () => pendienteRecompensa.Task;
                    Abrir(); aportes.HasIdo(true); aportes.Elegir("sesion");
                    envio = aportes.Confirmar(); yield return new WaitUntil(() => envio.IsCompleted);
                    yield return new WaitForSeconds(.8f); yield return Capturar("recompensa-sin-conexion" + sufijo);
                    pantalla.RecompensaVista?.Cerrar(); pendienteRecompensa.SetResult(Resultado<bool>.Exito(true));
                    almacenCaptura.ResponderLote = null;
                    foreach (var escritura in almacenCaptura.Escrituras.Where(e => e.ruta.StartsWith(AportesPublicosAlmacen.Coleccion(pionero.Id) + "/")).ToArray())
                        almacenCaptura.Poner(escritura.ruta, null);
                    AbrirPionero(); aportes.HasIdo(true);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-pionero" + sufijo);
                    var pioneroVista = pantalla.PreguntaVista;
                    if (pioneroVista == null || pioneroVista.Sugeridos.Count == 0 || aportes.Flujo?.Paso != PasoPregunta.Pionero)
                    {
                        Debug.LogError("PriceMap: faltan sugeridos o la hoja de pionero no está en Pionero.");
                    }
                    else
                    {
                        EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                        EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                        yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-pionero-lista-200" + sufijo);
                        var ultimoPionero = pioneroVista.Sugeridos.Last();
                        pioneroVista.Contenido.ScrollTo(ultimoPionero); yield return new WaitForSeconds(.3f);
                        if (ultimoPionero.worldBound.yMax > pioneroVista.Contenido.contentViewport.worldBound.yMax + 1f)
                            Debug.LogError("PriceMap: último sugerido pionero inaccesible al 200 %.");
                        yield return Capturar("pregunta-pionero-lista-200-final" + sufijo); RestaurarAnchoYFuente();
                        aportes.ElegirSugerido(aportes.Flujo.Sugeridos[0].Id); yield return new WaitForSeconds(.5f);
                    yield return Capturar("pregunta-pionero-precio" + sufijo);
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-pionero-200" + sufijo);
                    var pioneroEnviar = pantalla.PreguntaVista.Enviar;
                    pantalla.PreguntaVista.Contenido.ScrollTo(pioneroEnviar); yield return new WaitForSeconds(.3f);
                    if (pioneroEnviar.worldBound.yMax > pantalla.PreguntaVista.Contenido.contentViewport.worldBound.yMax + 1f)
                        Debug.LogError("PriceMap: Enviar precio pionero inaccesible al 200 %.");
                    yield return Capturar("pregunta-pionero-200-final" + sufijo); RestaurarAnchoYFuente();
                    var envioPionero = aportes.EnviarOtro(1400); yield return new WaitUntil(() => envioPionero.IsCompleted);
                    if (pantalla.RecompensaVista == null)
                        Debug.LogError("PriceMap: falta la recompensa del pionero.");
                    yield return new WaitForSeconds(.8f); yield return Capturar("pregunta-pionero-gracias" + sufijo);
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("recompensa-200" + sufijo);
                    var premio = pantalla.RecompensaVista;
                    if (premio != null)
                    {
                        premio.Contenido.ScrollTo(premio.Xp); yield return new WaitForSeconds(.3f);
                        if (premio.Contenido.worldBound.yMax > premio.Volver.worldBound.yMin + 1f)
                            Debug.LogError("PriceMap: la recompensa se solapa con Volver al mapa al 200 %.");
                        yield return Capturar("recompensa-200-final" + sufijo);
                        premio.Cerrar();
                    }
                    RestaurarAnchoYFuente();
                    }
                    Abrir(); aportes.HasIdo(true); aportes.Elegir("sesion");
                    almacenCaptura.ResponderLote = () => System.Threading.Tasks.Task.FromResult(Resultado<bool>.Fallo(ErroresServidor.SinPermiso));
                    envio = aportes.Confirmar(); yield return new WaitUntil(() => envio.IsCompleted);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-caducada" + sufijo);
                    aportes.MasTarde(); almacenCaptura.ResponderLote = null;
                    AbrirBar(); aportes.HasIdo(true);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-tramos" + sufijo);
                    var tramos = pantalla.PreguntaVista;
                    if (tramos?.Tramos.Count != 5) Debug.LogError("PriceMap: faltan los tramos de hostelería.");
                    EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                    EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-tramos-200" + sufijo);
                    var ultimoTramo = pantalla.PreguntaVista.Tramos.Last();
                    pantalla.PreguntaVista.Contenido.ScrollTo(ultimoTramo); yield return new WaitForSeconds(.3f);
                    if (ultimoTramo.worldBound.yMax > pantalla.PreguntaVista.Contenido.contentViewport.worldBound.yMax + 1f)
                        Debug.LogError("PriceMap: último tramo inaccesible al 200 %.");
                    yield return Capturar("pregunta-tramos-200-final" + sufijo); RestaurarAnchoYFuente();
                    var lote = new System.Threading.Tasks.TaskCompletionSource<Resultado<bool>>();
                    almacenCaptura.ResponderLote = () => lote.Task;
                    var envioTramo = aportes.ElegirTramo(2);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-tramos-enviando" + sufijo);
                    lote.SetResult(Resultado<bool>.Exito(true));
                    yield return new WaitUntil(() => envioTramo.IsCompleted);
                    yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-valorar" + sufijo);
                    var valoracion = pantalla.PreguntaVista;
                    valoracion.Puntuar("calidad", 4); valoracion.Puntuar("servicio", 5);
                    if (!oscuro)
                    {
                        yield return new WaitForSeconds(.3f); yield return Capturar("pregunta-valorar-puntuada");
                        EscalaFuente.Forzada = () => 2f; CambiarAnchoPanel(360f);
                        EscalaFuente.Aplicar(pantalla.GetComponent<UIDocument>().rootVisualElement, 2f);
                        yield return new WaitForSeconds(.5f); yield return Capturar("pregunta-valorar-200");
                        valoracion.Contenido.ScrollTo(valoracion.MasTarde); yield return new WaitForSeconds(.3f);
                        if (valoracion.MasTarde.worldBound.yMax > valoracion.Contenido.contentViewport.worldBound.yMax + 1f)
                            Debug.LogError("PriceMap: Saltar valoración inaccesible al 200 %.");
                        yield return Capturar("pregunta-valorar-200-final"); RestaurarAnchoYFuente();
                    }
                    almacenCaptura.ResponderLote = null; aportes.MasTarde(); pantalla.RecompensaVista?.Cerrar();
                }
            }
            finally
            {
                PonerAportesPastillas(false);
                pantalla.RecompensaVista?.Cerrar();
                aportes.MasTarde(); almacenCaptura.ResponderLote = null; almacenCaptura.Poner(ruta, null);
                almacenCaptura.Poner(rutaBar, null); almacenCaptura.Poner(rutaPionero, null); indice.Remove(bar.Id); indice.Remove(pionero.Id);
                PonerPendientes(0);
                indice.Remove(lugar.Id); RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
            }
        }

        /// <summary>
        /// Historia 4.10, parte 2, capturas "ficha-clientes" (+"-oscuro") y "ficha-sugerido" (+"-oscuro"): aportes públicos
        /// en el almacén de la captura. Un bar (Bar Cachón, con una carta de prueba: ningún bar de los datos tiene conceptos)
        /// con 4 tramos («Gasto por persona», primera fila) y 3 aportes del menú; ChemaBarber con 3 aportes de «Corte de pelo».
        /// </summary>
        IEnumerator Clientes()
        {
            if (pantalla?.Capa == null || pantalla.Ficha == null || almacenCaptura == null || pantalla.AportesLugares == null)
            { Debug.LogError("PriceMap: sin ficha o sin aportes en tiempo real que capturar."); yield break; }
            var barReal = pantalla.Capa.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "bar-cachon");
            var barberia = pantalla.Capa.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "chemabarber");
            if (barReal == null || barberia == null) { Debug.LogError("PriceMap: faltan Bar Cachón o ChemaBarber."); yield break; }
            var hoy = DateTime.UtcNow;
            var bar = new Lugar(barReal.Id, barReal.Nombre, barReal.Tipo, barReal.Plantilla, barReal.Posicion, barReal.Direccion,
                conceptos: new[] { new Concepto("menu-del-dia", "", "Menú del día", "persona",
                    new FuentesPrecio(Plantilla.Hosteleria, new PrecioWeb(ValorPrecio.Fijo(1200), "https://ejemplo.es/carta", hoy.Date.AddDays(-30)))) });
            var rutas = new List<string>();
            void Aporte(string lugar, Dictionary<string, object> campos)
            {
                string ruta = AportesPublicosAlmacen.Coleccion(lugar) + "/captura" + rutas.Count;
                campos["lugarId"] = lugar;
                campos["creado"] = hoy.AddDays(-1 - rutas.Count % 5);
                rutas.Add(ruta);
                almacenCaptura.Poner(ruta, campos);
            }
            void Tramo(int min, int? max) => Aporte(bar.Id, new Dictionary<string, object>
                { ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = min, ["maxCent"] = max });
            void Fijo(string lugar, string concepto, int cent) => Aporte(lugar, new Dictionary<string, object>
                { ["conceptoId"] = concepto, ["forma"] = "fijo", ["importeCent"] = cent });
            Tramo(1000, 2000); Tramo(1000, 2000); Tramo(2000, 3000); Tramo(3000, 5000);
            Fijo(bar.Id, "menu-del-dia", 1300); Fijo(bar.Id, "menu-del-dia", 1350); Fijo(bar.Id, "menu-del-dia", 1400);
            Fijo(barberia.Id, "corte-de-pelo", 1000); Fijo(barberia.Id, "corte-de-pelo", 1200); Fijo(barberia.Id, "corte-de-pelo", 1200);
            var temaAntes = tema.Actual;
            try
            {
                foreach (var (lugar, nombre) in new[] { (bar, "ficha-clientes"), (barberia, "ficha-sugerido") })
                    foreach (var oscuro in new[] { false, true })
                    {
                        if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                        mapa.Centrar(lugar.Posicion);
                        pantalla.AbrirFicha(lugar);
                        yield return new WaitForSeconds(1f);
                        yield return new WaitForEndOfFrame();
                        var ficha = pantalla.Ficha;
                        foreach (var f in ficha.Filas)
                            Debug.Log($"PriceMap:   {nombre}: {f.Nombre.text} | {f.Precio.text} | {f.Origen.text}");
                        if (lugar == bar)
                        {
                            var primera = ficha.Filas.FirstOrDefault();
                            if (primera?.Nombre.text != Textos.T(ClavesTexto.FichaGastoPersona)
                                || primera.Origen.text != Textos.T(ClavesTexto.FichaOrigenClientes, "4"))
                                Debug.LogError("PriceMap: la primera fila del bar no es «Gasto por persona» según 4 clientes.");
                            if (ficha.Fila("menu-del-dia")?.Origen.text != Textos.T(ClavesTexto.FichaOrigenClientes, "3"))
                                Debug.LogError("PriceMap: el menú del bar no va según 3 clientes.");
                        }
                        else if (ficha.Fila("corte-de-pelo")?.Nombre.text != "Corte de pelo")
                            Debug.LogError("PriceMap: ChemaBarber no tiene la fila «Corte de pelo».");
                        SolapesFicha(nombre);
                        yield return Capturar(nombre + (oscuro ? "-oscuro" : ""));
                        pantalla.CerrarFicha();
                        yield return new WaitForSeconds(0.5f);
                    }
            }
            finally
            {
                pantalla.CerrarFicha();
                foreach (var ruta in rutas) almacenCaptura.Poner(ruta, null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }

        IEnumerator Favoritos()
        {
            PonerTipoCaptura(true);
            cuentasCaptura.Poner(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana);
            var servicio = pantalla.Cuentas.Favoritos;
            var lugares = pantalla.Capa.Marcadores.Select(m => m.Lugar).Take(5).ToArray();
            var clinica = pantalla.Capa.Marcadores.Select(m => m.Lugar).First(l => l.Id == "clinica-areas");
            foreach (var lugar in lugares) servicio.Guardar(lugar.Id);
            servicio.Guardar(clinica.Id);
            try
            {
                foreach (var oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    pantalla.AbrirFicha(clinica);
                    yield return new WaitForSeconds(0.6f);
                    SolapesFicha("favoritos");
                    if (pantalla.Ficha.BotonFavorito.worldBound.width < 48f) Debug.LogError("PriceMap: favorito menor de 48 dp.");
                    yield return Capturar("favoritos" + (oscuro ? "-oscuro" : ""));
                    pantalla.CerrarFicha(); pantalla.AbrirBuscadorConLector();
                    yield return new WaitForSeconds(0.6f);
                    var seccion = pantalla.Buscador.Favoritos;
                    if (seccion.resolvedStyle.display != DisplayStyle.Flex || !(seccion.resolvedStyle.height > 0))
                        Debug.LogError("PriceMap: la sección de favoritos no está a la vista.");
                    if (pantalla.Buscador.Favoritos.Filas.Count != 3) Debug.LogError("PriceMap: favoritos no muestra tres filas.");
                    yield return Capturar("favoritos-buscador" + (oscuro ? "-oscuro" : ""));
                    pantalla.PlegarBuscador();
                }
                var puntoFavorito = new Coordenada(clinica.Posicion.Latitud + .0001, clinica.Posicion.Longitud);
                foreach (var oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    pantalla.AbrirPunto(puntoFavorito);
                    pantalla.Ficha.PonerDireccionPunto(new Direccion("Calle Ancha, 10", "Sanlúcar de Barrameda", puntoFavorito, "Calle Ancha", "10"));
                    pantalla.Ficha.BotonFavorito.Pulsar();
                    yield return new WaitForSeconds(.6f);
                    yield return Capturar("favorito-punto-nombre" + (oscuro ? "-oscuro" : ""));
                    pantalla.Atras();
                }
                pantalla.Ficha.BotonFavorito.Pulsar();
                pantalla.NombreFavorito.Campo.value = "Casa de mamá";
                pantalla.NombreFavorito.Guardar();
                float limitePunto = Time.realtimeSinceStartup + 5f;
                yield return new WaitUntil(() => servicio.Favoritos.Any(f => f.EsPunto) || Time.realtimeSinceStartup > limitePunto);
                var guardado = servicio.Favoritos.FirstOrDefault(f => f.EsPunto);
                if (guardado == null) Debug.LogError("PriceMap: el punto favorito no se ha guardado.");
                else
                {
                    pantalla.CerrarFicha();
                    pantalla.Buscador.Favoritos.Alternar(); // todas las filas, con el punto
                    foreach (var oscuro in new[] { false, true })
                    {
                        if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                        pantalla.AbrirFavorito(new ElementoFavorito(guardado));
                        yield return new WaitForSeconds(.6f);
                        yield return Capturar("favorito-punto-ficha" + (oscuro ? "-oscuro" : ""));
                        pantalla.CerrarFicha(); pantalla.AbrirBuscadorConLector();
                        yield return new WaitForSeconds(.6f);
                        yield return Capturar("favoritos-buscador-puntos" + (oscuro ? "-oscuro" : ""));
                        pantalla.PlegarBuscador();
                    }
                    pantalla.Buscador.Favoritos.Alternar();
                }
                if (tema.Actual != Tema.Claro) tema.Alternar();
                pantalla.AbrirFicha(clinica);
                servicio.Quitar(clinica.Id);
                yield return Capturar("favoritos-quitado");
                pantalla.Toast.PulsarAccion();
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                yield return new WaitForSeconds(0.6f);
                SolapesFicha("favoritos al 200 %");
                yield return Capturar("favoritos-200");
                pantalla.CerrarFicha(); pantalla.AbrirBuscadorConLector();
                yield return new WaitForSeconds(0.6f);
                yield return Capturar("favoritos-buscador-200");
                pantalla.PlegarBuscador(); pantalla.AbrirPunto(puntoFavorito);
                pantalla.Ficha.BotonFavorito.Pulsar();
                pantalla.NombreFavorito.Campo.value = "Casa de mamá";
                yield return new WaitForSeconds(.6f);
                yield return Capturar("favorito-punto-nombre-200");
                pantalla.Atras();
            }
            finally
            {
                pantalla.CerrarFicha(); pantalla.PlegarBuscador();
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
            }
        }
    }
}
