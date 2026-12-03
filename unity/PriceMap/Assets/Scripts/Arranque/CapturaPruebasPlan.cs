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
    }
}
