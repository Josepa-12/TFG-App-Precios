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
        /// Historia 2.7 (parte 1), captura "navegacion" (claro, coche): Ir a Clínica Areas desde la Plaza del Cabildo y la
        /// ubicación falsa pasa a la mitad de Calle Regina (entre sus puntos 3 y 4, 4 m a un lado). Comprueba que la línea
        /// empieza en la posición (el punto proyectado), que la tarjeta de arriba da la maniobra siguiente (Calle Santa
        /// Ana) con su distancia ("En … m"), que el botón dice "Finalizar ruta" y que bajan los minutos. Al acabar,
        /// se termina la ruta y la ubicación vuelve al Cabildo.
        /// </summary>
        IEnumerator Navegacion()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            if (lugar == null || pantalla.Navegacion == null || ubicacionCaptura == null) { Debug.LogError("PriceMap: no se puede capturar la navegación."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                var nav = pantalla.Navegacion;
                if (!nav.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                int minutosAntes = nav.Estado.MinutosRestantes;
                // A la mitad de Calle Regina, 4 m al sureste de la línea (que va hacia el noreste)
                var a = CalleCoche[3];
                var b = CalleCoche[4];
                var mitad = new Coordenada((a.Latitud + b.Latitud) / 2 - 0.00003, (a.Longitud + b.Longitud) / 2 + 0.000025);
                ubicacionCaptura.Mover(mitad);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var estado = nav.Estado;
                var arriba = pantalla.TarjetaManiobra;
                var abajo = pantalla.TarjetaRuta;
                var linea = nav.Regla.PuntosRestantes(estado);
                Debug.Log($"PriceMap: navegación: posición {mitad}; proyectado {estado.Proyectado} a {estado.DistanciaRuta:F1} m de la ruta; " +
                          $"línea desde {linea[0]} ({linea.Count} puntos); arriba \"{arriba.Distancia.text}\" \"{arriba.Principal.text}\" / \"{arriba.Siguiente.text}\"; " +
                          $"abajo \"{abajo.Llegada.text} · {abajo.Minutos.text} min · {abajo.Distancia.text} {abajo.RotuloDistancia.text}\" ({minutosAntes} min al empezar); " +
                          $"TalkBack \"{arriba.AnuncioConDistancia}\"; X \"{pantalla.Accesibilidad.Recorrido().FirstOrDefault(e => e == Textos.T(ClavesTexto.RutaFinalizar)) ?? "-"}\"");
                if (linea[0].DistanciaMetros(estado.Proyectado) > 0.5 || estado.DistanciaRuta > 10)
                    Debug.LogError("PriceMap: la línea de la navegación no empieza en la posición.");
                if (!arriba.Principal.text.Contains("Santa Ana")) Debug.LogError("PriceMap: la tarjeta de arriba no da la maniobra siguiente (Calle Santa Ana).");
                if (!arriba.Distancia.text.StartsWith("En ")) Debug.LogError("PriceMap: la tarjeta de arriba no da la distancia a la maniobra.");
                if (!pantalla.Navegando) Debug.LogError("PriceMap: la pantalla no está navegando.");
                yield return Capturar("navegacion");
                yield return new WaitForSeconds(1f);
                pantalla.QuitarRuta();
                yield return null;
                if (nav.Activa || pantalla.RutaActiva) Debug.LogError("PriceMap: «Finalizar ruta» no ha terminado la ruta.");
            }
            finally
            {
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Hoja de la ruta que solo informa (22/11/2026), capturas "ruta-desplegada" (claro) y "ruta-desplegada-oscuro":
        /// navegando a Clínica Areas en coche, tocar la hoja la despliega (no abre la ficha ni quita la ruta) con la fila
        /// del destino y "Finalizar ruta". Comprueba que la hoja crece y el botón de ubicación sigue encima, que la ruta
        /// sigue y lo que dice TalkBack. Al acabar, atrás la pliega (la ruta sigue) y "Finalizar ruta" la termina.
        /// </summary>
        IEnumerator RutaDesplegada()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            if (lugar == null || pantalla.Navegacion == null || pantalla.TarjetaRuta == null) { Debug.LogError("PriceMap: no se puede capturar la hoja desplegada."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                yield return new WaitForSeconds(1f);
                var hoja = pantalla.TarjetaRuta;
                float altoPlegada = hoja.worldBound.height;
                hoja.Tocar();
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                ComprobarHojaDesplegada("claro", altoPlegada);
                yield return Capturar("ruta-desplegada");
                yield return new WaitForSeconds(1f);

                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                ComprobarHojaDesplegada("oscuro", altoPlegada);
                yield return Capturar("ruta-desplegada-oscuro");
                yield return new WaitForSeconds(1f);

                pantalla.Atras();
                yield return null;
                if (hoja.Desplegada || !pantalla.RutaActiva) Debug.LogError("PriceMap: atrás con la hoja desplegada no la ha plegado (o ha quitado la ruta).");
                hoja.Desplegar();
                yield return null;
                hoja.PulsarFinalizar();
                yield return null;
                Debug.Log($"PriceMap: tras «Finalizar ruta», ruta activa {pantalla.RutaActiva}; navegando {pantalla.Navegacion.Activa}; cápsula visible {pantalla.Buscador.Visible}");
                if (pantalla.RutaActiva || pantalla.Navegacion.Activa || !pantalla.Buscador.Visible) Debug.LogError("PriceMap: «Finalizar ruta» no ha terminado la ruta.");
            }
            finally
            {
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(1f);
        }

        /// <summary>La hoja está desplegada con el destino y "Finalizar ruta", más alta, y la ruta sigue; Debug.LogError si no.</summary>
        void ComprobarHojaDesplegada(string caso, float altoPlegada)
        {
            var hoja = pantalla.TarjetaRuta;
            var recorrido = pantalla.Accesibilidad.Recorrido();
            var ubic = pantalla.BotonUbicacion?.worldBound;
            Debug.Log($"PriceMap: hoja desplegada ({caso}): {hoja.worldBound} (plegada {altoPlegada:F0} de alto); destino \"{hoja.DestinoNombre.text}\" / " +
                      $"\"{hoja.DestinoDetalle.text}\" {hoja.Destino.worldBound}; botón \"{hoja.TextoFinalizar.text}\" {hoja.Finalizar.worldBound}; " +
                      $"ubicación {ubic}; TalkBack: {string.Join(" | ", recorrido)}");
            if (!hoja.Desplegada || hoja.Finalizar.resolvedStyle.display == DisplayStyle.None) Debug.LogError($"PriceMap: tocar la hoja ({caso}) no la ha desplegado.");
            if (pantalla.FichaAbierta) Debug.LogError($"PriceMap: tocar la hoja ({caso}) ha abierto la ficha.");
            if (!pantalla.RutaActiva || !pantalla.Navegando) Debug.LogError($"PriceMap: tocar la hoja ({caso}) ha quitado la ruta.");
            if (hoja.worldBound.height <= altoPlegada + 40f) Debug.LogError($"PriceMap: la hoja desplegada ({caso}) no ha crecido.");
            if (hoja.TextoFinalizar.text != Textos.T(ClavesTexto.RutaFinalizar)) Debug.LogError($"PriceMap: el botón ({caso}) no dice «Finalizar ruta».");
            if (Mathf.Abs(hoja.Finalizar.worldBound.height - 52f) > 1f) Debug.LogError($"PriceMap: el botón ({caso}) no mide 52 dp de alto.");
            if (ubic.HasValue && ubic.Value.yMax > hoja.worldBound.yMin) Debug.LogError($"PriceMap: el botón de ubicación ({caso}) queda debajo de la hoja desplegada.");
            if (!recorrido.Contains(Textos.T(ClavesTexto.RutaFinalizar))) Debug.LogError($"PriceMap: TalkBack ({caso}) no tiene «Finalizar ruta».");
        }

        /// <summary>
        /// Historia 2.7 (parte 2b), capturas "navegacion-sigue" (claro y oscuro) y "volver-centrar": Ir a Clínica Areas en
        /// coche y la ubicación falsa a la mitad de Calle Regina (4 m a un lado); pasada la transición, la
        /// cámara sigue: inclinada 45°, a 350 m, con el rumbo de la marcha arriba y el punto sobre la línea en el tercio de
        /// abajo. Después, un gesto mueve el mapa y el botón de ubicación pasa al icono de recentrar ("Volver a centrar").
        /// </summary>
        IEnumerator NavegacionSigue()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            if (lugar == null || pantalla.Navegacion == null || ubicacionCaptura == null || camara == null)
            { Debug.LogError("PriceMap: no se puede capturar la cámara que sigue."); yield break; }
            // La captura "navegacion" pudo terminar con la cámara ya empezando a inclinarse: la vista de siempre
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                var nav = pantalla.Navegacion;
                if (!nav.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                if (pantalla.EstadoCamara != UI.EstadoSeguimiento.Siguiendo)
                    Debug.LogError($"PriceMap: al iniciar la cámara debería seguir ({pantalla.EstadoCamara}).");
                var a = CalleCoche[3];
                var b = CalleCoche[4];
                var mitad = new Coordenada((a.Latitud + b.Latitud) / 2 - 0.00003, (a.Longitud + b.Longitud) / 2 + 0.000025);
                ubicacionCaptura.Mover(mitad);
                yield return new WaitForSeconds(3.5f); // la transición
                yield return new WaitForEndOfFrame();
                var estado = nav.Estado;
                var visto = pantalla.PosicionMostrada;
                var enPantalla = visto.HasValue ? mapa.Proyectar(visto.Value) : PuntoPantalla.Ninguno;
                var objetivo = pantalla.PuntoSeguir();
                Debug.Log($"PriceMap: cámara que sigue: {pantalla.EstadoCamara}; inclinación {camara.inclinacion:F1}°, distancia {camara.distancia:F0} m, " +
                          $"giro {camara.giro:F0}° (rumbo {pantalla.RumboCamara:F0}°); punto {visto} (proyectado {estado.Proyectado}, a {estado.DistanciaRuta:F1} m) " +
                          $"en ({enPantalla.X:F0}, {enPantalla.Y:F0}) px, objetivo ({objetivo.X:F0}, {objetivo.Y:F0}); botón \"{Textos.T(pantalla.ClaveBotonUbicacion())}\"");
                if (pantalla.EstadoCamara != UI.EstadoSeguimiento.Siguiendo) Debug.LogError("PriceMap: la cámara no sigue.");
                if (Mathf.Abs(camara.inclinacion - ParametrosNegocio.CamaraSeguirInclinacion) > 1f) Debug.LogError("PriceMap: la cámara no está inclinada 45°.");
                if (Mathf.Abs(camara.distancia - ParametrosNegocio.CamaraSeguirDistanciaCoche) > 5f) Debug.LogError("PriceMap: la cámara no está a 350 m.");
                if (!visto.HasValue || visto.Value.DistanciaMetros(estado.Proyectado) > 0.5) Debug.LogError("PriceMap: en coche el punto no va sobre la línea.");
                if (Vector2.Distance(new Vector2(enPantalla.X, enPantalla.Y), new Vector2(objetivo.X, objetivo.Y)) > 10f)
                    Debug.LogError("PriceMap: la posición no está en el tercio de abajo de la zona libre.");
                yield return Capturar("navegacion-sigue");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("navegacion-sigue-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);

                // El usuario mueve el mapa: la cámara se suelta y el botón pasa a "Volver a centrar"
                camara.SimularGesto();
                camara.pivote += new Vector3(120f, 0f, 160f);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var boton = pantalla.BotonUbicacion;
                Debug.Log($"PriceMap: tras mover el mapa: {pantalla.EstadoCamara}; icono {boton?.Icono}; botón \"{Textos.T(pantalla.ClaveBotonUbicacion())}\"");
                if (pantalla.EstadoCamara != UI.EstadoSeguimiento.Suelto || boton == null || boton.Icono != UI.Icono.Recentrar)
                    Debug.LogError("PriceMap: tras mover el mapa el botón de ubicación no es «Volver a centrar».");
                yield return Capturar("volver-centrar");
                pantalla.TocarUbicacion();
                yield return null;
                if (pantalla.EstadoCamara != UI.EstadoSeguimiento.Siguiendo || boton.Icono != UI.Icono.Navegar)
                    Debug.LogError("PriceMap: «Volver a centrar» no vuelve a seguir.");
                pantalla.QuitarRuta();
                yield return null;
                if (nav.Activa || pantalla.EstadoCamara != UI.EstadoSeguimiento.Apagado || boton.Icono != UI.Icono.Navegar)
                    Debug.LogError("PriceMap: al terminar la ruta la cámara y el botón no vuelven a lo de siempre.");
            }
            finally
            {
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            // La cámara se queda inclinada donde estaba al terminar: vuelve a la vista de siempre para lo que sigue
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Historia 2.7 (parte 2c), capturas "navegacion-flecha" (claro y oscuro) y "sin-senal": Ir a Clínica Areas en
        /// coche, la ubicación falsa a la mitad de Calle Regina y la cámara siguiendo: la posición es la flecha hacia arriba,
        /// sin cono. Después la ubicación deja de dar lecturas: a los 10 s el disco se atenúa, sale la pastilla "Buscando
        /// señal GPS" bajo la tarjeta de arriba y TalkBack lo anuncia; al volver las lecturas se va con "Señal GPS
        /// recuperada". Al terminar la ruta vuelve el círculo.
        /// </summary>
        IEnumerator NavegacionFlecha()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            var marcador = pantalla?.MarcadorPosicion;
            if (lugar == null || pantalla.Navegacion == null || ubicacionCaptura == null || camara == null || marcador == null)
            { Debug.LogError("PriceMap: no se puede capturar la flecha."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            var anuncios = new List<string>();
            void Anotar(string t) => anuncios.Add(t);
            AccesibilidadPantalla.AnuncioPedido += Anotar;
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                var nav = pantalla.Navegacion;
                if (!nav.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                var a = CalleCoche[3];
                var b = CalleCoche[4];
                var mitad = new Coordenada((a.Latitud + b.Latitud) / 2 - 0.00003, (a.Longitud + b.Longitud) / 2 + 0.000025);
                ubicacionCaptura.Mover(mitad);
                yield return new WaitForSeconds(3.5f); // la transición
                yield return new WaitForEndOfFrame();
                Debug.Log($"PriceMap: flecha: visible {marcador.FlechaVisible}, ángulo {marcador.AnguloFlecha:F1}° (rumbo {pantalla.RumboCamara:F0}°, giro {mapa.Giro:F0}°), " +
                          $"cono {marcador.ConoVisible}, círculo {marcador.Punto.resolvedStyle.display}, atenuada {marcador.Atenuado}");
                if (!marcador.FlechaVisible || marcador.ConoVisible) Debug.LogError("PriceMap: en coche la posición no es la flecha sin cono.");
                if (Mathf.Abs(Mathf.DeltaAngle(marcador.AnguloFlecha, 0f)) > 3f) Debug.LogError("PriceMap: con la cámara siguiendo, la flecha no apunta hacia arriba.");
                if (pantalla.PastillaSenal.Visible) Debug.LogError("PriceMap: con lecturas del GPS ha salido «Buscando señal GPS».");
                yield return Capturar("navegacion-flecha");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("navegacion-flecha-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);

                // Sin lecturas del GPS: a los 10 s, atenuada y la pastilla
                anuncios.Clear();
                ubicacionCaptura.SinSenal = true;
                yield return new WaitForSeconds((float)ParametrosNegocio.NavegacionSinSenalSegundos + 1.5f);
                yield return new WaitForEndOfFrame();
                var pastilla = pantalla.PastillaSenal;
                Debug.Log($"PriceMap: sin señal: {nav.SinSenal}; pastilla \"{pastilla.Texto.text}\" visible {pastilla.Visible} en {pastilla.Texto.worldBound} " +
                          $"(tarjeta de arriba {pantalla.TarjetaManiobra.worldBound}); atenuada {marcador.Atenuado} (disco {marcador.Disco.resolvedStyle.opacity:F2}, flecha {marcador.Flecha.resolvedStyle.opacity:F2}, marcador {marcador.resolvedStyle.opacity:F2}); " +
                          $"anuncios: {string.Join(" | ", anuncios)}");
                if (!nav.SinSenal || !pastilla.Visible || pastilla.Texto.text != Textos.T(ClavesTexto.SenalBuscando))
                    Debug.LogError("PriceMap: sin lecturas del GPS no ha salido «Buscando señal GPS».");
                if (!marcador.Atenuado || !marcador.FlechaVisible || Mathf.Abs(marcador.Disco.resolvedStyle.opacity - MarcadorPosicion.OpacidadDiscoSinSenal) > 0.01f
                    || marcador.resolvedStyle.opacity < 1f || marcador.Flecha.resolvedStyle.opacity < 1f)
                    Debug.LogError("PriceMap: sin señal no está atenuado solo el disco de la flecha.");
                if (pastilla.Texto.worldBound.yMin < pantalla.TarjetaManiobra.worldBound.yMax)
                    Debug.LogError("PriceMap: la pastilla no está bajo la tarjeta de arriba.");
                if (!anuncios.Contains(Textos.T(ClavesTexto.SenalBuscando))) Debug.LogError("PriceMap: TalkBack no anuncia «Buscando señal GPS».");
                yield return Capturar("sin-senal");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                if (!pastilla.Visible || !marcador.Atenuado) Debug.LogError("PriceMap: en oscuro no se ve la pastilla o el disco no está atenuado.");
                yield return Capturar("sin-senal-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);

                // Vuelven las lecturas
                ubicacionCaptura.SinSenal = false;
                yield return null;
                yield return null;
                if (nav.SinSenal || pastilla.Visible || marcador.Atenuado || !anuncios.Contains(Textos.T(ClavesTexto.SenalRecuperada)))
                    Debug.LogError("PriceMap: al volver la señal no se ha ido la pastilla o no se ha anunciado «Señal GPS recuperada».");
                pantalla.QuitarRuta();
                yield return null;
                yield return null;
                if (nav.Activa || marcador.FlechaVisible || marcador.Atenuado) Debug.LogError("PriceMap: al terminar la ruta no vuelve el círculo.");
            }
            finally
            {
                AccesibilidadPantalla.AnuncioPedido -= Anotar;
                ubicacionCaptura.SinSenal = false;
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Historia 2.8, capturas "voz" y "voz-oscuro": Ir a Clínica Areas en coche y, navegando, tocar el botón de voz de la
        /// columna (encima de "Volver a centrar"): la fila de cristal con los tres modos sale a su derecha, con el elegido
        /// en el acento. Elegir "Solo las importantes" la cierra, cambia el icono del botón y lo anuncia; se deja el modo
        /// como estaba. Al terminar la ruta el botón de voz se va.
        /// </summary>
        IEnumerator NavegacionVoz()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            if (lugar == null || pantalla.Navegacion == null || pantalla.Voz == null || pantalla.BotonVoz == null || ubicacionCaptura == null || camara == null)
            { Debug.LogError("PriceMap: no se puede capturar el botón de voz."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var vozGuardada = preferencias.Leer(ServicioVoz.ClavePreferencia);
            var modoAntes = pantalla.Voz.Modo;
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            var anuncios = new List<string>();
            void Anotar(string t) => anuncios.Add(t);
            AccesibilidadPantalla.AnuncioPedido += Anotar;
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.Voz.Elegir(ModoVoz.Todo);
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                if (!pantalla.Navegacion.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                var a = CalleCoche[3];
                var b = CalleCoche[4];
                ubicacionCaptura.Mover(new Coordenada((a.Latitud + b.Latitud) / 2 - 0.00003, (a.Longitud + b.Longitud) / 2 + 0.000025));
                yield return new WaitForSeconds(3.5f); // la transición
                if (!pantalla.BotonVozVisible) Debug.LogError("PriceMap: navegando no se ve el botón de voz.");
                pantalla.BotonVoz.Pulsar();
                yield return new WaitForSeconds(0.5f);
                yield return new WaitForEndOfFrame();
                var fila = pantalla.FilaVoz;
                var boton = pantalla.BotonVoz;
                var ubicacionBoton = pantalla.BotonUbicacion;
                Debug.Log($"PriceMap: voz: botón {boton.worldBound} (icono {boton.Icono}), ubicación {ubicacionBoton?.worldBound}, fila abierta {fila.Abierta} en {fila.worldBound}, " +
                          $"elegido {fila.Elegido}");
                if (!fila.Abierta || fila.resolvedStyle.display == DisplayStyle.None) Debug.LogError("PriceMap: al tocar el botón de voz no se abre la fila.");
                if (ubicacionBoton != null && boton.worldBound.yMax > ubicacionBoton.worldBound.yMin + 1f)
                    Debug.LogError("PriceMap: el botón de voz no está encima del de ubicación.");
                if (fila.worldBound.xMin < boton.worldBound.xMax) Debug.LogError("PriceMap: la fila de la voz no sale a la derecha del botón.");
                foreach (var m in UI.FilaVoz.Modos)
                {
                    var o = fila.Opcion(m).worldBound;
                    if (o.width < 47.5f || o.height < 47.5f) Debug.LogError($"PriceMap: el icono {m} de la fila mide {o.width:F1}×{o.height:F1} dp.");
                }
                yield return Capturar("voz");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("voz-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);

                anuncios.Clear();
                fila.Opcion(ModoVoz.Importante).Pulsar();
                yield return null;
                if (fila.Abierta || pantalla.Voz.Modo != ModoVoz.Importante || boton.Icono != UI.Icono.VozImportante
                    || !anuncios.Contains(Textos.T(ClavesTexto.VozImportante)))
                    Debug.LogError("PriceMap: elegir «Solo las importantes» no cierra la fila, no cambia el icono o no se anuncia.");
                pantalla.QuitarRuta();
                yield return null;
                if (pantalla.BotonVozVisible) Debug.LogError("PriceMap: al terminar la ruta sigue el botón de voz.");
            }
            finally
            {
                AccesibilidadPantalla.AnuncioPedido -= Anotar;
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                pantalla.Voz.Elegir(modoAntes);
                if (vozGuardada == null) preferencias.Borrar(ServicioVoz.ClavePreferencia);
                else preferencias.Guardar(ServicioVoz.ClavePreferencia, vozGuardada);
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Historia 2.9, capturas "llegada" (claro) y "llegada-oscuro": Ir a Clínica Areas en coche y la ubicación falsa por
        /// la última calle hasta menos de 30 m: en el sitio de la tarjeta de arriba, "Has llegado" con la marca y el destino;
        /// abajo, solo "Finalizar ruta" y el aviso del cierre; sin línea ni botón de voz y con la cámara siguiendo. Atrás no
        /// la termina y "Finalizar ruta" sí, con motivo Llegada. También mide la tarjeta y la hoja con la fuente al 200 %.
        /// </summary>
        IEnumerator Llegada()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            if (lugar == null || pantalla.Navegacion == null || pantalla.HojaLlegada == null || ubicacionCaptura == null || camara == null)
            { Debug.LogError("PriceMap: no se puede capturar la llegada."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            pantalla.Rutas.VaciarCache();
            var anuncios = new List<string>();
            void Anotar(string t) => anuncios.Add(t);
            var motivos = new List<MotivoFinRuta>();
            void AnotarMotivo(MotivoFinRuta m) => motivos.Add(m);
            AccesibilidadPantalla.AnuncioPedido += Anotar;
            pantalla.Navegacion.RutaTerminada += AnotarMotivo;
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                var nav = pantalla.Navegacion;
                if (!nav.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                var a = CalleCoche[12];
                var b = CalleCoche[13];
                Coordenada Entre(double t) => new Coordenada(a.Latitud + (b.Latitud - a.Latitud) * t, a.Longitud + (b.Longitud - a.Longitud) * t);
                ubicacionCaptura.Mover(Entre(0.1));
                yield return new WaitForSeconds(2.5f);
                if (nav.Llegado) Debug.LogError("PriceMap: a más de 30 m ya ha llegado.");
                anuncios.Clear();
                ubicacionCaptura.Mover(Entre(0.6));
                yield return new WaitForSeconds(3f); // la transición de la cámara
                yield return new WaitForEndOfFrame();
                ComprobarLlegada("claro", anuncios);
                yield return Capturar("llegada");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                ComprobarLlegada("oscuro", null);
                yield return Capturar("llegada-oscuro");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);

                // Fuente al 200 %: nada se corta
                EscalaFuente.Forzada = () => 2f;
                EscalaFuente.Aplicar(pantalla.HojaLlegada, 2f);
                EscalaFuente.Aplicar(pantalla.TarjetaLlegada, 2f);
                yield return null;
                yield return new WaitForEndOfFrame();
                ComprobarLlegada("200 %", null);
                EscalaFuente.Forzada = null;
                EscalaFuente.Aplicar(pantalla.HojaLlegada, EscalaFuente.Sistema);
                EscalaFuente.Aplicar(pantalla.TarjetaLlegada, EscalaFuente.Sistema);
                yield return null;

                pantalla.Atras();
                yield return null;
                if (!pantalla.LlegadaVisible) Debug.LogError("PriceMap: atrás ha quitado «Has llegado».");
                pantalla.HojaLlegada.PulsarFinalizar();
                yield return null;
                Debug.Log($"PriceMap: tras «Finalizar ruta» en el destino: motivos {string.Join(", ", motivos)}; ruta activa {pantalla.RutaActiva}; cápsula visible {pantalla.Buscador.Visible}");
                if (nav.Activa || pantalla.RutaActiva || !pantalla.Buscador.Visible || motivos.LastOrDefault() != MotivoFinRuta.Llegada)
                    Debug.LogError("PriceMap: «Finalizar ruta» en el destino no ha terminado la ruta con motivo Llegada.");
            }
            finally
            {
                AccesibilidadPantalla.AnuncioPedido -= Anotar;
                pantalla.Navegacion.RutaTerminada -= AnotarMotivo;
                EscalaFuente.Forzada = null;
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.QuitarRuta();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>"Has llegado" a la vista en su sitio, con sus textos enteros y sin las tarjetas de navegar; Debug.LogError si no.</summary>
        void ComprobarLlegada(string caso, List<string> anuncios)
        {
            var arriba = pantalla.TarjetaLlegada;
            var hoja = pantalla.HojaLlegada;
            var ubic = pantalla.BotonUbicacion?.worldBound;
            Debug.Log($"PriceMap: llegada ({caso}): \"{arriba.Titulo.text}\" / \"{arriba.Destino.text}\" {arriba.worldBound} (marca {arriba.Marca.worldBound}); " +
                      $"hoja {hoja.worldBound}: \"{hoja.TextoFinalizar.text}\" {hoja.Finalizar.worldBound}, \"{hoja.Aviso.text}\" {hoja.Aviso.worldBound}; " +
                      $"ubicación {ubic}; cámara {pantalla.EstadoCamara}; TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}" +
                      (anuncios != null ? $"; anuncios: {string.Join(" | ", anuncios)}" : ""));
            if (!pantalla.LlegadaVisible || arriba.resolvedStyle.display == DisplayStyle.None || hoja.resolvedStyle.display == DisplayStyle.None)
            { Debug.LogError($"PriceMap: no se ve «Has llegado» ({caso})."); return; }
            if (pantalla.TarjetaManiobra.resolvedStyle.display != DisplayStyle.None || pantalla.TarjetaRuta.resolvedStyle.display != DisplayStyle.None)
                Debug.LogError($"PriceMap: con «Has llegado» ({caso}) siguen las tarjetas de navegar.");
            if (pantalla.BotonVozVisible) Debug.LogError($"PriceMap: con «Has llegado» ({caso}) sigue el botón de voz.");
            if (pantalla.EstadoCamara != UI.EstadoSeguimiento.Siguiendo) Debug.LogError($"PriceMap: al llegar ({caso}) la cámara ha dejado de seguir.");
            if (hoja.Finalizar.worldBound.height < 51.5f) Debug.LogError($"PriceMap: «Finalizar ruta» ({caso}) mide menos de 52 dp de alto.");
            if (ubic.HasValue && ubic.Value.yMax > hoja.worldBound.yMin) Debug.LogError($"PriceMap: el botón de ubicación ({caso}) queda debajo de la hoja.");
            foreach (var (texto, contenedor) in new[] { (arriba.Titulo, (VisualElement)arriba), (arriba.Destino, arriba), (hoja.TextoFinalizar, hoja.Finalizar), (hoja.Aviso, hoja) })
            {
                var t = texto.worldBound;
                var c = contenedor.worldBound;
                if (t.xMin < c.xMin - 0.5f || t.xMax > c.xMax + 0.5f || t.yMin < c.yMin - 0.5f || t.yMax > c.yMax + 0.5f)
                    Debug.LogError($"PriceMap: «{texto.text}» ({caso}) se sale de su sitio: {t} en {c}.");
            }
            if (anuncios != null && anuncios.Count(x => x == Textos.T(ClavesTexto.LlegadaAnuncio, arriba.Destino.text)) != 1)
                Debug.LogError("PriceMap: TalkBack no anuncia la llegada una vez.");
        }
    }
}
