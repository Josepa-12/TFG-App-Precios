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
        /// Historia 3.1, capturas "bienvenida-1" a "-3" y "bienvenida-aviso" (y "-oscuro"), con la ubicación permitida y las
        /// notificaciones sin contestar, y con el texto al 200 % "bienvenida-200" (paso 3) y "bienvenida-200-1", "-2" y
        /// "-aviso". En cada una, que ningún texto se corta ni se sale y que los botones llegan a 48 dp; al 200 %, también con
        /// 360 dp de ancho. Al acabar, «Empezar» la quita y la guarda (en memoria).
        /// </summary>
        IEnumerator Bienvenida()
        {
            if (pantalla == null) yield break;
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var prefs = new PreferenciasCaptura();
            ServicioBienvenida Nuevo() => new ServicioBienvenida(prefs, new ServicioUbicacion(new UbicacionCaptura(), prefs), new NotificacionesCaptura());
            var servicio = Nuevo();
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                pantalla.AbrirBienvenida(servicio);
                yield return new WaitForSeconds(1.5f);
                if (!pantalla.BienvenidaAbierta) { Debug.LogError("PriceMap: la bienvenida no sale."); yield break; }
                if (!pantalla.TapaPunto(new Vector2(Screen.width / 2f, Screen.height / 2f))) Debug.LogError("PriceMap: con la bienvenida se puede mover el mapa.");
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    for (int pagina = 0; pagina <= PantallaBienvenida.PaginaAviso; pagina++)
                    {
                        IrAPagina(servicio, pagina);
                        yield return new WaitForSeconds(0.5f);
                        yield return new WaitForEndOfFrame();
                        ComprobarBienvenida($"página {pagina + 1}{sufijo}", cabeEntera: true);
                        yield return Capturar((pagina == PantallaBienvenida.PaginaAviso ? "bienvenida-aviso" : "bienvenida-" + (pagina + 1)) + sufijo);
                        yield return new WaitForSeconds(0.5f);
                    }
                }
                tema.Alternar();
                // Con el texto del sistema al 200 %, se abre otra vez, como la app
                servicio.Terminar();
                prefs.Borrar(ServicioBienvenida.ClaveVista);
                EscalaFuente.Forzada = () => 2f;
                servicio = Nuevo();
                pantalla.AbrirBienvenida(servicio);
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    for (int pagina = 0; pagina <= PantallaBienvenida.PaginaAviso; pagina++)
                    {
                        IrAPagina(servicio, pagina);
                        yield return new WaitForSeconds(0.7f);
                        yield return new WaitForEndOfFrame();
                        ComprobarBienvenida($"página {pagina + 1} al 200 % con {ancho:F0} dp", cabeEntera: false);
                        if (ancho == AnchoMovilDp)
                            yield return Capturar("bienvenida-200" + (pagina == PantallaBienvenida.PaginaAviso ? "-aviso" : pagina == 2 ? "" : "-" + (pagina + 1)));
                        yield return new WaitForSeconds(0.5f);
                    }
                }
                IrAPagina(servicio, 2);
                servicio.AhoraNoNotificaciones();
                yield return new WaitForSeconds(0.5f);
                yield return new WaitForEndOfFrame();
                ComprobarBienvenida("«Ahora no» al 200 % con 360 dp", cabeEntera: false);
                pantalla.Bienvenida.PulsarPrincipal();
                yield return null;
                if (pantalla.BienvenidaAbierta || servicio.Pendiente || prefs.Leer(ServicioBienvenida.ClaveVista) != "1")
                    Debug.LogError("PriceMap: «Empezar» no termina la bienvenida.");
            }
            finally
            {
                if (pantalla.BienvenidaAbierta) servicio.Terminar();
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Lleva la bienvenida a esa página (paso o aviso) con las órdenes del servicio, sin pulsar sus botones.</summary>
        static void IrAPagina(ServicioBienvenida servicio, int pagina)
        {
            int paso = pagina == PantallaBienvenida.PaginaAviso ? ServicioBienvenida.PasoPrivacidad : pagina;
            if (servicio.AvisoAbierto) servicio.Atras();
            while (servicio.Paso > paso) servicio.Atras();
            while (servicio.Paso < paso) servicio.Siguiente();
            if (pagina == PantallaBienvenida.PaginaAviso) servicio.AbrirAviso();
        }

        /// <summary>
        /// Ningún texto de la página a la vista necesita más alto o más ancho (su palabra más larga) del que tiene, los botones
        /// miden 48 dp o más, todo cae dentro del ancho y, con el texto normal, la página cabe sin desplazarla.
        /// </summary>
        void ComprobarBienvenida(string caso, bool cabeEntera)
        {
            var vista = pantalla.Bienvenida;
            var pagina = vista.Paginas[vista.Pagina];
            float ancho = vista.layout.width, contenido = pagina.contentContainer.layout.height, visto = pagina.contentViewport.layout.height;
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            var pie = vista.Principal.parent.worldBound;
            if (pie.yMax > vista.worldBound.yMax + 0.5f || visto < 100f) Mal($"el pie {pie} no deja sitio a la página ({visto:F0} dp)");
            if (cabeEntera && contenido > visto + 0.5f) Mal($"la página mide {contenido:F0} dp y se ven {visto:F0}");
            Debug.Log($"PriceMap: bienvenida ({caso}): {ancho:F0} dp; {textos} textos; contenido {contenido:F0} en {visto:F0} dp; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: la bienvenida ({caso}) tiene {malos} fallos: {ejemplo}");
        }
    }
}
