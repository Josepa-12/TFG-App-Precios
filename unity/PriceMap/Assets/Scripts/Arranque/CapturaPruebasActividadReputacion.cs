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
        /// Historia 6.1: «Tu actividad» (maqueta B del 02/12/2026), desde el perfil de un cliente: con cuatro aportes (confirmación,
        /// otro precio, pionero y un tramo) en «Aportes» ("actividad", "-oscuro"), sin ninguno ("actividad-vacia") y con el texto
        /// al 200 % ("actividad-200").
        /// </summary>
        IEnumerator Actividad()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null || almacenCaptura == null) { Debug.LogError("PriceMap: no hay cuentas para la actividad."); yield break; }
            if (cuentas.Actividad == null) { Debug.LogError("PriceMap: no hay ServicioActividad en la captura."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            string Ruta(int i) => ServicioCuentas.RutaUsuario(ana.Uid) + "/" + AportesFirestore.ColeccionAportes + "/a" + i.ToString("D19");
            void Aporte(int i, string lugar, string concepto, int cent, string tipo, double minutos) =>
                almacenCaptura.Poner(Ruta(i), new Dictionary<string, object>
                {
                    ["lugarId"] = lugar, ["conceptoId"] = concepto, ["forma"] = "fijo", ["importeCent"] = cent, ["tipo"] = tipo,
                    ["creado"] = DateTime.UtcNow.AddMinutes(-minutos), ["visitaId"] = lugar + "_20261201",
                });
            void Datos(bool con)
            {
                for (int i = 1; i <= 4; i++) almacenCaptura.Poner(Ruta(i), null);
                if (!con) return;
                const string lugar = "bar-cachon";
                Aporte(1, lugar, "cafe", 250, "confirmacion", 20);
                almacenCaptura.Poner(Ruta(2), new Dictionary<string, object>
                {
                    ["lugarId"] = lugar, ["conceptoId"] = TramoGasto.ConceptoGasto, ["forma"] = "tramo", ["minCent"] = 1000, ["maxCent"] = 2000,
                    ["creado"] = DateTime.UtcNow.AddHours(-26), ["visitaId"] = lugar + "_20261130",
                });
                Aporte(3, lugar, "menu-del-dia", 1200, "pionero", 60 * 24 * 4);
                Aporte(4, lugar, "cafe", 275, "distinto", 60 * 24 * 12);
            }
            void Cerrar() { for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras(); }
            bool Abrir(bool con)
            {
                almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid),
                    new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = XpCaptura });
                Datos(con);
                if (cuentas.Usuario != ana) cuentasCaptura.Poner(ana);
                pantalla.TocarAvatar();
                pantalla.Perfil?.FilaDe(ClavesTexto.ActividadFila)?.Pulsar();
                if (pantalla.ActividadAbierta) return true;
                Debug.LogError("PriceMap: la fila «Ver mi actividad» no abre la actividad.");
                return false;
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    if (!Abrir(true)) yield break;
                    yield return new WaitForSeconds(0.7f);
                    if (pantalla.Actividad.FilasAportes.Count != 4) Debug.LogError($"PriceMap: la actividad enseña {pantalla.Actividad.FilasAportes.Count} aportes y no 4.");
                    yield return Capturar("actividad" + sufijo);
                    if (sufijo == "")
                    {
                        Cerrar();
                        if (!Abrir(false)) yield break;
                        yield return new WaitForSeconds(0.6f);
                        if (pantalla.Actividad.Vacio == null) Debug.LogError("PriceMap: la actividad sin aportes no enseña su texto.");
                        yield return Capturar("actividad-vacia");
                    }
                    pantalla.Atras();
                    if (pantalla.ActividadAbierta || !pantalla.PerfilAbierto) Debug.LogError("PriceMap: atrás en la actividad no vuelve al perfil.");
                    Cerrar();
                }
                tema.Alternar();
                yield return new WaitForSeconds(1f);
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    if (!Abrir(true)) yield break;
                    yield return new WaitForSeconds(0.8f);
                    if (ancho == AnchoMovilDp) yield return Capturar("actividad-200");
                    Cerrar();
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                Cerrar();
                Datos(false);
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// Historia 5.4: la reputación (maqueta A del 02/12/2026). Fiable con 12 aportes: el perfil con su etiqueta
        /// ("reputacion", "-oscuro"), la hoja de detalle ("reputacion-hoja", "-oscuro"), la recompensa que sube de Nueva a
        /// Fiable ("reputacion-recompensa", "-oscuro") y, con el texto al 200 %, el perfil y la hoja ("reputacion-200",
        /// "reputacion-hoja-200").
        /// </summary>
        IEnumerator Reputacion()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null || almacenCaptura == null) { Debug.LogError("PriceMap: no hay cuentas para la reputación."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            void Cerrar() { for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras(); }
            bool Abrir()
            {
                almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid),
                    new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = XpCaptura, [AportesFirestore.CampoAportes] = 12L });
                if (cuentas.Usuario != ana) cuentasCaptura.Poner(ana);
                pantalla.TocarAvatar();
                var etiqueta = pantalla.Perfil?.Reputacion;
                if (etiqueta != null && etiqueta.style.display.value != DisplayStyle.None && etiqueta.Reputacion == Dominio.Reputacion.Fiable) return true;
                Debug.LogError("PriceMap: el perfil no enseña la reputación Fiable.");
                return false;
            }
            void Comprobar(string caso, VisualElement vista)
            {
                int malos = 0; string ejemplo = "-";
                void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
                int textos = RevisarTextos(vista, Mal);
                var e = pantalla.Perfil?.Reputacion;
                if (e != null && e.style.display.value != DisplayStyle.None && e.worldBound.xMax > pantalla.Perfil.worldBound.xMax + 0.5f) Mal("la etiqueta se sale");
                Debug.Log($"PriceMap: reputación ({caso}): {textos} textos; mal {malos} ({ejemplo}); TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
                if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: la reputación ({caso}) tiene {malos} fallos: {ejemplo}");
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.7f);
                    Comprobar("perfil" + sufijo, pantalla.Perfil);
                    yield return Capturar("reputacion" + sufijo);
                    pantalla.Perfil.Reputacion.Pulsar();
                    yield return new WaitForSeconds(0.5f);
                    if (pantalla.Perfil.Vista != VistaPerfil.Reputacion) { Debug.LogError("PriceMap: la etiqueta no abre la hoja."); yield break; }
                    Comprobar("hoja" + sufijo, pantalla.Perfil);
                    yield return Capturar("reputacion-hoja" + sufijo);
                    pantalla.Atras();
                    if (pantalla.Perfil.Vista != VistaPerfil.Perfil || !pantalla.PerfilAbierto) Debug.LogError("PriceMap: atrás en la hoja no vuelve al perfil.");
                    Cerrar();
                    // La recompensa del aporte que lleva de 4 a 5 aportes: «¡Ahora eres Fiable!»
                    typeof(PantallaMapa).GetMethod("MostrarRecompensa", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        ?.Invoke(pantalla, new object[] { new Recompensa(10, 15, false), XpCaptura, "Bar Cachón", false, 4L });
                    yield return new WaitForSeconds(0.8f);
                    var recompensa = pantalla.RecompensaVista;
                    if (recompensa == null || recompensa.Asciende != Dominio.Reputacion.Fiable) Debug.LogError("PriceMap: la recompensa no avisa de que ahora eres Fiable.");
                    else
                    {
                        Debug.Log($"PriceMap: reputación (recompensa{sufijo}): {recompensa.Anuncio}");
                        yield return Capturar("reputacion-recompensa" + sufijo);
                    }
                    pantalla.RecompensaVista?.Cerrar();
                    yield return new WaitForSeconds(0.3f);
                }
                tema.Alternar();
                yield return new WaitForSeconds(1f);

                // Con el texto del sistema al 200 %: la etiqueta y la hoja sin cortes
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.8f);
                    Comprobar($"perfil al 200 % con {ancho:F0} dp", pantalla.Perfil);
                    if (ancho == AnchoMovilDp) yield return Capturar("reputacion-200");
                    pantalla.Perfil.Reputacion.Pulsar();
                    yield return new WaitForSeconds(0.6f);
                    Comprobar($"hoja al 200 % con {ancho:F0} dp", pantalla.Perfil);
                    if (ancho == AnchoMovilDp) yield return Capturar("reputacion-hoja-200");
                    Cerrar();
                    // La tarjeta «¡Ahora eres Fiable!» de la recompensa, con la misma comprobación de texto cortado
                    typeof(PantallaMapa).GetMethod("MostrarRecompensa", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        ?.Invoke(pantalla, new object[] { new Recompensa(10, 15, false), XpCaptura, "Bar Cachón", false, 4L });
                    yield return new WaitForSeconds(0.8f);
                    if (pantalla.RecompensaVista == null) Debug.LogError("PriceMap: no sale la recompensa al 200 %.");
                    else
                    {
                        Comprobar($"recompensa al 200 % con {ancho:F0} dp", pantalla.RecompensaVista);
                        var tarjeta = pantalla.RecompensaVista.TarjetaReputacion;
                        if (tarjeta.worldBound.xMin < pantalla.RecompensaVista.worldBound.xMin - 0.5f || tarjeta.worldBound.xMax > pantalla.RecompensaVista.worldBound.xMax + 0.5f)
                            Debug.LogError($"PriceMap: la tarjeta de la reputación se sale al 200 % con {ancho:F0} dp.");
                        if (ancho == AnchoMovilDp) yield return Capturar("reputacion-recompensa-200");
                        pantalla.RecompensaVista.Cerrar();
                    }
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
                pantalla.RecompensaVista?.Cerrar();
                Cerrar();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                RestaurarAnchoYFuente();
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            yield return new WaitForSeconds(0.5f);
        }
    }
}
