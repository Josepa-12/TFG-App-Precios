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
        /// Historia 8.4: «oferta-marcador» (la etiqueta «%» roja arriba a la izquierda), «oferta-ficha» (bloque «Ofertas» con
        /// «¿Ya no está vigente?»), «oferta-editor» y «oferta-nueva» (sección y formulario del dueño) en claro y oscuro, y
        /// «oferta-200» con 200 % y 360 dp. Dos ofertas inventadas solo en la captura, en Bar Cachón.
        /// </summary>
        IEnumerator Oferta()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas?.Ofertas == null || cuentas.Negocio == null || cuentasCaptura == null || almacenCaptura == null)
            { Debug.LogError("PriceMap: no hay servicio de ofertas para capturar."); yield break; }
            var bar = pantalla.Capa.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "bar-cachon");
            if (bar == null) { Debug.LogError("PriceMap: falta Bar Cachón."); yield break; }
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            string coleccion = OfertasFirestore.Coleccion(bar.Id) + "/";
            const string id1 = "capturaoferta0000001", id2 = "capturaoferta0000002";
            almacenCaptura.Poner(coleccion + id1, new Dictionary<string, object>
            { ["texto"] = "2x1 en cañas de 18:00 a 20:00", ["fin"] = ReglaOferta.FinDelDia(DateTime.Now.Date.AddDays(6)), ["creado"] = DateTime.UtcNow.AddHours(-3) });
            almacenCaptura.Poner(coleccion + id2, new Dictionary<string, object>
            { ["texto"] = "Menú del día con postre", ["precioCent"] = 990, ["fin"] = ReglaOferta.FinDelDia(DateTime.Now.Date.AddDays(2)), ["creado"] = DateTime.UtcNow.AddHours(-2) });
            // Con el filtro por defecto (Ninguno) no hay marcadores: Todos para la captura y luego como estaba
            var filtroGuardado = preferencias.Leer(ServicioFiltro.ClavePreferencia);
            var filtroAntes = filtro.Actual;
            filtro.Elegir(FiltroPrecios.Todos);
            var temaAntes = tema.Actual;
            var raiz = pantalla.GetComponent<UIDocument>()?.rootVisualElement;
            try
            {
                foreach (var oscuro in new[] { false, true })
                {
                    if ((tema.Actual == Tema.Oscuro) != oscuro) tema.Alternar();
                    string sufijo = oscuro ? "-oscuro" : "";
                    // Cliente: el marcador y la ficha
                    almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid), new Dictionary<string, object> { ["tipo"] = "cliente" });
                    cuentasCaptura.Poner(ana);
                    mapa.Centrar(bar.Posicion);
                    pantalla.AbrirFicha(bar); // la ficha pone a escuchar las ofertas del local
                    yield return new WaitForSeconds(0.8f);
                    pantalla.CerrarFicha();
                    yield return new WaitForSeconds(2.5f); // los lugares visibles se escuchan con 1 s de espera
                    var marcador = pantalla.Capa.Marcadores.FirstOrDefault(m => m.Lugar.Id == bar.Id);
                    Debug.Log($"PriceMap: oferta-marcador: visible {marcador?.Visible}, hay oferta {cuentas.Ofertas.Hay(bar.Id)}, lectura {cuentas.Ofertas.Estado(bar.Id)}");
                    if (marcador == null || !marcador.ConOferta || marcador.EtiquetaOferta == null)
                    { Debug.LogError("PriceMap: el marcador de Bar Cachón no tiene la etiqueta «%»."); yield break; }
                    Debug.Log($"PriceMap: oferta-marcador{sufijo}: anuncio «{marcador.Anuncio}»");
                    yield return Capturar("oferta-marcador" + sufijo);
                    pantalla.AbrirFicha(bar);
                    yield return new WaitForSeconds(0.8f);
                    var bloque = pantalla.Ficha.Ofertas;
                    if (bloque == null || bloque.Ofertas.Count != 2 || bloque.Avisos.Any(b => b.style.display == DisplayStyle.None))
                    { Debug.LogError("PriceMap: la ficha no muestra las dos ofertas con «¿Ya no está vigente?»."); yield break; }
                    SolapesFicha("oferta-ficha" + sufijo);
                    yield return Capturar("oferta-ficha" + sufijo);
                    pantalla.CerrarFicha();
                    // Dueño verificado: la sección y el formulario
                    almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid), new Dictionary<string, object> { ["tipo"] = "negocio" });
                    almacenCaptura.Poner("propiedad/" + bar.Id, new Dictionary<string, object> { ["uid"] = ana.Uid, ["estado"] = "verificada" });
                    cuentasCaptura.Poner(null); cuentasCaptura.Poner(ana);
                    pantalla.AbrirFicha(bar);
                    yield return new WaitForSeconds(0.8f);
                    if (!pantalla.Ficha.EditarPreciosVisible) { Debug.LogError("PriceMap: la ficha de mi local no ofrece editar precios."); yield break; }
                    pantalla.Ficha.TocarEditarPrecios();
                    yield return new WaitForSeconds(0.6f);
                    var e = pantalla.EditorVista;
                    if (e == null || e.NuevaOferta == null || e.BotonesBorrarOferta.Count != 2) { Debug.LogError("PriceMap: el editor no lista las dos ofertas."); yield break; }
                    e.Lista.ScrollTo(e.NuevaOferta);
                    yield return new WaitForSeconds(0.3f);
                    ComprobarPrecios("oferta-editor" + sufijo);
                    yield return Capturar("oferta-editor" + sufijo);
                    CamposEditor.Pulsar(e.NuevaOferta);
                    yield return new WaitForSeconds(0.4f);
                    e.Oferta.Texto.SetValueWithoutNotify("Café y tostada por 2 €");
                    e.Oferta.Precio.Poner(200);
                    yield return new WaitForSeconds(0.2f);
                    ComprobarPrecios("oferta-nueva" + sufijo);
                    yield return Capturar("oferta-nueva" + sufijo);
                    pantalla.Atras(); pantalla.Atras(); pantalla.CerrarFicha();
                    almacenCaptura.Poner("propiedad/" + bar.Id, null);
                    cuentasCaptura.Poner(null);
                    yield return new WaitForSeconds(0.3f);
                }

                // Al 200 % y con 360 dp: la ficha del cliente
                if (tema.Actual != Tema.Claro) tema.Alternar();
                almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid), new Dictionary<string, object> { ["tipo"] = "cliente" });
                cuentasCaptura.Poner(ana);
                EscalaFuente.Forzada = () => 2f;
                CambiarAnchoPanel(360f);
                if (raiz != null) EscalaFuente.Aplicar(raiz, 2f);
                pantalla.AbrirFicha(bar);
                yield return new WaitForSeconds(0.8f);
                SolapesFicha("oferta-200");
                yield return Capturar("oferta-200");
            }
            finally
            {
                pantalla.CerrarFicha();
                almacenCaptura.Poner(coleccion + id1, null); almacenCaptura.Poner(coleccion + id2, null);
                almacenCaptura.Poner("propiedad/" + bar.Id, null);
                RestaurarAnchoYFuente(); cuentasCaptura.Poner(null);
                if (tema.Actual != temaAntes) tema.Alternar();
                filtro.Elegir(filtroAntes);
                if (filtroGuardado == null) preferencias.Borrar(ServicioFiltro.ClavePreferencia);
                else preferencias.Guardar(ServicioFiltro.ClavePreferencia, filtroGuardado);
            }
        }
    }
}
