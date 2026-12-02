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
        /// Historia 7.3, capturas «vigilancia» (la ficha de Clínica Areas con «Avísame si cambia»), «vigilancia-activo» («Te
        /// avisaremos»), «vigilancia-oscuro» (activo, en oscuro), «vigilancia-200» (al 200 % con 360 dp) y «vigilancia-actividad»
        /// («Avisos activos» en la pestaña Favoritos de Tu actividad). Los vigilados son inventados y solo existen durante la
        /// captura.
        /// </summary>
        IEnumerator Vigilancia()
        {
            var vigilancia = pantalla?.Cuentas?.Vigilancia;
            if (pantalla?.Capa == null || pantalla.Ficha == null || vigilancia == null || cuentasCaptura == null || almacenCaptura == null || tema == null)
            { Debug.LogError("PriceMap: faltan la ficha o la vigilancia para capturar «vigilancia»."); yield break; }
            PonerTipoCaptura(true);
            cuentasCaptura.Poner(PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana);
            var clinica = pantalla.Capa.Marcadores.Select(m => m.Lugar).First(l => l.Id == "clinica-areas");
            var otro = pantalla.Capa.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id != clinica.Id && !l.Publico);
            var uid = pantalla.Cuentas.Usuario.Uid;
            var temaAntes = tema.Actual;
            void Desactivar() { foreach (var v in vigilancia.Vigilados.ToList()) vigilancia.Desactivar(v.LugarId); }
            void Comprobar(string caso)
            {
                var b = pantalla.Ficha.Avisame;
                if (pantalla.Ficha.FilaAvisame.style.display.value != DisplayStyle.Flex) { Debug.LogError($"PriceMap: vigilancia ({caso}): el botón no sale."); return; }
                if (b.worldBound.height < 43.5f) Debug.LogError($"PriceMap: vigilancia ({caso}): el botón mide menos de 44 dp ({b.worldBound.height}).");
                if (b.worldBound.xMax > pantalla.Ficha.Hoja.worldBound.xMax + 0.5f || b.Texto.worldBound.xMax > b.worldBound.xMax + 0.5f)
                    Debug.LogError($"PriceMap: vigilancia ({caso}): el botón o su texto se sale.");
                var contenido = pantalla.Ficha.Contenido.worldBound;
                if (b.worldBound.yMax > contenido.yMin + 0.5f) Debug.LogError($"PriceMap: vigilancia ({caso}): el botón pisa los precios.");
                if (contenido.height < 60f) Debug.LogError($"PriceMap: vigilancia ({caso}): los precios se quedan sin alto ({contenido.height}).");
                SolapesFicha("vigilancia-" + caso);
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                pantalla.AbrirFicha(clinica);
                yield return new WaitForSeconds(1f);
                Comprobar("normal");
                Debug.Log("PriceMap: vigilancia: TalkBack: " + string.Join(" | ", pantalla.Accesibilidad.Recorrido()));
                yield return Capturar("vigilancia");

                pantalla.Ficha.Avisame.Pulsar();
                yield return new WaitForSeconds(0.6f);
                if (!vigilancia.Esta(clinica.Id) || !pantalla.Ficha.Avisame.Activo) Debug.LogError("PriceMap: el botón no activa el aviso.");
                Comprobar("activo");
                yield return Capturar("vigilancia-activo");

                tema.Alternar();
                yield return new WaitForSeconds(1f);
                Comprobar("oscuro");
                yield return Capturar("vigilancia-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(0.6f);

                // Al 200 % y con 360 dp: el botón cabe, no se corta y los precios conservan alto
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                yield return new WaitForSeconds(0.8f);
                Comprobar("200");
                yield return Capturar("vigilancia-200");
                RestaurarAnchoYFuente();
                pantalla.CerrarFicha();
                yield return new WaitForSeconds(0.3f);

                // Tu actividad: dos avisos (uno sin precio todavía) sobre la lista de favoritos
                if (otro != null) vigilancia.Activar(otro);
                yield return new WaitForSeconds(0.3f);
                pantalla.TocarAvatar();
                yield return new WaitForSeconds(0.6f);
                pantalla.AbrirActividad();
                yield return new WaitForSeconds(0.5f);
                pantalla.Actividad?.Elegir(PestanaActividad.Favoritos);
                yield return new WaitForSeconds(0.6f);
                var actividad = pantalla.Actividad;
                if (actividad == null || actividad.TituloAvisos == null || actividad.FilasAvisos.Count == 0)
                    Debug.LogError("PriceMap: «Tu actividad» no enseña los avisos activos.");
                else
                {
                    int malos = 0; string ejemplo = "-";
                    int textos = RevisarTextos(actividad, m => { malos++; if (ejemplo == "-") ejemplo = m; });
                    Debug.Log($"PriceMap: vigilancia (actividad): {textos} textos; mal {malos} ({ejemplo}); TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
                    if (malos > 0) Debug.LogError($"PriceMap: «Avisos activos» tiene {malos} fallos: {ejemplo}");
                    if (actividad.FilasAvisos.Any(f => f.boton.worldBound.height < 47.5f)) Debug.LogError("PriceMap: un «Desactivar» mide menos de 48 dp.");
                }
                yield return Capturar("vigilancia-actividad");
            }
            finally
            {
                for (int i = 0; i < 4 && (pantalla.ActividadAbierta || pantalla.PerfilAbierto); i++) pantalla.Atras();
                pantalla.CerrarFicha();
                Desactivar();
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
            }
        }
    }
}
