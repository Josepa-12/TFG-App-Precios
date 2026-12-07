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
        /// Historia 2.2 (parte 1), capturas "buscador" (tema claro) y "buscador-oscuro": la hoja del buscador a media
        /// altura con los chips de categorías y "Encuentra cerca". Antes comprueba la cápsula plegada (56 dp como
        /// mínimo, sin pisar la atribución ni los controles) y, a media altura, que la hoja está donde se dejó, que los
        /// 8 chips se ven dentro de ella y que no pisa la píldora ni la columna de controles. Al final, el botón atrás
        /// la pliega. Deja el tema y su preferencia como estaban.
        /// </summary>
        IEnumerator Buscador()
        {
            var buscador = pantalla != null ? pantalla.Buscador : null;
            if (buscador == null) { Debug.LogError("PriceMap: no hay buscador que capturar."); yield break; }
            var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
            var columna = raiz?.Q("columna-controles");
            var atribucion = raiz?.Q("atribucion");
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var temaAntes = tema.Actual;
            try
            {
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var capsula = buscador.worldBound;
                Debug.Log($"PriceMap: cápsula del buscador {capsula} ({buscador.AltoCapsula:F1} dp de alto); atribución {atribucion?.worldBound}; " +
                          $"campo \"{buscador.Campo.textEdition.placeholder}\"");
                if (capsula.height < HojaBuscador.AltoCapsulaMin - 0.5f) Debug.LogError($"PriceMap: la cápsula mide {capsula.height:F1} dp de alto (mínimo 56).");
                SinSolape("la cápsula", capsula, ("la atribución", atribucion), ("el botón de créditos", raiz?.Q("boton-creditos")), ("la columna de controles", columna), ("la píldora", pantalla.Pildora));

                // Créditos del mapa: abiertos con la «i» (a los 5 s ya se han recogido), en claro y en oscuro
                if (atribucion != null && atribucion.resolvedStyle.display == DisplayStyle.None) pantalla.AlternarAtribucion();
                yield return new WaitForSeconds(0.3f);
                yield return new WaitForEndOfFrame();
                SinSolape("el texto de los créditos", atribucion.worldBound, ("el botón de créditos", raiz.Q("boton-creditos")), ("la cápsula", buscador), ("la columna de controles", columna));
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(0.5f); }
                yield return Capturar("creditos");
                tema.Alternar();
                yield return new WaitForSeconds(0.5f);
                yield return Capturar("creditos-oscuro");

                buscador.Poner(0.5f);
                yield return new WaitForSeconds(1f); // la transición dura 0,32 s
                yield return new WaitForEndOfFrame();
                var hoja = buscador.worldBound;
                float esperado = buscador.Top;
                var viewport = buscador.Panel.contentViewport.worldBound;
                int chipsVisibles = buscador.Chips.Count(c => viewport.Contains(c.worldBound.center));
                Debug.Log($"PriceMap: hoja del buscador a media altura en {hoja} (top esperado {esperado:F1} dp, recorrido {buscador.Fisica.AltoUtil:F1} dp); " +
                          $"chips visibles {chipsVisibles} de {buscador.Chips.Count}; \"Encuentra cerca\" en {buscador.Cerca.worldBound}");
                if (Mathf.Abs(hoja.yMin - esperado) > 1f) Debug.LogError($"PriceMap: la hoja no está donde se dejó ({hoja.yMin:F1} dp y no {esperado:F1}).");
                if (chipsVisibles != HojaBuscador.Categorias.Length) Debug.LogError("PriceMap: a media altura no se ven los 8 chips de categorías.");
                if (!viewport.Contains(buscador.Cerca.worldBound.center)) Debug.LogError("PriceMap: a media altura no se ve \"Encuentra cerca\".");
                SinSolape("la hoja", hoja, ("la columna de controles", columna), ("la píldora", pantalla.Pildora));

                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("buscador");
                yield return new WaitForSeconds(1f);
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("buscador-oscuro");
                yield return new WaitForSeconds(1f);

                pantalla.Atras();
                yield return null;
                Debug.Log($"PriceMap: tras el botón atrás, hoja del buscador en {buscador.Fraccion:F2}");
                if (buscador.Abierta) Debug.LogError("PriceMap: el botón atrás no ha plegado la hoja del buscador.");
            }
            finally
            {
                buscador.Plegar();
                if (tema.Actual != temaAntes) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
        }

        /// <summary>
        /// Hoja con tres paradas, capturas "buscador-mitad" (tema claro) y "buscador-mitad-oscuro": se arrastra la hoja
        /// con el gesto real desde la cápsula hasta el 40 % y se suelta despacio; tiene que quedar en la parada de la
        /// mitad (fracción 0,5, a la mitad del recorrido). Después, un lanzamiento hacia arriba la abre completa y el
        /// botón atrás la cierra. Deja el tema y su preferencia como estaban.
        /// </summary>
        IEnumerator BuscadorMitad()
        {
            var buscador = pantalla != null ? pantalla.Buscador : null;
            if (buscador == null) { Debug.LogError("PriceMap: no hay buscador que capturar."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var temaAntes = tema.Actual;
            try
            {
                buscador.Plegar();
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();

                // Arrastre lento hasta el 40 % y soltar con el dedo parado (sin lanzamiento)
                float y0 = buscador.TopPlegada + 20f, recorrido = buscador.Fisica.AltoUtil;
                buscador.Bajar(new Vector2(buscador.worldBound.center.x, y0), 0.0);
                for (int i = 1; i <= 10; i++)
                    buscador.Mover(new Vector2(buscador.worldBound.center.x, y0 - recorrido * 0.04f * i), 50.0 * i);
                var suelta = buscador.Soltar(800.0);
                yield return new WaitForSeconds(1f); // la transición dura 0,32 s
                yield return new WaitForEndOfFrame();
                float esperado = buscador.TopPlegada - 0.5f * recorrido;
                var hoja = buscador.worldBound;
                Debug.Log($"PriceMap: hoja soltada al 40 %: parada {suelta.Destino}, fracción {buscador.Fraccion:F2}, " +
                          $"top {hoja.yMin:F1} dp (esperado {esperado:F1} dp, recorrido {recorrido:F1} dp)");
                if (suelta.Destino != DestinoHoja.Mitad || Mathf.Abs(buscador.Fraccion - FisicaHoja.FraccionMitad) > 0.001f)
                    Debug.LogError($"PriceMap: soltada al 40 % la hoja no está en la mitad ({suelta.Destino}, {buscador.Fraccion:F2}).");
                if (Mathf.Abs(hoja.yMin - esperado) > 1f)
                    Debug.LogError($"PriceMap: la hoja no está a la mitad del recorrido ({hoja.yMin:F1} dp y no {esperado:F1}).");

                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("buscador-mitad");
                yield return new WaitForSeconds(1f);
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("buscador-mitad-oscuro");
                yield return new WaitForSeconds(1f);

                // Lanzamiento hacia arriba desde la mitad: completa
                float y1 = buscador.Top + 20f;
                buscador.Bajar(new Vector2(buscador.worldBound.center.x, y1), 0.0);
                buscador.Mover(new Vector2(buscador.worldBound.center.x, y1 - 30f), 20.0);
                buscador.Soltar(25.0);
                yield return null;
                Debug.Log($"PriceMap: tras lanzar hacia arriba desde la mitad, fracción {buscador.Fraccion:F2}");
                if (!buscador.AbiertaDelTodo) Debug.LogError("PriceMap: lanzada hacia arriba desde la mitad, la hoja no se ha abierto completa.");

                pantalla.Atras();
                yield return null;
                if (buscador.Abierta) Debug.LogError("PriceMap: el botón atrás no ha cerrado la hoja del buscador.");
            }
            finally
            {
                buscador.Plegar();
                if (tema.Actual != temaAntes) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
        }

        /// <summary>
        /// Historia 2.3 (parte 1), capturas "busqueda" (tema claro) y "busqueda-oscuro": la hoja abierta del todo con
        /// "clinica" escrito y sus resultados. Comprueba que el primero es un lugar de la app con "Clínica", que no hay
        /// más de 20, que los chips no se ven y que la X sí; registra qué encuentra "mercadona" con las teselas
        /// cargadas. Al final, atrás pliega la hoja sin borrar el texto y la X lo vacía. Deja el tema como estaba.
        /// </summary>
        IEnumerator Busqueda()
        {
            var buscador = pantalla != null ? pantalla.Buscador : null;
            if (buscador == null) { Debug.LogError("PriceMap: no hay buscador para la búsqueda."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var temaAntes = tema.Actual;
            try
            {
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(2f); // teselas de la vista inicial cargadas: sus puntos de interés
                if (pantalla.Busqueda == null) { Debug.LogError("PriceMap: la pantalla no ha recibido el ServicioBusqueda."); yield break; }
                var mercadona = pantalla.Busqueda.Buscar("mercadona", pantalla.PuntoCercania());
                Debug.Log($"PriceMap: \"mercadona\" encuentra {mercadona.Count}: " +
                          string.Join("; ", mercadona.Take(5).Select(r => $"{r.Nombre} ({r.Tipo}, {r.Categoria}, {r.Metros:F0} m)")));

                buscador.Abrir();
                buscador.Campo.value = "clinica"; // como el teclado: pasa por el aviso de cambio del campo
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var filas = buscador.Filas;
                int filasAntes = filas.Count; // Filas es la lista viva: se guarda cuántas había
                Debug.Log($"PriceMap: \"clinica\" da {filas.Count} resultados: " +
                          string.Join("; ", filas.Take(6).Select(f => $"{f.Nombre.text} | {f.Detalle.text} | {f.Precio?.text ?? "-"} | TalkBack \"{f.Anuncio}\"")));
                if (filas.Count == 0) Debug.LogError("PriceMap: \"clinica\" no encuentra nada.");
                else if (filas[0].Resultado.Tipo != TipoResultado.Lugar || !filas[0].Resultado.Nombre.StartsWith("Clínica"))
                    Debug.LogError($"PriceMap: el primer resultado de \"clinica\" es {filas[0].Resultado} y no un lugar \"Clínica …\".");
                if (filas.Count > ServicioBusqueda.MaximoResultados) Debug.LogError($"PriceMap: {filas.Count} resultados (máximo {ServicioBusqueda.MaximoResultados}).");
                if (buscador.FilaChips.resolvedStyle.display != DisplayStyle.None) Debug.LogError("PriceMap: con texto se siguen viendo los chips.");
                if (buscador.Borrar.resolvedStyle.display == DisplayStyle.None) Debug.LogError("PriceMap: con texto no se ve la X.");
                if (filas.Count > 0 && filas[0].worldBound.height < 55.5f) Debug.LogError($"PriceMap: la fila de resultado mide {filas[0].worldBound.height:F1} dp (mínimo 56).");

                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("busqueda");
                yield return new WaitForSeconds(1f);
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("busqueda-oscuro");
                yield return new WaitForSeconds(1f);

                pantalla.Atras();
                yield return null;
                if (buscador.Abierta) Debug.LogError("PriceMap: el botón atrás no ha plegado la hoja con resultados.");
                if (buscador.Campo.value != "clinica" || buscador.Filas.Count != filasAntes)
                    Debug.LogError($"PriceMap: al plegar la hoja se ha perdido la búsqueda (\"{buscador.Campo.value}\", {buscador.Filas.Count} filas).");
                pantalla.BorrarBusqueda();
                yield return null;
                if (buscador.Campo.value != "" || buscador.MostrandoResultados) Debug.LogError("PriceMap: la X no ha vaciado la búsqueda.");

                yield return Direcciones(buscador);
                yield return CalleGuardada(buscador);
                yield return DireccionFicha(buscador);
                yield return Enlace(buscador);
                yield return Compartido(buscador);
            }
            finally
            {
                buscador.BorrarTexto();
                buscador.Plegar();
                if (tema.Actual != temaAntes) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
        }

        /// <summary>
        /// Historia 2.3 (parte 2), captura "busqueda-direccion" (tema claro): "calle ancha 10" escrito y, tras la
        /// espera y la respuesta de Photon, las direcciones debajo de los resultados locales. Sin red no es un error:
        /// solo se registra (y se comprueba que se ve el aviso de conexión).
        /// </summary>
        IEnumerator Direcciones(HojaBuscador buscador)
        {
            if (pantalla.Direcciones == null) { Debug.LogError("PriceMap: la pantalla no ha recibido el BuscadorDirecciones."); yield break; }
            buscador.Abrir();
            buscador.Campo.value = "calle ancha 10";
            // 350 ms de espera y la respuesta (Photon da por fallida la petición a los 10 s)
            float limite = Time.realtimeSinceStartup + 12f;
            yield return new WaitForSeconds(0.5f);
            while (pantalla.Direcciones.Pendiente && Time.realtimeSinceStartup < limite) yield return null;
            yield return new WaitForSeconds(0.5f);
            yield return new WaitForEndOfFrame();
            var filas = buscador.Filas;
            var direcciones = filas.Where(f => f.Resultado.Tipo == TipoResultado.Direccion).ToList();
            if (direcciones.Count > 0)
            {
                Debug.Log($"PriceMap: \"calle ancha 10\" da {direcciones.Count} direcciones (de {filas.Count} filas): " +
                          string.Join("; ", direcciones.Take(4).Select(f => $"{f.Nombre.text} | {f.Detalle.text}")));
                int primera = filas.ToList().FindIndex(f => f.Resultado.Tipo == TipoResultado.Direccion);
                if (filas.Skip(primera).Any(f => f.Resultado.Tipo != TipoResultado.Direccion))
                    Debug.LogError("PriceMap: hay resultados locales detrás de las direcciones.");
                if (buscador.DireccionesVisibles > BuscadorDirecciones.MaximoDirecciones)
                    Debug.LogError($"PriceMap: {buscador.DireccionesVisibles} direcciones (máximo {BuscadorDirecciones.MaximoDirecciones}).");
                if (direcciones.Count - buscador.DireccionesVisibles > ReglaCalles.MaximoCalles)
                    Debug.LogError($"PriceMap: más de {ReglaCalles.MaximoCalles} calles guardadas.");
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("busqueda-direccion");
                yield return new WaitForSeconds(1f);
            }
            else
            {
                Debug.Log($"PriceMap: \"calle ancha 10\" sin direcciones (¿sin red?); aviso de conexión {(buscador.AvisoDireccionesVisible ? "visible" : "oculto")}, " +
                          $"botón \"Buscar como dirección\" {(buscador.BuscarDireccionVisible ? "visible" : "oculto")}.");
            }
            pantalla.BorrarBusqueda();
            yield return null;
            if (pantalla.Direcciones.Pendiente) Debug.LogError("PriceMap: la X no ha cancelado la petición de direcciones.");
        }

        /// <summary>
        /// Calles guardadas (spec buscar-calles-guardadas), capturas "busqueda-calle", "busqueda-calle-oscuro" y
        /// "calle-ficha": «calle farinas 12» da «Calle Fariñas» de Sanlúcar, de las teselas en disco, conteste Photon o
        /// no. Comprueba que elegirla abre su ficha en la calle, con los minutos.
        /// </summary>
        IEnumerator CalleGuardada(HojaBuscador buscador)
        {
            if (pantalla.Calles == null) { Debug.LogError("PriceMap: la pantalla no ha recibido el BuscadorCalles."); yield break; }
            buscador.Abrir();
            float inicio = Time.realtimeSinceStartup;
            buscador.Campo.value = "calle farinas 12";
            while (pantalla.Calles.Pendiente && Time.realtimeSinceStartup < inicio + 10f) yield return null;
            float ms = (Time.realtimeSinceStartup - inicio) * 1000f;
            float limite = Time.realtimeSinceStartup + 12f;
            while (pantalla.Direcciones != null && pantalla.Direcciones.Pendiente && Time.realtimeSinceStartup < limite) yield return null;
            yield return new WaitForSeconds(0.5f);
            yield return new WaitForEndOfFrame();
            var fila = buscador.Filas.FirstOrDefault(f => f.Resultado.Tipo == TipoResultado.Direccion);
            Debug.Log($"PriceMap: \"calle farinas 12\" ({ms:F0} ms): " +
                      string.Join("; ", buscador.Filas.Take(5).Select(f => $"{f.Nombre.text} | {f.Detalle.text} | {f.Resultado.Posicion}")));
            if (fila == null || fila.Nombre.text != "Calle Fariñas" || fila.Resultado.Direccion.Localidad != "Sanlúcar de Barrameda")
                Debug.LogError("PriceMap: «calle farinas 12» no da la Calle Fariñas guardada en primer lugar.");
            else
            {
                if (buscador.SinResultadosVisible || buscador.BuscarDireccionVisible)
                    Debug.LogError("PriceMap: con una calle guardada se ve «No hay resultados».");
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("busqueda-calle");
                yield return new WaitForSeconds(1f);
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("busqueda-calle-oscuro");
                yield return new WaitForSeconds(1f);
                tema.Alternar();

                var calle = fila.Resultado;
                pantalla.ElegirResultado(calle);
                yield return new WaitForSeconds(2f);
                yield return new WaitForEndOfFrame();
                var ficha = pantalla.Ficha;
                if (pantalla.PuntoAbierto != calle.Posicion || ficha.Titulo.text != "Calle Fariñas" || ficha.Direccion.text != "Sanlúcar de Barrameda")
                    Debug.LogError($"PriceMap: la ficha de la calle guardada no lleva sus datos (\"{ficha.Titulo.text}\", \"{ficha.Direccion.text}\").");
                if (!ficha.AccionesVisibles || ficha.Acciones.Coche.Estado != EstadoTiempo.Minutos)
                    Debug.LogError("PriceMap: la ficha de la calle guardada no enseña los minutos.");
                ComprobarCentrado("La calle guardada", calle.Posicion);
                yield return Capturar("calle-ficha");
                yield return new WaitForSeconds(1f);
                pantalla.CerrarFicha();
                yield return new WaitForSeconds(0.5f);
            }
            pantalla.BorrarBusqueda();
            yield return null;
            if (pantalla.Calles.Pendiente) Debug.LogError("PriceMap: la X no ha cancelado la búsqueda de calles.");
        }

        /// <summary>
        /// Ir a una dirección buscada (22/11/2026), capturas "direccion-ficha" (claro) y "direccion-ficha-oscuro": elegir
        /// «Calle Ancha 10» (un resultado fijo, sin depender de Photon) abre la ficha de punto libre ya con la dirección,
        /// los minutos e Ir. Comprueba los textos, el centrado, la chincheta y que al cerrarla sigue el texto del buscador;
        /// después, lo mismo con el primer punto del mapa que salga (nombre y categoría), captura "punto-ficha" (claro).
        /// </summary>
        IEnumerator DireccionFicha(HojaBuscador buscador)
        {
            const string texto = "calle ancha 10";
            var calleAncha = new Coordenada(36.7781, -6.3515);
            var direccion = new Direccion("Calle Ancha 10", "Sanlúcar de Barrameda", calleAncha, "Calle Ancha", "10");
            buscador.Abrir();
            buscador.Campo.value = texto;
            yield return new WaitForSeconds(1f);
            if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
            pantalla.ElegirResultado(ResultadoBusqueda.DeDireccion(direccion, pantalla.PuntoCercania().DistanciaMetros(calleAncha)));
            yield return new WaitForSeconds(2f);
            yield return new WaitForEndOfFrame();
            var ficha = pantalla.Ficha;
            Debug.Log($"PriceMap: dirección elegida: título \"{ficha.Titulo.text}\"; subtítulo \"{ficha.Tipo.text}\"; debajo \"{ficha.Direccion.text}\"; " +
                      $"coche \"{ficha.Acciones.Coche.Tiempo.text}\", a pie \"{ficha.Acciones.APie.Tiempo.text}\"");
            if (pantalla.PuntoAbierto != calleAncha || buscador.Abierta) Debug.LogError("PriceMap: elegir una dirección no ha abierto su ficha.");
            if (ficha.Titulo.text != "Calle Ancha, 10" || ficha.Direccion.text != "Sanlúcar de Barrameda" || ficha.BuscandoDireccion)
                Debug.LogError("PriceMap: la ficha de la dirección elegida no lleva sus datos.");
            if (!ficha.AccionesVisibles || ficha.Acciones.Coche.Estado != EstadoTiempo.Minutos)
                Debug.LogError("PriceMap: la ficha de la dirección elegida no enseña los minutos.");
            if (pantalla.Chincheta == null || !pantalla.Chincheta.Visible) Debug.LogError("PriceMap: con la ficha de la dirección no se ve la chincheta.");
            ComprobarCentrado("La dirección elegida", calleAncha);
            SolapesFicha("dirección elegida");
            yield return Capturar("direccion-ficha");
            yield return new WaitForSeconds(1f);
            tema.Alternar();
            yield return new WaitForSeconds(1.5f);
            yield return new WaitForEndOfFrame();
            yield return Capturar("direccion-ficha-oscuro");
            yield return new WaitForSeconds(1f);
            tema.Alternar();

            pantalla.Atras();
            yield return null;
            if (pantalla.FichaAbierta || !buscador.Visible || buscador.Campo.value != texto)
                Debug.LogError($"PriceMap: al cerrar la ficha de la dirección no ha vuelto el buscador con su texto (\"{buscador.Campo.value}\").");

            var punto = pantalla.Busqueda?.Buscar("caixabank", pantalla.PuntoCercania()).FirstOrDefault(r => r.Tipo == TipoResultado.Punto)
                        ?? pantalla.Busqueda?.Buscar("mercadona", pantalla.PuntoCercania()).FirstOrDefault(r => r.Tipo == TipoResultado.Punto);
            if (punto == null) Debug.Log("PriceMap: ni \"caixabank\" ni \"mercadona\" están en las teselas cargadas.");
            else
            {
                pantalla.ElegirResultado(punto);
                yield return new WaitForSeconds(2f); // el tema claro, los minutos y el centrado
                yield return new WaitForEndOfFrame();
                Debug.Log($"PriceMap: punto del mapa elegido: título \"{ficha.Titulo.text}\"; subtítulo \"{ficha.Tipo.text}\"; debajo \"{ficha.Direccion.text}\"");
                if (pantalla.PuntoAbierto != punto.Posicion || ficha.Titulo.text != punto.Nombre || ficha.BuscandoDireccion)
                    Debug.LogError("PriceMap: elegir un punto del mapa no ha abierto su ficha.");
                if (ficha.Acciones.Coche.Estado != EstadoTiempo.Minutos) Debug.LogError("PriceMap: la ficha del punto del mapa no enseña los minutos.");
                SolapesFicha("punto del mapa elegido");
                yield return Capturar("punto-ficha");
                yield return new WaitForSeconds(1f);
                pantalla.CerrarFicha();
                yield return new WaitForSeconds(0.5f);
            }
            pantalla.BorrarBusqueda();
            yield return null;
        }

        /// <summary>
        /// Historia 2.5 (parte 2), captura "enlace" (tema claro): un enlace de Google Maps con @lat,lng pegado en el
        /// campo. Comprueba que la única fila es «Ir a este punto» con sus coordenadas y que no se piden direcciones;
        /// al tocarla se abre la ficha de punto libre en esa coordenada (y se cierra).
        /// </summary>
        IEnumerator Enlace(HojaBuscador buscador)
        {
            const string enlace = "https://www.google.com/maps/place/Plaza+del+Cabildo/@36.7781,-6.3515,17z";
            var esperado = new Coordenada(36.7781, -6.3515);
            buscador.Abrir();
            buscador.Campo.value = enlace;
            yield return new WaitForSeconds(1f);
            yield return new WaitForEndOfFrame();
            var filas = buscador.Filas;
            Debug.Log($"PriceMap: enlace pegado da {filas.Count} filas: " +
                      string.Join("; ", filas.Select(f => $"{f.Nombre.text} | {f.Detalle.text} | TalkBack \"{f.Anuncio}\"")));
            if (filas.Count != 1 || filas[0].Resultado.Tipo != TipoResultado.Coordenada)
                Debug.LogError("PriceMap: el enlace pegado no da una sola fila «Ir a este punto».");
            else
            {
                if (filas[0].Nombre.text != Textos.T(ClavesTexto.BuscadorIrAPunto) || filas[0].Detalle.text != "36,7781, -6,3515")
                    Debug.LogError($"PriceMap: la fila del enlace dice \"{filas[0].Nombre.text}\" / \"{filas[0].Detalle.text}\".");
                if (filas[0].Resultado.Posicion != esperado) Debug.LogError($"PriceMap: el enlace se ha leído como {filas[0].Resultado.Posicion}.");
            }
            if (pantalla.Direcciones != null && pantalla.Direcciones.Pendiente) Debug.LogError("PriceMap: con un enlace se han pedido direcciones.");
            if (buscador.SinResultadosVisible || buscador.BuscarDireccionVisible) Debug.LogError("PriceMap: con el enlace se ve el texto sin resultados.");
            // El enlace largo se recorta dentro del campo: el texto no llega a la X ni la X sale del campo
            var caja = buscador.Campo.worldBound;
            var equis = buscador.Borrar.worldBound;
            Debug.Log($"PriceMap: campo del buscador x {caja.xMin:F0}–{caja.xMax:F0}, X {equis.xMin:F0}–{equis.xMax:F0}.");
            if (caja.xMax > equis.xMin + 0.5f) Debug.LogError("PriceMap: el texto del buscador pasa por debajo de la X.");
            if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
            yield return Capturar("enlace");
            yield return new WaitForSeconds(1f);

            if (filas.Count == 1)
            {
                pantalla.ElegirResultado(filas[0].Resultado);
                yield return new WaitForSeconds(0.5f);
                if (pantalla.PuntoAbierto != esperado) Debug.LogError("PriceMap: «Ir a este punto» no ha abierto la ficha del punto.");
                pantalla.CerrarFicha();
                yield return new WaitForSeconds(0.5f);
            }
            pantalla.BorrarBusqueda();
            yield return null;
        }

        /// <summary>
        /// Historia 2.5 (parte 3), captura "compartido" (tema claro): llega un <c>geo:</c> compartido con la app (como
        /// «Abrir con» desde otra app) con la hoja plegada. Comprueba que el enlace queda en el campo y que se abre sola
        /// la ficha de punto libre en su coordenada (y se cierra).
        /// </summary>
        IEnumerator Compartido(HojaBuscador buscador)
        {
            const string geo = "geo:36.7781,-6.3515?q=36.7781,-6.3515(Plaza%20del%20Cabildo)"; // como llega de Android
            var esperado = new Coordenada(36.7781, -6.3515);
            buscador.Plegar();
            yield return null;
            pantalla.RecibirCompartido(geo);
            yield return new WaitForSeconds(1f);
            yield return new WaitForEndOfFrame();
            if (buscador.Campo.value != geo) Debug.LogError($"PriceMap: lo compartido no está en el campo (\"{buscador.Campo.value}\").");
            if (pantalla.PuntoAbierto != esperado) Debug.LogError($"PriceMap: lo compartido no ha abierto la ficha del punto ({pantalla.PuntoAbierto}).");
            else Debug.Log("PriceMap: geo: compartido abre la ficha de punto libre en " + esperado + ".");
            if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
            yield return Capturar("compartido");
            yield return new WaitForSeconds(1f);
            pantalla.CerrarFicha();
            yield return new WaitForSeconds(0.5f);
            pantalla.BorrarBusqueda();
            yield return null;
        }

        /// <summary>
        /// Historia 2.4 (parte 1), captura "cerca" (tema claro): la hoja abierta del todo con la lista de Salud.
        /// Comprueba que Clínica Areas (con precio) está entre los primeros, que los de precio van delante, que no hay
        /// más de 50 filas y que se ven la cabecera y no los chips. Al final, atrás vuelve a las categorías.
        /// </summary>
        IEnumerator Cerca()
        {
            var buscador = pantalla != null ? pantalla.Buscador : null;
            if (buscador == null) { Debug.LogError("PriceMap: no hay buscador para \"cerca\"."); yield break; }
            if (pantalla.Cerca == null) { Debug.LogError("PriceMap: la pantalla no ha recibido el ServicioCerca."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var temaAntes = tema.Actual;
            try
            {
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(2f); // teselas de la vista inicial: sus puntos de interés
                buscador.BorrarTexto();
                buscador.Abrir();
                buscador.ElegirCategoria(CategoriaPoi.Salud); // como el toque en el chip
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var filas = buscador.Filas;
                Debug.Log($"PriceMap: \"Salud cerca\" da {filas.Count} filas: " +
                          string.Join("; ", filas.Take(8).Select(f => $"{f.Nombre.text} | {f.Detalle.text} | {f.Precio?.text ?? "-"}")));
                if (!buscador.MostrandoCerca || buscador.CabeceraCerca.resolvedStyle.display == DisplayStyle.None)
                    Debug.LogError("PriceMap: no se ve la lista \"cerca\" con su cabecera.");
                if (buscador.FilaChips.resolvedStyle.display != DisplayStyle.None) Debug.LogError("PriceMap: con la lista \"cerca\" se siguen viendo los chips.");
                if (filas.Count > ServicioCerca.MaximoResultados) Debug.LogError($"PriceMap: {filas.Count} filas (máximo {ServicioCerca.MaximoResultados}).");
                int areas = filas.ToList().FindIndex(f => f.Resultado.Lugar?.Id == "clinica-areas");
                if (areas < 0 || areas > 4) Debug.LogError($"PriceMap: Clínica Areas no está entre los primeros de Salud (posición {areas}).");
                else if (filas[areas].Precio == null) Debug.LogError("PriceMap: Clínica Areas sale sin precio en la lista de Salud.");
                int primeraSinPrecio = filas.ToList().FindIndex(f => f.Resultado.Precio == null);
                if (primeraSinPrecio >= 0 && filas.Skip(primeraSinPrecio).Any(f => f.Resultado.Precio != null))
                    Debug.LogError("PriceMap: hay lugares con precio detrás de los que no lo tienen.");

                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                yield return Capturar("cerca");
                yield return new WaitForSeconds(1f);

                // Historia 2.4 (parte 2), captura "cerca-mapa": la hoja plegada, el mapa solo con Salud y la píldora
                // "Salud ✕"; después la píldora quita la categoría y vuelve el filtro guardado
                var filtroAntes = filtro.Actual;
                pantalla.PlegarBuscador();
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                if (pantalla.CategoriaMapa != CategoriaPoi.Salud) Debug.LogError("PriceMap: al plegar la hoja el mapa ya no está filtrado por Salud.");
                var pildora = pantalla.Pildora;
                if (pildora == null || !pildora.ClassListContains(PildoraPrecios.ClaseCategoria) || pildora.Texto.text != Textos.T(ClavesTexto.BuscadorSalud))
                    Debug.LogError($"PriceMap: la píldora no dice \"Salud ✕\" (\"{pildora?.Texto.text}\").");
                var marcadoresFuera = pantalla.Capa.Marcadores.Where(m => m.Visible && !ReglaCerca.Incluye(CategoriaPoi.Salud, m.Lugar)).ToList();
                if (marcadoresFuera.Count > 0)
                    Debug.LogError("PriceMap: con Salud se ven marcadores de otras categorías: " + string.Join(", ", marcadoresFuera.Select(m => m.Lugar.Nombre)));
                var puntosFuera = pantalla.CapaPuntos.Vistas.Where(v => v.Visible && !ReglaCerca.Incluye(CategoriaPoi.Salud, v.Categoria)).ToList();
                if (puntosFuera.Count > 0)
                    Debug.LogError("PriceMap: con Salud se ven puntos de otras categorías: " + string.Join(", ", puntosFuera.Select(v => v.Punto.Nombre)));
                Debug.Log($"PriceMap: mapa de Salud con {pantalla.Capa.Marcadores.Count(m => m.Visible)} marcadores y {pantalla.CapaPuntos.Visibles} puntos.");
                yield return Capturar("cerca-mapa");
                yield return new WaitForSeconds(1f);

                pantalla.PulsarPildora();
                yield return null;
                if (pildora == null || pantalla.CercaActiva || pantalla.CategoriaMapa != null || filtro.Actual != filtroAntes
                    || pildora.ClassListContains(PildoraPrecios.ClaseCategoria) || pildora.Texto.text != Textos.T(TextosFiltro.ClavePildora(filtroAntes)))
                    Debug.LogError("PriceMap: la píldora \"Salud ✕\" no ha quitado la categoría o no ha vuelto el filtro guardado.");

                // Otra vez Salud con la hoja abierta: el botón atrás vuelve a las categorías
                buscador.Abrir();
                buscador.ElegirCategoria(CategoriaPoi.Salud);
                yield return new WaitForSeconds(1f);
                pantalla.Atras();
                yield return null;
                if (pantalla.CercaActiva || !buscador.MostrandoCategorias || !buscador.Abierta)
                    Debug.LogError("PriceMap: el botón atrás no ha vuelto a las categorías con la hoja abierta.");
                if (pantalla.CategoriaMapa != null || filtro.Actual != filtroAntes)
                    Debug.LogError("PriceMap: el botón atrás no ha devuelto el filtro guardado al mapa.");
            }
            finally
            {
                pantalla.QuitarCategoria();
                buscador.Plegar();
                if (tema.Actual != temaAntes) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
        }
    }
}
