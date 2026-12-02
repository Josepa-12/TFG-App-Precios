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

        /// <summary>
        /// Historia 3.5, parte 2: capturas "ajustes" (tema Sistema, arriba), "ajustes-abajo" (desplazada al final),
        /// "ajustes-oscuro" (tema Oscuro), "ajustes-aviso" (el aviso de privacidad) y, con el texto al 200 %, "ajustes-200"
        /// (también comprobada con 360 dp). Se abre desde el perfil sin cuenta; en cada una, que ningún texto se corta ni se
        /// sale, que los botones llegan a 48 dp y que las siete secciones van en su orden. El tema se devuelve como estaba.
        /// </summary>
        IEnumerator Ajustes()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null) { Debug.LogError("PriceMap: no hay cuentas para abrir el perfil y los ajustes."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var preferenciaTemaGuardada = tema.Preferencia;
            void Cerrar()
            {
                for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras();
            }
            bool Abrir()
            {
                if (cuentas.Usuario != null) cuentasCaptura?.Poner(null);
                pantalla.TocarAvatar();
                pantalla.Perfil?.FilaDe(ClavesTexto.AjustesFila)?.Pulsar();
                if (pantalla.AjustesAbiertos) return true;
                Debug.LogError("PriceMap: «Ajustes de la app» no abre los ajustes.");
                return false;
            }
            try
            {
                foreach (var (preferencia, sufijo) in new[] { (PreferenciaTema.Sistema, ""), (PreferenciaTema.Oscuro, "-oscuro") })
                {
                    tema.Elegir(preferencia);
                    yield return new WaitForSeconds(1f);
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.7f);
                    if (pantalla.Ajustes.Tema.Elegida != (int)preferencia) Debug.LogError($"PriceMap: Ajustes no marca el tema {preferencia}.");
                    ComprobarAjustes("arriba" + sufijo);
                    yield return Capturar("ajustes" + sufijo);
                    if (sufijo == "")
                    {
                        pantalla.Ajustes.Contenido.scrollOffset = new Vector2(0f, 100000f);
                        yield return new WaitForSeconds(0.4f);
                        yield return Capturar("ajustes-abajo");
                        pantalla.Ajustes.Ir(VistaAjustes.Aviso);
                        yield return new WaitForSeconds(0.6f);
                        ComprobarAjustes("aviso");
                        yield return Capturar("ajustes-aviso");
                        pantalla.Atras();
                        if (!pantalla.AjustesAbiertos || pantalla.Ajustes.Vista != VistaAjustes.Ajustes)
                            Debug.LogError("PriceMap: atrás en el aviso no vuelve a Ajustes.");
                    }
                    pantalla.Atras();
                    if (pantalla.AjustesAbiertos || !pantalla.PerfilAbierto) Debug.LogError("PriceMap: atrás en Ajustes no vuelve al perfil.");
                    Cerrar();
                }
                tema.Elegir(PreferenciaTema.Sistema);
                yield return new WaitForSeconds(1f);

                // Con el texto del sistema al 200 %: los segmentados en columna y nada cortado
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.8f);
                    ComprobarAjustes($"al 200 % con {ancho:F0} dp");
                    if (ancho == AnchoMovilDp) yield return Capturar("ajustes-200");
                    Cerrar();
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                Cerrar();
                RestaurarAnchoYFuente();
                tema.Elegir(preferenciaTemaGuardada);
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Los textos y botones de Ajustes a la vista (RevisarTextos), las opciones de 48 dp y las secciones en orden.</summary>
        void ComprobarAjustes(string caso)
        {
            var vista = pantalla.Ajustes;
            if (vista == null) { Debug.LogError($"PriceMap: Ajustes ({caso}) no está abierto."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            var esperadas = new[]
            {
                ClavesTexto.AjustesApariencia, ClavesTexto.AjustesNavegacion, ClavesTexto.AjustesNotificaciones, ClavesTexto.AjustesPrivacidad,
                ClavesTexto.AjustesAccesibilidad, ClavesTexto.AjustesIdioma, ClavesTexto.AjustesAyuda,
            };
            if (!vista.Secciones.SequenceEqual(esperadas)) Mal("las secciones no van en el orden de FR58: " + string.Join(", ", vista.Secciones));
            if (vista.Vista == VistaAjustes.Ajustes)
                foreach (var o in vista.Query<OpcionSegmento>().ToList())
                    if (o.worldBound.height < 47.5f) Mal($"{o.name} mide {o.worldBound.height:F1} dp de alto");
            Debug.Log($"PriceMap: ajustes ({caso}): {textos} textos; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: Ajustes ({caso}) tiene {malos} fallos: {ejemplo}");
        }
    }
}
