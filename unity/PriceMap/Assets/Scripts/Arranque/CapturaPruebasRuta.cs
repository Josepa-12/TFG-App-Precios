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
        /// «Cómo llegar» (parte 5b), capturas "como-llegar", "como-llegar-oscuro" y "como-llegar-200": desde la ficha de
        /// Clínica Areas, Ir abre la hoja con tres rutas. Comprueba que las tres caben enteras entre el borde de arriba y la
        /// hoja, sus etiquetas y sus tarjetas, que no se ven la píldora, la cápsula ni la ficha, y que tocar la línea de la
        /// segunda la elige sin empezar (la oscura). Con la fuente al 200 %, que la lista se desplaza. Después, «Iniciar»:
        /// primero la cámara y luego las tarjetas.
        /// </summary>
        IEnumerator ComoLlegar()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            if (lugar == null || pantalla.Navegacion == null || pantalla.ComoLlegar == null || camara == null)
            { Debug.LogError("PriceMap: no se puede capturar «Cómo llegar»."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            var fuenteAntes = EscalaFuente.Forzada;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 23, 22, 47, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarOpciones();
                yield return new WaitForSeconds(2f); // teselas del encuadre
                yield return new WaitForEndOfFrame();
                ComprobarComoLlegar("claro", 0);
                yield return Capturar("como-llegar");
                yield return new WaitForSeconds(1f);

                // Tocar la línea de la segunda (por el norte) la elige
                pantalla.TocarMapa(mapa.Proyectar(CalleCocheNorte[19]), pantalla.EscalaDp);
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                ComprobarComoLlegar("oscuro", 1);
                yield return Capturar("como-llegar-oscuro");
                yield return new WaitForSeconds(1f);
                tema.Alternar();

                // Texto del sistema al 200 %
                EscalaFuente.Forzada = () => 2f;
                EscalaFuente.Aplicar(pantalla.ComoLlegar, 2f);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                var lista = pantalla.ComoLlegar.Lista;
                Debug.Log($"PriceMap: cómo llegar al 200 %: hoja {pantalla.ComoLlegar.worldBound}; lista {lista.contentContainer.layout.height:F0} dp en {lista.contentViewport.layout.height:F0}");
                if (lista.contentContainer.layout.height <= lista.contentViewport.layout.height) Debug.LogError("PriceMap: con el texto al 200 % la lista no se desplaza.");
                yield return Capturar("como-llegar-200");
                yield return new WaitForSeconds(1f);
                EscalaFuente.Forzada = fuenteAntes;
                EscalaFuente.Aplicar(pantalla.ComoLlegar, EscalaFuente.Sistema);
                yield return null;

                // «Iniciar» de la segunda: primero la cámara, después las tarjetas
                pantalla.ComoLlegar.Tarjetas[1].PulsarIniciar();
                yield return null;
                if (!pantalla.AcercandoCamara || pantalla.TarjetasRutaVisibles || pantalla.Navegacion.Activa)
                    Debug.LogError("PriceMap: tras «Iniciar» la cámara no va primero al cursor.");
                yield return EsperarTarjetas();
                Debug.Log($"PriceMap: tras «Iniciar»: navegando {pantalla.Navegando}; cámara a {camara.distancia:F0} m, inclinada {camara.inclinacion:F0}°; {pantalla.RutaDibujada?.Puntos.Count ?? 0} puntos");
                if (!pantalla.Navegando || pantalla.RutaDibujada.Puntos.Count != CalleCocheNorte.Length) Debug.LogError("PriceMap: «Iniciar» no ha empezado la segunda ruta.");
                if (camara.distancia > ParametrosNegocio.CamaraSeguirDistanciaCoche * 1.2f) Debug.LogError("PriceMap: las tarjetas han salido antes de llegar la cámara.");
            }
            finally
            {
                EscalaFuente.Forzada = fuenteAntes;
                if (pantalla.EligiendoRuta) pantalla.CerrarFicha();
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

        /// <summary>La hoja con las tres rutas, la elegida resaltada, y todas encuadradas encima; Debug.LogError si no.</summary>
        void ComprobarComoLlegar(string caso, int elegida)
        {
            var hoja = pantalla.ComoLlegar;
            float escala = pantalla.EscalaDp;
            Debug.Log($"PriceMap: cómo llegar ({caso}): hoja {hoja.worldBound}; {hoja.Titulo.text} {hoja.Destino.text}; coche \"{hoja.Coche.Tiempo.text}\", a pie \"{hoja.APie.Tiempo.text}\"; " +
                      string.Join(" / ", hoja.Tarjetas.Where(t => t.Visible).Select(t => $"{t.Minutos.text} · {t.Detalle.text}{(t.Elegida ? " (elegida)" : "")} {t.worldBound}")) +
                      $"; TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (!pantalla.EligiendoRuta || hoja.Rutas != 3) { Debug.LogError($"PriceMap: «Cómo llegar» ({caso}) no enseña tres rutas."); return; }
            if (hoja.Elegida != elegida || !hoja.Tarjetas[elegida].Elegida) Debug.LogError($"PriceMap: la elegida ({caso}) es la {hoja.Elegida + 1} y no la {elegida + 1}.");
            if (pantalla.Navegacion.Activa) Debug.LogError($"PriceMap: «Cómo llegar» ({caso}) ha empezado la navegación.");
            float suelo = hoja.worldBound.yMin / escala;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var r in pantalla.OpcionesRuta)
                foreach (var c in r.Puntos)
                {
                    var p = mapa.Proyectar(c);
                    x0 = Mathf.Min(x0, p.X); y0 = Mathf.Min(y0, p.Y); x1 = Mathf.Max(x1, p.X); y1 = Mathf.Max(y1, p.Y);
                }
            Debug.Log($"PriceMap: cómo llegar ({caso}): rutas en x {x0:F0}–{x1:F0}, y {y0:F0}–{y1:F0} px; hoja desde y {suelo:F0} (pantalla {Screen.width}×{Screen.height})");
            if (y0 < 0f || y1 > suelo || x0 < 0f || x1 > Screen.width) Debug.LogError($"PriceMap: las rutas ({caso}) no caben enteras encima de la hoja.");
            foreach (var e in pantalla.MinutosRuta.Etiquetas)
                if (!e.Visible || e.Texto.worldBound.width <= 0f || e.Texto.worldBound.yMax > hoja.worldBound.yMin)
                    Debug.LogError($"PriceMap: la etiqueta \"{e.Texto.text}\" ({caso}) no se ve encima de la hoja ({e.Texto.worldBound}).");
            foreach (var t in hoja.Tarjetas)
                if (t.Iniciar.worldBound.height < 47.5f) Debug.LogError($"PriceMap: «Iniciar» ({caso}) mide {t.Iniciar.worldBound}.");
            if (hoja.Tarjetas[2].worldBound.yMax > Screen.height * escala) Debug.LogError($"PriceMap: la tercera ruta ({caso}) no cabe en la hoja.");
            if (pantalla.Pildora != null && pantalla.Pildora.parent.resolvedStyle.display != DisplayStyle.None) Debug.LogError($"PriceMap: eligiendo ruta ({caso}) se ve la píldora.");
            if (pantalla.Buscador.Visible) Debug.LogError($"PriceMap: eligiendo ruta ({caso}) se ve la cápsula.");
            if (pantalla.Ficha.resolvedStyle.display != DisplayStyle.None) Debug.LogError($"PriceMap: eligiendo ruta ({caso}) se ve la ficha.");
        }

        /// <summary>
        /// Historia 2.6 (parte 2a), capturas "ruta" (claro, coche) y "ruta-oscuro" (a pie): desde la ficha de Clínica
        /// Areas, Ir e Iniciar dibujan la ruta por las calles (RutasFalsas) y enseñan las dos tarjetas, con la cámara en el
        /// usuario. Comprueba que no se ven la píldora, el botón de tema ni la cápsula, y que el botón de ubicación queda
        /// encima de la tarjeta de abajo. La segunda reabre la ficha desde la
        /// tarjeta, elige "A pie" e Ir. Al acabar, atrás no quita la ruta y «Finalizar ruta» sí; deja el tema y la preferencia como estaban.
        /// </summary>
        IEnumerator Ruta()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            if (lugar == null || pantalla.Rutas == null || pantalla.TarjetaRuta == null) { Debug.LogError("PriceMap: no se puede capturar la ruta."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                ComprobarRuta("coche");
                yield return Capturar("ruta");
                yield return new WaitForSeconds(1f);

                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                pantalla.ReabrirFichaRuta();
                yield return new WaitForSeconds(1f);
                if (!pantalla.FichaAbierta) Debug.LogError("PriceMap: reabrir la ficha desde la ruta no ha funcionado.");
                pantalla.Ficha.Acciones.Tocar(ModoViaje.APie);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                ComprobarRuta("a pie");
                yield return Capturar("ruta-oscuro");
                yield return new WaitForSeconds(1f);
                pantalla.Atras();
                yield return null;
                if (!pantalla.RutaActiva || !pantalla.TarjetasRutaVisibles) Debug.LogError("PriceMap: el botón atrás ha quitado la ruta.");
                pantalla.QuitarRuta();
                yield return null;
                Debug.Log($"PriceMap: tras «Finalizar ruta», ruta activa {pantalla.RutaActiva}; cápsula visible {pantalla.Buscador.Visible}");
                if (pantalla.RutaActiva || !pantalla.Buscador.Visible) Debug.LogError("PriceMap: «Finalizar ruta» no ha quitado la ruta.");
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

        /// <summary>
        /// Historia 2.6 (parte 2b), capturas "ruta-aproximada" (claro, coche) y "ruta-aproximada-oscuro" (a pie): las
        /// rutas falsas fallan como sin conexión y la ruta sale de las calles de las teselas ya guardadas
        /// (RutasCallesGuardadas). Comprueba que es aproximada, que va por las calles (más de dos puntos), que las
        /// tarjetas llevan "≈", que el toast se ve bajo la tarjeta de arriba y lo que dice TalkBack. Vacía antes la
        /// caché (si no, saldría la ruta de la captura anterior) y al acabar devuelve la conexión, el tema y la preferencia.
        /// </summary>
        IEnumerator RutaAproximada()
        {
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            if (lugar == null || pantalla.Rutas == null || pantalla.TarjetaRuta == null) { Debug.LogError("PriceMap: no se puede capturar la ruta aproximada."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            sinConexion = true;
            pantalla.Rutas.VaciarCache();
            var anuncios = new List<string>();
            void Anotar(string t) => anuncios.Add(t);
            AccesibilidadPantalla.AnuncioPedido += Anotar;
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(2f);
                var fila = pantalla.Ficha.Acciones;
                Debug.Log($"PriceMap: ficha sin conexión: coche \"{fila.Coche.Tiempo.text}\" ({fila.Anuncio(ModoViaje.Coche)}), a pie \"{fila.APie.Tiempo.text}\" ({fila.Anuncio(ModoViaje.APie)})");
                if (!fila.Coche.Aproximados || !fila.APie.Aproximados) Debug.LogError("PriceMap: sin conexión la ficha no da los minutos aproximados.");
                fila.PulsarIr();
                yield return EsperarRuta();
                ComprobarRuta("aproximada, coche");
                ComprobarAproximada("coche", anuncios);
                yield return Capturar("ruta-aproximada");
                yield return new WaitForSeconds(3.5f); // se va el toast

                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                pantalla.ReabrirFichaRuta();
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.APie);
                anuncios.Clear();
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                ComprobarRuta("aproximada, a pie");
                ComprobarAproximada("a pie", anuncios);
                yield return Capturar("ruta-aproximada-oscuro");
                yield return new WaitForSeconds(1f);
            }
            finally
            {
                AccesibilidadPantalla.AnuncioPedido -= Anotar;
                sinConexion = false;
                pantalla.QuitarRuta();
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(1f);
        }

        /// <summary>
        /// Historia 1.8 (parte 2), captura "variantes": un lugar sintético (los datos reales no tienen variantes) con
        /// una franja que incluye la hora actual, días laborables y "con bono", abierto con PantallaMapa.AbrirFicha.
        /// Comprueba que la franja va destacada con "Ahora" y el centrado sobre la hoja.
        /// </summary>
        IEnumerator Variantes()
        {
            if (pantalla == null || pantalla.Ficha == null) { Debug.LogError("PriceMap: no hay ficha para las variantes."); yield break; }
            // La franja empieza una hora antes: el "ahora" del Arranque es de hace unos segundos
            int hora = DateTime.Now.Hour;
            var franja = CondicionVariante.Horario(TimeSpan.FromHours((hora + 23) % 24), TimeSpan.FromHours((hora + 2) % 24));
            var web = new Func<ValorPrecio, FuentesPrecio>(v =>
                new FuentesPrecio(Plantilla.Ocio, new PrecioWeb(v, "https://ejemplo.es/tarifas", DateTime.UtcNow.Date)));
            var variantes = new[]
            {
                new Variante("pista@franja", franja, web(ValorPrecio.Fijo(2400))),
                new Variante("pista@laborables", CondicionVariante.EnDias(DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                    DayOfWeek.Thursday, DayOfWeek.Friday), web(ValorPrecio.Fijo(1800))),
                new Variante("pista@con-bono", CondicionVariante.DeCliente("con-bono"), web(ValorPrecio.Desde(1500))),
            };
            var lugar = new Lugar("padel-captura", "Pádel de prueba", "Club de pádel", Plantilla.Ocio, PantallaMapa.VistaInicial,
                "Lugar sintético de la captura",
                conceptos: new[] { new Concepto("pista", "Pistas", "Pista de pádel", "hora", web(ValorPrecio.Fijo(2000)), variantes) });
            try
            {
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                yield return new WaitForEndOfFrame();
                var fila = pantalla.Ficha.Filas.FirstOrDefault();
                if (fila == null) { Debug.LogError("PriceMap: la ficha sintética no tiene el concepto."); yield break; }
                foreach (var v in fila.Variantes)
                    Debug.Log($"PriceMap:   variante {v.Variante.Id}: {(v.Vigente ? "[" + v.Chip.text + "] " : "")}{v.Texto}");
                if (fila.Variantes.Count != 3) Debug.LogError($"PriceMap: se esperaban 3 variantes y hay {fila.Variantes.Count}.");
                var vigente = fila.Variantes.Where(v => v.Vigente).ToList();
                if (vigente.Count != 1 || vigente[0].Variante.Id != "pista@franja" || vigente[0].Chip == null)
                    Debug.LogError("PriceMap: la franja de la hora actual no va destacada con \"Ahora\".");
                ComprobarCentrado(lugar);
                SolapesFicha("variantes");
                yield return Capturar("variantes");
                yield return new WaitForSeconds(1f);
            }
            finally
            {
                pantalla.CerrarFicha();
            }
        }
    }
}
