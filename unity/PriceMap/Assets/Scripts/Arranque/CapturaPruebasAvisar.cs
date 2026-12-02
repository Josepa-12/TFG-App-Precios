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
        /// Historia 7.1, parte de la pantalla: «avisar-ficha(-oscuro)» (la ficha con la bandera), «avisar(-oscuro)» (la hoja con un
        /// concepto y un motivo elegidos), «avisar-toast» (tras enviar «El negocio ha cerrado») y «avisar-200» (hoja al 200 %
        /// con 360 dp). En cada una, que ningún texto se corta ni se sale, que los botones llegan a 48 dp y que «Enviar aviso»
        /// queda dentro de la pantalla. El tema y la fuente se devuelven como estaban.
        /// </summary>
        IEnumerator Avisar()
        {
            PonerTipoCaptura(true);
            cuentasCaptura.Poner(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana);
            var temaAntes = tema.Actual;
            var clinica = pantalla.Capa.Marcadores.Select(m => m.Lugar).First(l => l.Id == "clinica-areas");
            try
            {
                foreach (var oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    string sufijo = oscuro ? "-oscuro" : "";
                    pantalla.AbrirFicha(clinica);
                    yield return new WaitForSeconds(0.6f);
                    SolapesFicha("avisar-ficha" + sufijo);
                    var bandera = pantalla.Ficha.BotonAvisar;
                    if (!pantalla.Ficha.AvisarVisible || bandera.worldBound.width < 47.5f) Debug.LogError("PriceMap: la bandera no se ve o mide menos de 48 dp.");
                    yield return Capturar("avisar-ficha" + sufijo);
                    bandera.Pulsar();
                    yield return new WaitForSeconds(0.6f);
                    var hoja = pantalla.AvisarVista;
                    if (hoja == null) { Debug.LogError("PriceMap: la bandera no abre «¿Qué está mal?»."); yield break; }
                    hoja.ElegirConcepto(hoja.Chips[2].id);
                    hoja.ElegirMotivo(TipoAviso.PrecioCambiado);
                    yield return new WaitForSeconds(0.4f);
                    ComprobarAvisar("avisar" + sufijo);
                    yield return Capturar("avisar" + sufijo);
                    pantalla.Atras();
                    pantalla.CerrarFicha();
                    yield return new WaitForSeconds(0.3f);
                }

                // Enviar «El negocio ha cerrado» (todo el negocio): el toast sale delante
                if (tema.Actual != Tema.Claro) tema.Alternar();
                pantalla.AbrirFicha(clinica);
                yield return new WaitForSeconds(0.4f);
                pantalla.Ficha.BotonAvisar.Pulsar();
                yield return new WaitForSeconds(0.4f);
                pantalla.AvisarVista?.ElegirMotivo(TipoAviso.Cerrado);
                pantalla.AvisarVista?.Pulsar();
                float limite = Time.realtimeSinceStartup + 5f;
                yield return new WaitUntil(() => pantalla.Toast.Visible || Time.realtimeSinceStartup > limite);
                yield return new WaitForSeconds(0.3f);
                if (pantalla.AvisarVista != null) Debug.LogError("PriceMap: tras enviar, la hoja sigue abierta.");
                if (pantalla.Toast.Texto.text != Textos.T(ClavesTexto.AvisarGracias))
                    Debug.LogError($"PriceMap: el toast tras enviar dice «{pantalla.Toast.Texto.text}».");
                yield return Capturar("avisar-toast");
                pantalla.Toast.Ocultar();
                pantalla.CerrarFicha();

                // Al 200 % y con 360 dp: nada se corta y «Enviar aviso» sigue a la vista
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                pantalla.AbrirFicha(clinica);
                yield return new WaitForSeconds(0.6f);
                pantalla.Ficha.BotonAvisar.Pulsar();
                yield return new WaitForSeconds(0.6f);
                var h200 = pantalla.AvisarVista;
                if (h200 == null) { Debug.LogError("PriceMap: al 200 % la bandera no abre la hoja."); yield break; }
                h200.ElegirConcepto(h200.Chips[2].id);
                h200.ElegirMotivo(TipoAviso.NoSeOfrece);
                yield return new WaitForSeconds(0.4f);
                ComprobarAvisar("avisar-200");
                yield return Capturar("avisar-200");
                pantalla.Atras();
            }
            finally
            {
                pantalla.Atras(); pantalla.CerrarFicha();
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }

        /// <summary>Los textos y botones de la hoja de avisar a la vista, la fila de chips y «Enviar aviso» dentro de la pantalla.</summary>
        void ComprobarAvisar(string caso)
        {
            var vista = pantalla.AvisarVista;
            if (vista == null) { Debug.LogError($"PriceMap: la hoja de avisar ({caso}) no está abierta."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            var panel = vista.panel.visualTree.worldBound;
            if (vista.Enviar.worldBound.yMax > panel.yMax + 0.5f || vista.Enviar.worldBound.yMin < panel.yMin) Mal("«Enviar aviso» queda fuera de la pantalla");
            if (vista.Cerrar.worldBound.yMin < panel.yMin || vista.Cerrar.worldBound.width < 47.5f) Mal("la X queda fuera o mide menos de 48 dp");
            foreach (var c in vista.Chips) if (c.boton.worldBound.height < 47.5f) Mal($"el chip «{c.nombre}» mide {c.boton.worldBound.height:F1} dp");
            foreach (var m in vista.Motivos) if (m.boton.worldBound.height < 47.5f) Mal($"el motivo «{m.texto}» mide {m.boton.worldBound.height:F1} dp");
            Debug.Log($"PriceMap: avisar ({caso}): {textos} textos; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: la hoja de avisar ({caso}) tiene {malos} fallos: {ejemplo}");
        }
    }
}
