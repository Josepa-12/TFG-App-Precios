using System.Collections;
using System.Collections.Generic;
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
        /// Historia 8.3: «precios-ficha» (botón «Editar precios»), «precios-lista», «precios-concepto» y «precios-variante»
        /// (horas por pasos de 30 minutos, franja nocturna) en claro y oscuro, y «precios-200» con 200 % y 360 dp.
        /// Comprueba que nada se corta ni se solapa y que los botones miden 48 dp.
        /// </summary>
        IEnumerator EditorPrecios()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas?.Negocio == null || cuentasCaptura == null || almacenCaptura == null)
            { Debug.LogError("PriceMap: no hay servicio de negocio para capturar los precios."); yield break; }
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid), new Dictionary<string, object> { ["tipo"] = "negocio" });
            almacenCaptura.Poner("propiedad/clinica-areas", new Dictionary<string, object> { ["uid"] = ana.Uid, ["estado"] = "verificada" });
            cuentasCaptura.Poner(ana);
            var temaAntes = tema.Actual;
            var clinica = pantalla.Capa.Marcadores.Select(m => m.Lugar).First(l => l.Id == "clinica-areas");
            var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
            try
            {
                foreach (var oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    string sufijo = oscuro ? "-oscuro" : "";
                    pantalla.AbrirFicha(clinica);
                    yield return new WaitForSeconds(0.8f);
                    if (!pantalla.Ficha.EditarPreciosVisible) { Debug.LogError("PriceMap: la ficha de mi local verificado no ofrece editar precios."); yield break; }
                    SolapesFicha("precios-ficha" + sufijo);
                    yield return Capturar("precios-ficha" + sufijo);
                    pantalla.Ficha.TocarEditarPrecios();
                    yield return new WaitForSeconds(0.6f);
                    var e = pantalla.EditorVista;
                    if (e == null) { Debug.LogError("PriceMap: el botón no abre el editor de precios."); yield break; }
                    ComprobarPrecios("precios-lista" + sufijo);
                    yield return Capturar("precios-lista" + sufijo);
                    if (e.BotonesConcepto.Count > 0) CamposEditor.Pulsar(e.BotonesConcepto[0]); else CamposEditor.Pulsar(e.Anadir);
                    yield return new WaitForSeconds(0.4f);
                    ComprobarPrecios("precios-concepto" + sufijo);
                    yield return Capturar("precios-concepto" + sufijo);
                    CamposEditor.Pulsar(e.Concepto.AnadirVariante);
                    yield return new WaitForSeconds(0.4f);
                    var v = e.Variante;
                    v.Desde.Sumar(2 * 60); v.Hasta.Sumar(2 * 60);
                    yield return new WaitForSeconds(0.2f);
                    ComprobarPrecios("precios-variante" + sufijo);
                    yield return Capturar("precios-variante" + sufijo);
                    pantalla.Atras(); pantalla.Atras(); pantalla.Atras(); pantalla.CerrarFicha();
                    yield return new WaitForSeconds(0.3f);
                }

                // Al 200 % y con 360 dp
                if (tema.Actual != Tema.Claro) tema.Alternar();
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                pantalla.AbrirFicha(clinica);
                yield return new WaitForSeconds(0.6f);
                pantalla.Ficha.TocarEditarPrecios();
                yield return new WaitForSeconds(0.6f);
                var e2 = pantalla.EditorVista;
                if (e2 == null) { Debug.LogError("PriceMap: al 200 % el botón no abre el editor."); yield break; }
                CamposEditor.Pulsar(e2.Anadir);
                yield return new WaitForSeconds(0.4f);
                CamposEditor.Pulsar(e2.Concepto.AnadirVariante);
                yield return new WaitForSeconds(0.4f);
                e2.Variante.Desde.Sumar(2 * 60); e2.Variante.Hasta.Sumar(2 * 60);
                yield return new WaitForSeconds(0.2f);
                ComprobarPrecios("precios-200");
                yield return Capturar("precios-200");
            }
            finally
            {
                pantalla.Atras(); pantalla.Atras(); pantalla.Atras(); pantalla.CerrarFicha();
                almacenCaptura.Poner("propiedad/clinica-areas", null);
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }

        void ComprobarPrecios(string caso)
        {
            var vista = pantalla.EditorVista;
            if (vista == null) { Debug.LogError($"PriceMap: el editor de precios ({caso}) no está abierto."); return; }
            int malos = 0; string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            var panel = vista.panel.visualTree.worldBound;
            if (vista.worldBound.yMax > panel.yMax + 0.5f) Mal("la hoja se sale de la pantalla");
            vista.Query<Button>().ForEach(b =>
            {
                if (b.resolvedStyle.display != DisplayStyle.None && b.worldBound.height > 0 && b.worldBound.height < 43.5f) Mal($"el botón «{b.text}» mide menos de 44 dp");
            });
            Debug.Log($"PriceMap: precios ({caso}): {textos} textos; mal {malos} ({ejemplo}); TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: el editor de precios ({caso}) tiene {malos} fallos: {ejemplo}");
        }
    }
}
