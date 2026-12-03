using System;
using System.Collections;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using PriceMap.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.Arranque
{
    public partial class CapturaPruebas
    {
        /// <summary>
        /// Historia 9.1, capturas «plan-ficha» (la ficha sin plan), «plan-ficha-en-plan» (con el toast), «plan-chip» (el botón
        /// «Plan · N paradas»), «plan-tarjeta» (filas B, una abierta), «plan-punto» (punto renombrable), «plan-huerfana»,
        /// «plan-oscuro» y «plan-200». El plan es inventado y se vacía al terminar.
        /// </summary>
        IEnumerator Plan()
        {
            var plan = pantalla?.Cuentas?.Plan;
            if (pantalla?.Capa == null || pantalla.Ficha == null || plan == null || cuentasCaptura == null || almacenCaptura == null || tema == null)
            { Debug.LogError("PriceMap: faltan la ficha o el plan para capturar «plan»."); yield break; }
            PonerTipoCaptura(true);
            cuentasCaptura.Poner(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana);
            yield return new WaitForSeconds(0.8f);
            var lugares = pantalla.Capa.Marcadores.Select(m => m.Lugar).Where(l => !l.Publico).Take(3).ToList();
            if (lugares.Count < 2) { Debug.LogError("PriceMap: «plan» necesita al menos dos lugares."); yield break; }
            var temaAntes = tema.Actual;
            void Revisar(string caso)
            {
                var tarjeta = pantalla.PlanVista;
                if (tarjeta == null) { Debug.LogError($"PriceMap: plan ({caso}): la tarjeta no sale."); return; }
                int malos = 0; string ejemplo = "-";
                int textos = RevisarTextos(tarjeta, m => { malos++; if (ejemplo == "-") ejemplo = m; });
                Debug.Log($"PriceMap: plan ({caso}): {textos} textos; mal {malos} ({ejemplo}); TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
                if (malos > 0) Debug.LogError($"PriceMap: plan ({caso}) tiene {malos} fallos: {ejemplo}");
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                plan.Vaciar();
                yield return new WaitForSeconds(0.4f);
                pantalla.AbrirFicha(lugares[0]);
                yield return new WaitForSeconds(1f);
                if (pantalla.Ficha.AnadirPlan == null || pantalla.Ficha.FilaPlan?.style.display.value != DisplayStyle.Flex)
                    Debug.LogError("PriceMap: plan: la ficha no enseña «Añadir al plan».");
                SolapesFicha("plan-ficha");
                yield return Capturar("plan-ficha");

                pantalla.Ficha.AnadirPlan.Pulsar();
                yield return new WaitForSeconds(0.6f);
                if (!plan.Hay) Debug.LogError("PriceMap: «Añadir al plan» no añade.");
                SolapesFicha("plan-ficha-en-plan");
                yield return Capturar("plan-ficha-en-plan");
                pantalla.CerrarFicha();

                // Un segundo lugar, un punto libre y una parada huérfana
                plan.Anadir(Parada.DeLugar(lugares[1].Id));
                plan.Anadir(Parada.DePunto(ReglaPlan.NuevoIdPunto(), "Mirador del Barrio Alto", new Coordenada(36.7770, -6.3520), ""));
                plan.Anadir(Parada.DeLugar("lugar-que-ya-no-existe"));
                plan.Personas(4);
                yield return new WaitForSeconds(0.8f);
                yield return Capturar("plan-chip");

                pantalla.AbrirPlan();
                yield return new WaitForSeconds(0.8f);
                var tarjeta = pantalla.PlanVista;
                if (tarjeta == null) { Debug.LogError("PriceMap: plan: «Plan» no abre la tarjeta."); yield break; }
                tarjeta.TocarFila(2);
                yield return new WaitForSeconds(0.5f);
                Revisar("tarjeta");
                yield return Capturar("plan-tarjeta");

                tarjeta.TocarFila(3);
                yield return new WaitForSeconds(0.5f);
                yield return Capturar("plan-punto");

                tarjeta.TocarFila(4);
                yield return new WaitForSeconds(0.5f);
                yield return Capturar("plan-huerfana");

                tema.Alternar();
                yield return new WaitForSeconds(1f);
                yield return Capturar("plan-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(0.6f);

                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                yield return new WaitForSeconds(0.8f);
                Revisar("200");
                yield return Capturar("plan-200");
                RestaurarAnchoYFuente();
            }
            finally
            {
                if (pantalla.PlanAbierto) pantalla.CerrarPlan();
                pantalla.CerrarFicha();
                plan.Vaciar();
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }

        /// <summary>
        /// Historia 9.2, capturas «plan-gasto» (mezcla hostelería + entradas + pista, 4 personas, una fila abierta con el desglose),
        /// «plan-gasto-oscuro», «plan-gasto-avisos» (sin precio y «desde»), «plan-gasto-abierto» («o más») y «plan-gasto-200».
        /// Los lugares con precio son inventados (se suman como altas y se quitan al terminar).
        /// </summary>
        IEnumerator PlanGasto()
        {
            var plan = pantalla?.Cuentas?.Plan;
            var lugaresServicio = typeof(PantallaMapa).GetField("lugaresPreguntas",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(pantalla) as ServicioLugares;
            if (pantalla?.Capa == null || plan == null || lugaresServicio == null || cuentasCaptura == null || almacenCaptura == null || tema == null)
            { Debug.LogError("PriceMap: faltan el plan o los lugares para capturar «PlanGasto»."); yield break; }
            PonerTipoCaptura(true);
            cuentasCaptura.Poner(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana);
            yield return new WaitForSeconds(0.8f);
            var centro = pantalla.Capa.Marcadores.Select(m => m.Lugar).First(l => !l.Publico).Posicion;
            var hoy = DateTime.UtcNow.Date.AddDays(-2);
            Concepto C(string id, string nombre, string unidad, ValorPrecio v, Plantilla pl) =>
                new Concepto(id, "", nombre, unidad, new FuentesPrecio(pl, new PrecioWeb(v, "https://ejemplo.es/precios", hoy)));
            Lugar L(string id, string nombre, string tipo, Plantilla pl, params Concepto[] cs) =>
                new Lugar(id, nombre, tipo, pl, centro, conceptos: cs);
            var bar = L("captura-bar", "Bar Pepe", "Bar", Plantilla.Hosteleria, C("gasto-persona", "Gasto por persona", "persona", ValorPrecio.Rango(1000, 2000), Plantilla.Hosteleria));
            var cueva = L("captura-cueva", "Cueva de los Bandidos", "Ocio", Plantilla.Ocio,
                C("entrada", "Entrada", "persona", ValorPrecio.Fijo(800), Plantilla.Ocio), C("guiada", "Visita guiada", "visita", ValorPrecio.Fijo(1200), Plantilla.Ocio));
            var pistas = L("captura-pistas", "Pistas Sanlúcar", "Pista", Plantilla.Ocio, C("pista", "Pista", "hora de pista", ValorPrecio.Fijo(2000), Plantilla.Ocio));
            var gim = L("captura-gim", "Gimnasio Fit", "Gimnasio", Plantilla.ServicioLocal, C("cuota", "Cuota", "persona", ValorPrecio.Desde(1500), Plantilla.ServicioLocal));
            var vacio = L("captura-vacio", "Bar Pepe 2", "Bar", Plantilla.Hosteleria);
            var marisqueria = L("captura-marisqueria", "Marisquería La Playa", "Restaurante", Plantilla.Hosteleria,
                C("gasto-persona", "Gasto por persona", "persona", ValorPrecio.Rango(5000, null), Plantilla.Hosteleria));
            lugaresServicio.PonerAltas(new[] { bar, cueva, pistas, gim, vacio, marisqueria });
            var temaAntes = tema.Actual;
            void Revisar(string caso)
            {
                var tarjeta = pantalla.PlanVista;
                if (tarjeta == null) { Debug.LogError($"PriceMap: PlanGasto ({caso}): la tarjeta no sale."); return; }
                int malos = 0; string ejemplo = "-";
                int textos = RevisarTextos(tarjeta, m => { malos++; if (ejemplo == "-") ejemplo = m; });
                Debug.Log($"PriceMap: PlanGasto ({caso}): {textos} textos; mal {malos} ({ejemplo}); total {tarjeta.TotalImporte.text}; avisos {tarjeta.Avisos.Count}; TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
                if (malos > 0) Debug.LogError($"PriceMap: PlanGasto ({caso}) tiene {malos} fallos: {ejemplo}");
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                plan.Vaciar();
                yield return new WaitForSeconds(0.4f);
                plan.Anadir(Parada.DeLugar(bar.Id));
                plan.Anadir(Parada.DeLugar(cueva.Id));
                plan.Anadir(Parada.DeLugar(pistas.Id));
                plan.AlternarConcepto(cueva.Id, "entrada");
                plan.Personas(4);
                yield return new WaitForSeconds(0.6f);
                pantalla.AbrirPlan();
                yield return new WaitForSeconds(0.8f);
                var tarjeta = pantalla.PlanVista;
                if (tarjeta == null) { Debug.LogError("PriceMap: PlanGasto: «Plan» no abre la tarjeta."); yield break; }
                tarjeta.TocarFila(2);
                yield return new WaitForSeconds(0.5f);
                tarjeta.Lista.scrollOffset = new Vector2(0f, 100000f);
                yield return new WaitForSeconds(0.3f);
                Revisar("mezcla");
                if (tarjeta.TotalImporte.text.Replace('\u00A0', ' ') != "Entre 92 y 132 €") Debug.LogError("PriceMap: PlanGasto: el total de la mezcla no es 92–132: " + tarjeta.TotalImporte.text);
                yield return Capturar("plan-gasto");

                tema.Alternar();
                yield return new WaitForSeconds(1f);
                yield return Capturar("plan-gasto-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(0.6f);

                // Sin precio y «desde»
                plan.Vaciar();
                pantalla.CerrarPlan();
                yield return new WaitForSeconds(0.4f);
                plan.Anadir(Parada.DeLugar(bar.Id));
                plan.Anadir(Parada.DePunto(ReglaPlan.NuevoIdPunto(), "Mirador del Barrio Alto", new Coordenada(36.7770, -6.3520), ""));
                plan.Anadir(Parada.DeLugar(gim.Id));
                plan.Anadir(Parada.DeLugar(vacio.Id));
                plan.Personas(4);
                yield return new WaitForSeconds(0.6f);
                pantalla.AbrirPlan();
                yield return new WaitForSeconds(0.8f);
                pantalla.PlanVista.Lista.scrollOffset = new Vector2(0f, 100000f);
                yield return new WaitForSeconds(0.3f);
                Revisar("avisos");
                yield return Capturar("plan-gasto-avisos");

                // Tramo abierto
                plan.Vaciar();
                pantalla.CerrarPlan();
                yield return new WaitForSeconds(0.4f);
                plan.Anadir(Parada.DeLugar(marisqueria.Id));
                plan.Anadir(Parada.DeLugar(pistas.Id));
                plan.Personas(2);
                yield return new WaitForSeconds(0.6f);
                pantalla.AbrirPlan();
                yield return new WaitForSeconds(0.8f);
                Revisar("abierto");
                yield return Capturar("plan-gasto-abierto");

                // 200 % con los avisos (el caso más largo)
                plan.Vaciar();
                pantalla.CerrarPlan();
                yield return new WaitForSeconds(0.4f);
                plan.Anadir(Parada.DeLugar(bar.Id));
                plan.Anadir(Parada.DePunto(ReglaPlan.NuevoIdPunto(), "Mirador del Barrio Alto", new Coordenada(36.7770, -6.3520), ""));
                plan.Anadir(Parada.DeLugar(gim.Id));
                plan.Anadir(Parada.DeLugar(vacio.Id));
                plan.Personas(4);
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                yield return new WaitForSeconds(0.6f);
                pantalla.AbrirPlan();
                yield return new WaitForSeconds(0.8f);
                pantalla.PlanVista.Lista.scrollOffset = new Vector2(0f, 100000f);
                yield return new WaitForSeconds(0.3f);
                Revisar("200");
                yield return Capturar("plan-gasto-200");
                pantalla.PlanVista.Lista.scrollOffset = Vector2.zero;
                yield return new WaitForSeconds(0.3f);
                yield return Capturar("plan-gasto-200-filas");
                RestaurarAnchoYFuente();
            }
            finally
            {
                if (pantalla.PlanAbierto) pantalla.CerrarPlan();
                pantalla.CerrarFicha();
                plan.Vaciar();
                lugaresServicio.PonerAltas(null);
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }

        /// <summary>
        /// Historia 9.3, capturas «recorrido-empezar» (tarjeta con modo de viaje y «Empezar ruta»), «recorrido-sin-conexion»,
        /// «recorrido-en-curso» (hecha, «Ahora», «Continuar plan»), «recorrido-chip» (el chip «Plan · parada 2 de 3» con el
        /// toast «Parada 1 hecha»), «recorrido-terminado» (hoja «¡Plan terminado!»), «recorrido-oscuro» y «recorrido-200».
        /// Los lugares son inventados; la navegación no se usa (las paradas se dan por hechas a mano).
        /// </summary>
        IEnumerator Recorrido()
        {
            var plan = pantalla?.Cuentas?.Plan;
            var lugaresServicio = typeof(PantallaMapa).GetField("lugaresPreguntas",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(pantalla) as ServicioLugares;
            var recorrido = pantalla?.Recorrido;
            if (pantalla?.Capa == null || plan == null || recorrido == null || lugaresServicio == null || cuentasCaptura == null || almacenCaptura == null || tema == null)
            { Debug.LogError("PriceMap: faltan el plan o el recorrido para capturar «Recorrido»."); yield break; }
            PonerTipoCaptura(true);
            cuentasCaptura.Poner(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana);
            yield return new WaitForSeconds(0.8f);
            var centro = pantalla.Capa.Marcadores.Select(m => m.Lugar).First(l => !l.Publico).Posicion;
            var hoy = DateTime.UtcNow.Date.AddDays(-2);
            Concepto C(string id, string nombre, string unidad, ValorPrecio v, Plantilla pl) =>
                new Concepto(id, "", nombre, unidad, new FuentesPrecio(pl, new PrecioWeb(v, "https://ejemplo.es/precios", hoy)));
            Lugar L(string id, string nombre, string tipo, Plantilla pl, params Concepto[] cs) => new Lugar(id, nombre, tipo, pl, centro, conceptos: cs);
            var bar = L("captura-bar", "Bar Pepe", "Bar", Plantilla.Hosteleria, C("gasto-persona", "Gasto por persona", "persona", ValorPrecio.Rango(1000, 2000), Plantilla.Hosteleria));
            var cueva = L("captura-cueva", "Cueva de los Bandidos", "Ocio", Plantilla.Ocio, C("entrada", "Entrada", "persona", ValorPrecio.Fijo(800), Plantilla.Ocio));
            var pistas = L("captura-pistas", "Pistas Sanlúcar", "Pista", Plantilla.Ocio, C("pista", "Pista", "hora de pista", ValorPrecio.Fijo(2000), Plantilla.Ocio));
            lugaresServicio.PonerAltas(new[] { bar, cueva, pistas });
            var temaAntes = tema.Actual;
            var sinConexionAntes = pantalla.SinConexionPlan;
            void Revisar(string caso, VisualElement vista)
            {
                if (vista == null) { Debug.LogError($"PriceMap: Recorrido ({caso}): la vista no sale."); return; }
                int malos = 0; string ejemplo = "-";
                int textos = RevisarTextos(vista, m => { malos++; if (ejemplo == "-") ejemplo = m; });
                Debug.Log($"PriceMap: Recorrido ({caso}): {textos} textos; mal {malos} ({ejemplo}); TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
                if (malos > 0) Debug.LogError($"PriceMap: Recorrido ({caso}) tiene {malos} fallos: {ejemplo}");
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                pantalla.SinConexionPlan = () => false;
                recorrido.Terminar();
                plan.Vaciar();
                yield return new WaitForSeconds(0.4f);
                plan.Anadir(Parada.DeLugar(bar.Id));
                plan.Anadir(Parada.DeLugar(cueva.Id));
                plan.Anadir(Parada.DeLugar(pistas.Id));
                plan.Personas(4);
                yield return new WaitForSeconds(0.6f);
                pantalla.AbrirPlan();
                yield return new WaitForSeconds(0.8f);
                if (pantalla.PlanVista == null) { Debug.LogError("PriceMap: Recorrido: «Plan» no abre la tarjeta."); yield break; }
                if (pantalla.PlanVista.Empezar.style.display.value != DisplayStyle.Flex) Debug.LogError("PriceMap: Recorrido: no sale «Empezar ruta».");
                pantalla.PlanVista.Lista.scrollOffset = new Vector2(0f, 100000f);
                yield return new WaitForSeconds(0.3f);
                Revisar("empezar", pantalla.PlanVista);
                yield return Capturar("recorrido-empezar");

                pantalla.SinConexionPlan = () => true;
                pantalla.CerrarPlan();
                pantalla.AbrirPlan();
                pantalla.PlanVista.Lista.scrollOffset = new Vector2(0f, 100000f);
                yield return new WaitForSeconds(0.4f);
                Revisar("sin conexión", pantalla.PlanVista);
                yield return Capturar("recorrido-sin-conexion");
                pantalla.SinConexionPlan = () => false;

                // En recorrido: la primera hecha, la segunda «Ahora»
                recorrido.Empezar();
                recorrido.DarPorHecha(bar.Id);
                yield return new WaitForSeconds(0.6f);
                pantalla.PlanVista.Lista.scrollOffset = new Vector2(0f, 100000f);
                yield return new WaitForSeconds(0.3f);
                Revisar("en curso", pantalla.PlanVista);
                yield return Capturar("recorrido-en-curso");

                tema.Alternar();
                yield return new WaitForSeconds(1f);
                yield return Capturar("recorrido-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(0.6f);

                // El mapa en pausa: chip «Plan · parada 2 de 3» y el toast de la parada hecha
                pantalla.CerrarPlan();
                recorrido.Terminar();
                recorrido.Empezar();
                yield return new WaitForSeconds(0.4f);
                recorrido.DarPorHecha(bar.Id);
                yield return new WaitForSeconds(0.6f);
                if (pantalla.BotonPlanMapa == null || pantalla.BotonPlanMapa.Texto.text != "Plan · parada 2 de 3")
                    Debug.LogError("PriceMap: Recorrido: el chip no dice «parada 2 de 3»: " + pantalla.BotonPlanMapa?.Texto.text);
                yield return Capturar("recorrido-chip");

                // Fin
                recorrido.DarPorHecha(cueva.Id);
                recorrido.DarPorHecha(pistas.Id);
                yield return new WaitForSeconds(0.8f);
                Revisar("terminado", pantalla.PlanTerminadoVista);
                yield return Capturar("recorrido-terminado");
                pantalla.CerrarPlanTerminado();

                // 200 % en recorrido
                recorrido.Empezar();
                recorrido.DarPorHecha(bar.Id);
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                yield return new WaitForSeconds(0.6f);
                pantalla.AbrirPlan();
                yield return new WaitForSeconds(0.8f);
                Revisar("200", pantalla.PlanVista);
                yield return Capturar("recorrido-200");
                pantalla.PlanVista.Lista.scrollOffset = new Vector2(0f, 100000f);
                yield return new WaitForSeconds(0.3f);
                yield return Capturar("recorrido-200-botones");
                RestaurarAnchoYFuente();
            }
            finally
            {
                if (pantalla.PlanAbierto) pantalla.CerrarPlan();
                pantalla.CerrarPlanTerminado();
                pantalla.CerrarFicha();
                recorrido.Terminar();
                plan.Vaciar();
                lugaresServicio.PonerAltas(null);
                pantalla.SinConexionPlan = sinConexionAntes;
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }
    }
}
