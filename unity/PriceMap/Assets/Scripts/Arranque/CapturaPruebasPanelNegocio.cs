using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Adaptadores.Firebase;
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
        /// Historia 8.5: «panel» (local verificado con un precio de cada estado, y los chips de dos locales), «panel-avisos» y
        /// «panel-ofertas» (solo en claro), «panel-pendiente» (el segundo local, sin verificar), todo en claro y oscuro, y
        /// «panel-200» con 200 % y 360 dp. Declaraciones, aportes, avisos y ofertas inventados solo en la captura (Clínica Areas
        /// verificada y Bar Cachón pendiente).
        /// </summary>
        IEnumerator PanelNegocio()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas?.Negocio == null || cuentas.Ofertas == null || cuentasCaptura == null || almacenCaptura == null)
            { Debug.LogError("PriceMap: no hay panel de negocio para capturar."); yield break; }
            var marcadores = pantalla.Capa.Marcadores.Select(m => m.Lugar).ToList();
            var bar = marcadores.FirstOrDefault(l => l.Id == "clinica-areas"); // el único con conceptos en los datos
            var otro = marcadores.FirstOrDefault(l => l.Id == "bar-cachon");
            if (bar == null || otro == null || bar.Conceptos.Count < 4) { Debug.LogError("PriceMap: faltan lugares o conceptos para el panel."); yield break; }
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            string uid = ana.Uid;
            var conceptos = bar.Conceptos.Take(4).ToList();
            var rutas = new List<string>();
            void Poner(string ruta, Dictionary<string, object> campos) { rutas.Add(ruta); almacenCaptura.Poner(ruta, campos); }
            // Un concepto declarado, uno con cuatro clientes, uno en revisión (tres puntos) y el último, como lo deje la web
            Poner("lugares/" + bar.Id + "/declaraciones/" + conceptos[0].Id, new Dictionary<string, object>
            {
                ["nombre"] = conceptos[0].Nombre, ["actualizado"] = DateTime.UtcNow.AddDays(-1), ["forma"] = "fijo", ["importeCent"] = 180L, ["consultar"] = false,
            });
            for (int i = 0; i < 4; i++)
                Poner(AportesPublicosAlmacen.Coleccion(bar.Id) + "/capturapanel00000000" + (i + 10), new Dictionary<string, object>
                {
                    ["lugarId"] = bar.Id, ["conceptoId"] = conceptos[1].Id, ["forma"] = "fijo", ["importeCent"] = 250L, ["creado"] = DateTime.UtcNow.AddDays(-i - 1),
                });
            Poner("lugares/" + bar.Id + "/avisos/capturapanelavis0001", new Dictionary<string, object>
            {
                ["lugarId"] = bar.Id, ["conceptoId"] = conceptos[2].Id, ["tipo"] = "precio_cambiado", ["peso"] = 2L, ["creado"] = DateTime.UtcNow.AddDays(-2),
            });
            Poner("lugares/" + bar.Id + "/avisos/capturapanelavis0002", new Dictionary<string, object>
            {
                ["lugarId"] = bar.Id, ["conceptoId"] = conceptos[2].Id, ["tipo"] = "no_se_ofrece", ["peso"] = 1L, ["creado"] = DateTime.UtcNow.AddDays(-5),
            });
            Poner("lugares/" + bar.Id + "/avisos/capturapanelavis0003", new Dictionary<string, object>
            {
                ["lugarId"] = bar.Id, ["conceptoId"] = "*", ["tipo"] = "cerrado", ["peso"] = 1L, ["creado"] = DateTime.UtcNow.AddDays(-90),
            });
            Poner("lugares/" + bar.Id + "/ofertas/capturapanelofer0001", new Dictionary<string, object>
            {
                ["texto"] = "2x1 en cañas de 18:00 a 20:00", ["precioCent"] = 990L, ["fin"] = ReglaOferta.FinDelDia(DateTime.Now.Date.AddDays(6)), ["creado"] = DateTime.UtcNow.AddHours(-3),
            });
            Poner("lugares/" + bar.Id + "/ofertas/capturapanelofer0002", new Dictionary<string, object>
            {
                ["texto"] = "Tapa gratis con cada caña", ["fin"] = ReglaOferta.FinDelDia(DateTime.Now.Date.AddDays(-4)), ["creado"] = DateTime.UtcNow.AddDays(-12),
            });
            Poner(ServicioCuentas.RutaUsuario(uid), new Dictionary<string, object> { ["tipo"] = "negocio" });
            Poner("usuarios/" + uid + "/locales/" + bar.Id, new Dictionary<string, object> { ["creado"] = DateTime.UtcNow.AddDays(-30) });
            Poner("usuarios/" + uid + "/locales/" + otro.Id, new Dictionary<string, object> { ["creado"] = DateTime.UtcNow.AddDays(-1) });
            Poner("propiedad/" + bar.Id, new Dictionary<string, object> { ["uid"] = uid, ["estado"] = "verificada" });
            Poner("propiedad/" + otro.Id, new Dictionary<string, object> { ["uid"] = uid, ["estado"] = "pendiente" });
            var temaAntes = tema.Actual;
            var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
            var ultimo = cuentas.Preferencias?.Leer(ServicioPanelNegocio.ClavePreferencia);
            try
            {
                cuentasCaptura.Poner(null); cuentasCaptura.Poner(ana);
                yield return new WaitForSeconds(0.5f);
                foreach (var oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    string sufijo = oscuro ? "-oscuro" : "";
                    pantalla.TocarAvatar();
                    yield return new WaitForSeconds(0.7f);
                    pantalla.AbrirPanelNegocio();
                    yield return new WaitForSeconds(1.5f);
                    var panel = pantalla.PanelNegocio;
                    if (panel == null) { Debug.LogError("PriceMap: «Mi negocio» no se abre."); yield break; }
                    panel.ElegirLocal(bar.Id); panel.Elegir(PestanaPanel.Precios);
                    yield return new WaitForSeconds(0.8f);
                    if (panel.FilasPrecios.Count != bar.Conceptos.Count || panel.EditarPrecios == null)
                    { Debug.LogError("PriceMap: el panel no lista los precios de Clínica Areas."); yield break; }
                    ComprobarPanel("panel" + sufijo);
                    yield return Capturar("panel" + sufijo);
                    if (!oscuro)
                    {
                        panel.Elegir(PestanaPanel.Avisos); yield return new WaitForSeconds(2f);
                        if (panel.FilasAvisos.Count != 3) { Debug.LogError("PriceMap: el panel no lista los tres avisos (" + panel.FilasAvisos.Count + ")."); yield break; }
                        ComprobarPanel("panel-avisos");
                        yield return Capturar("panel-avisos");
                        panel.Elegir(PestanaPanel.Ofertas); yield return new WaitForSeconds(0.4f);
                        if (panel.FilasOfertas.Count != 2) { Debug.LogError("PriceMap: el panel no lista las dos ofertas."); yield break; }
                        ComprobarPanel("panel-ofertas");
                        yield return Capturar("panel-ofertas");
                    }
                    panel.ElegirLocal(otro.Id);
                    yield return new WaitForSeconds(0.5f);
                    if (panel.Reenviar == null || panel.Pestanas != null) { Debug.LogError("PriceMap: el local pendiente no solo explica."); yield break; }
                    ComprobarPanel("panel-pendiente" + sufijo);
                    yield return Capturar("panel-pendiente" + sufijo);
                    panel.ElegirLocal(bar.Id);
                    for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras();
                    yield return new WaitForSeconds(0.3f);
                }

                // Al 200 % y con 360 dp: el local verificado con sus precios
                if (tema.Actual != Tema.Claro) tema.Alternar();
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                pantalla.TocarAvatar();
                yield return new WaitForSeconds(0.7f);
                pantalla.AbrirPanelNegocio();
                yield return new WaitForSeconds(1.5f);
                pantalla.PanelNegocio?.ElegirLocal(bar.Id);
                yield return new WaitForSeconds(0.8f);
                ComprobarPanel("panel-200");
                yield return Capturar("panel-200");
            }
            finally
            {
                for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras();
                foreach (var ruta in rutas) almacenCaptura.Poner(ruta, null);
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
                if (ultimo == null) cuentas.Preferencias?.Borrar(ServicioPanelNegocio.ClavePreferencia);
                else cuentas.Preferencias?.Guardar(ServicioPanelNegocio.ClavePreferencia, ultimo);
            }
        }

        void ComprobarPanel(string caso)
        {
            var vista = pantalla.PanelNegocio;
            if (vista == null) { Debug.LogError($"PriceMap: el panel de negocio ({caso}) no está abierto."); return; }
            int malos = 0; string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            vista.Query<Button>().ForEach(b =>
            {
                if (b.resolvedStyle.display != DisplayStyle.None && b.worldBound.height > 0 && b.worldBound.height < 43.5f) Mal($"el botón «{b.text}» mide menos de 44 dp");
            });
            Debug.Log($"PriceMap: panel ({caso}): {textos} textos; mal {malos} ({ejemplo}); TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: el panel de negocio ({caso}) tiene {malos} fallos: {ejemplo}");
        }
    }
}
