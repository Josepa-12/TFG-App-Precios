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
        /// Historia 5.1, parte 2: la tienda de un cliente con 120 monedas (nada comprado), en claro ("tienda") y oscuro
        /// ("tienda-oscuro"), la hoja de comprar la discontinua ("tienda-comprar"), al 200 % ("tienda-200") y la recompensa
        /// con «Ir a la tienda» ("tienda-recompensa").
        /// </summary>
        IEnumerator Tienda()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            if (cuentas == null || cuentasCaptura == null || almacenCaptura == null) { Debug.LogError("PriceMap: no hay cuentas para la tienda."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            void Cerrar()
            {
                for (int i = 0; i < 4 && pantalla.PerfilAbierto; i++) pantalla.Atras();
            }
            bool Abrir()
            {
                almacenCaptura.Poner(ServicioCuentas.RutaUsuario(ana.Uid),
                    new Dictionary<string, object> { ["tipo"] = "cliente", ["xp"] = XpCaptura, ["monedas"] = 120L });
                if (cuentas.Usuario != ana) cuentasCaptura.Poner(ana);
                pantalla.TocarAvatar();
                pantalla.Perfil?.FilaDe(ClavesTexto.TiendaFila)?.Pulsar();
                if (pantalla.TiendaAbierta) return true;
                Debug.LogError("PriceMap: la fila «Tienda» no abre la tienda.");
                return false;
            }
            try
            {
                if (tema.Actual != Tema.Claro) tema.Alternar();
                foreach (var sufijo in new[] { "", "-oscuro" })
                {
                    if (sufijo != "") { tema.Alternar(); yield return new WaitForSeconds(1f); }
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.7f);
                    if (pantalla.Tienda.SaldoTexto.text != "120") Debug.LogError($"PriceMap: la tienda enseña {pantalla.Tienda.SaldoTexto.text} monedas y no 120.");
                    ComprobarTienda("tienda" + sufijo);
                    yield return Capturar("tienda" + sufijo);
                    if (sufijo == "")
                    {
                        pantalla.Tienda.Pulsar(CatalogoCosmeticos.RutaDiscontinua);
                        yield return new WaitForSeconds(0.6f);
                        if (pantalla.Tienda.Vista != VistaTienda.Confirmar) Debug.LogError("PriceMap: «Comprar · 100» no abre la hoja.");
                        ComprobarTienda("comprar");
                        yield return Capturar("tienda-comprar");
                        pantalla.Atras();
                        if (!pantalla.TiendaAbierta || pantalla.Tienda.Vista != VistaTienda.Tienda) Debug.LogError("PriceMap: atrás en la hoja no vuelve a la tienda.");
                    }
                    pantalla.Atras();
                    if (pantalla.TiendaAbierta || !pantalla.PerfilAbierto) Debug.LogError("PriceMap: atrás en la tienda no vuelve al perfil.");
                    Cerrar();
                    if (sufijo == "")
                    {
                        // La recompensa con «Ir a la tienda» debajo de «Volver al mapa»; el botón lleva a la tienda
                        typeof(PantallaMapa).GetMethod("MostrarRecompensa", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                            ?.Invoke(pantalla, new object[] { new Recompensa(10, 15, false), XpCaptura, "Bar Cachón", false, 0L });
                        yield return new WaitForSeconds(0.8f);
                        var recompensa = pantalla.RecompensaVista;
                        if (recompensa?.IrATienda == null) Debug.LogError("PriceMap: la recompensa no tiene «Ir a la tienda».");
                        else
                        {
                            yield return Capturar("tienda-recompensa");
                            recompensa.PulsarTienda();
                            yield return new WaitForSeconds(0.4f);
                            if (!pantalla.TiendaAbierta || !pantalla.PerfilAbierto || pantalla.RecompensaVista != null)
                                Debug.LogError("PriceMap: «Ir a la tienda» no cierra la recompensa y abre la tienda encima del perfil.");
                            Cerrar();
                        }
                        pantalla.RecompensaVista?.Cerrar();
                    }
                }
                tema.Alternar();
                yield return new WaitForSeconds(1f);

                // Con el texto del sistema al 200 %: una tarjeta por fila y nada cortado
                EscalaFuente.Forzada = () => 2f;
                foreach (float ancho in new[] { AnchoMovilDp, 360f })
                {
                    CambiarAnchoPanel(ancho);
                    if (!Abrir()) yield break;
                    yield return new WaitForSeconds(0.8f);
                    ComprobarTienda($"al 200 % con {ancho:F0} dp");
                    if (ancho == AnchoMovilDp) yield return Capturar("tienda-200");
                    Cerrar();
                    yield return new WaitForSeconds(0.3f);
                }
            }
            finally
            {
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

        /// <summary>
        /// Historia 5.2: lo equipado en la tienda, en el mapa (maqueta del 02/12/2026). A pie en la Plaza del Cabildo, el
        /// círculo y el cono dorados ("cosmetico-pie") y neón con halo en oscuro ("cosmetico-pie-oscuro"); navegando en coche
        /// a Clínica Areas, la flecha dorada ("cosmetico-coche") y neón con halo en oscuro ("cosmetico-coche-oscuro"); con la
        /// misma ruta, la línea dorada ("cosmetico-ruta-dorada") y discontinua ("cosmetico-ruta-discontinua", también
        /// "-oscuro"). Lo equipado llega como desde otro dispositivo (el documento de la cuenta cambia): la ruta no se quita.
        /// </summary>
        IEnumerator Cosmeticos()
        {
            var cuentas = pantalla != null ? pantalla.Cuentas : null;
            var lugar = pantalla?.Capa?.Marcadores.Select(m => m.Lugar).FirstOrDefault(l => l.Id == "clinica-areas");
            var camara = FindFirstObjectByType<CamaraMapa>();
            var marcador = pantalla?.MarcadorPosicion;
            if (cuentas?.Progreso == null || cuentasCaptura == null || almacenCaptura == null || lugar == null || pantalla.Navegacion == null
                || ubicacionCaptura == null || camara == null || marcador == null)
            { Debug.LogError("PriceMap: no se pueden capturar los cosméticos."); yield break; }
            var temaGuardado = preferencias.Leer(ServicioTema.ClavePreferencia);
            var relojAntes = pantalla.RelojLocal;
            pantalla.RelojLocal = () => new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Local);
            pantalla.Rutas.VaciarCache();
            var ana = PriceMap.Adaptadores.Firebase.CuentasFalsas.Ana;
            var rutaUsuario = ServicioCuentas.RutaUsuario(ana.Uid);
            var compras = new Dictionary<string, object>();
            foreach (var id in new[] { CatalogoCosmeticos.PosicionCoche, CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaDorada, CatalogoCosmeticos.RutaDiscontinua })
                compras[id] = DateTime.UtcNow;
            // Como desde otro dispositivo: cambia el documento de la cuenta
            void Equipar(string posicion, string ruta) =>
                almacenCaptura.Poner(rutaUsuario, new Dictionary<string, object>
                {
                    ["tipo"] = "cliente", ["xp"] = XpCaptura, ["monedas"] = 0L, ["compras"] = compras,
                    ["equipados"] = new Dictionary<string, object> { ["posicion"] = posicion, ["ruta"] = ruta },
                });
            void Comprobar(string caso, string posicion, string ruta)
            {
                Debug.Log($"PriceMap: cosméticos ({caso}): posición {marcador.Aspecto} (punto {marcador.Punto.resolvedStyle.backgroundColor}, flecha {marcador.Flecha.resolvedStyle.color}, " +
                          $"halo {marcador.Halo.resolvedStyle.display} {marcador.Halo.resolvedStyle.width:F0} dp); ruta {mapa.AspectoRuta} (discontinua {mapa.RutaDiscontinua})");
                if (marcador.Aspecto != posicion) Debug.LogError($"PriceMap: ({caso}) la posición lleva {marcador.Aspecto} y no {posicion}.");
                if (mapa.AspectoRuta != ruta) Debug.LogError($"PriceMap: ({caso}) la ruta lleva {mapa.AspectoRuta} y no {ruta}.");
                bool halo = marcador.Halo.resolvedStyle.display != DisplayStyle.None;
                if (halo != (posicion == CatalogoCosmeticos.PosicionNeon)) Debug.LogError($"PriceMap: ({caso}) el halo neón no está como debe.");
            }
            try
            {
                if (tema.Actual != Tema.Claro) { tema.Alternar(); yield return new WaitForSeconds(1.5f); }
                Equipar(CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.RutaClasica);
                if (cuentas.Usuario != ana) cuentasCaptura.Poner(ana);
                camara.inclinacion = 50f;
                camara.giro = -15f;
                camara.distancia = 300f;
                mapa.Centrar(PantallaMapa.VistaInicial);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                if (!marcador.Visible || !marcador.ConoVisible) Debug.LogError("PriceMap: a pie no se ven el círculo y el cono.");
                Comprobar("a pie", CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.RutaClasica);
                yield return Capturar("cosmetico-pie");
                tema.Alternar();
                Equipar(CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaClasica);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                Comprobar("a pie, oscuro", CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaClasica);
                yield return Capturar("cosmetico-pie-oscuro");
                tema.Alternar();
                Equipar(CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.RutaClasica);
                camara.distancia = 900f;
                yield return new WaitForSeconds(1.5f);

                // En coche: la flecha, y con la misma ruta la línea dorada y la discontinua
                pantalla.AbrirFicha(lugar);
                yield return new WaitForSeconds(1f);
                pantalla.Ficha.Acciones.Tocar(ModoViaje.Coche);
                pantalla.Ficha.Acciones.PulsarIr();
                yield return EsperarRuta();
                var nav = pantalla.Navegacion;
                if (!nav.Activa) { Debug.LogError("PriceMap: Ir no ha empezado la navegación."); yield break; }
                var a = CalleCoche[3];
                var b = CalleCoche[4];
                ubicacionCaptura.Mover(new Coordenada((a.Latitud + b.Latitud) / 2 - 0.00003, (a.Longitud + b.Longitud) / 2 + 0.000025));
                yield return new WaitForSeconds(3.5f); // la transición
                yield return new WaitForEndOfFrame();
                if (!marcador.FlechaVisible) Debug.LogError("PriceMap: en coche la posición no es la flecha.");
                Comprobar("coche", CatalogoCosmeticos.PosicionDorada, CatalogoCosmeticos.RutaClasica);
                yield return Capturar("cosmetico-coche");
                tema.Alternar();
                Equipar(CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaClasica);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                Comprobar("coche, oscuro", CatalogoCosmeticos.PosicionNeon, CatalogoCosmeticos.RutaClasica);
                yield return Capturar("cosmetico-coche-oscuro");
                tema.Alternar();

                Equipar(CatalogoCosmeticos.PosicionCoche, CatalogoCosmeticos.RutaClasica);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                if (!marcador.CocheVisible || marcador.FlechaVisible) Debug.LogError("PriceMap: no se ve el coche 3D.");
                yield return Capturar("cosmetico-coche3d");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return Capturar("cosmetico-coche3d-oscuro");
                tema.Alternar();
                var ruta = nav.Ruta;
                Equipar(CatalogoCosmeticos.PosicionClasica, CatalogoCosmeticos.RutaDorada);
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                Comprobar("ruta dorada", CatalogoCosmeticos.PosicionClasica, CatalogoCosmeticos.RutaDorada);
                yield return Capturar("cosmetico-ruta-dorada");
                Equipar(CatalogoCosmeticos.PosicionClasica, CatalogoCosmeticos.RutaDiscontinua);
                yield return new WaitForSeconds(0.5f);
                yield return new WaitForEndOfFrame();
                Comprobar("ruta discontinua", CatalogoCosmeticos.PosicionClasica, CatalogoCosmeticos.RutaDiscontinua);
                if (!mapa.RutaDiscontinua) Debug.LogError("PriceMap: la ruta no va a trazos.");
                yield return Capturar("cosmetico-ruta-discontinua");
                tema.Alternar();
                yield return new WaitForSeconds(1.5f);
                yield return new WaitForEndOfFrame();
                yield return Capturar("cosmetico-ruta-discontinua-oscuro");
                tema.Alternar();
                if (!nav.Activa || nav.Ruta != ruta) Debug.LogError("PriceMap: al cambiar el cosmético de ruta se ha quitado o recalculado la ruta.");
            }
            finally
            {
                pantalla.QuitarRuta();
                if (cuentas.Usuario != null) cuentasCaptura.Poner(null);
                PonerTipoCaptura(conTipo: false);
                ubicacionCaptura.Mover(PantallaMapa.VistaInicial);
                pantalla.RelojLocal = relojAntes;
                if (tema.Actual != Tema.Claro) tema.Alternar();
                if (temaGuardado == null) preferencias.Borrar(ServicioTema.ClavePreferencia);
                else preferencias.Guardar(ServicioTema.ClavePreferencia, temaGuardado);
            }
            if (marcador.Aspecto != CatalogoCosmeticos.PosicionClasica || mapa.AspectoRuta != CatalogoCosmeticos.RutaClasica)
                Debug.LogError("PriceMap: al cerrar sesión no vuelven las clásicas.");
            camara.inclinacion = 50f;
            camara.giro = -15f;
            camara.distancia = 900f;
            mapa.Centrar(PantallaMapa.VistaInicial);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>Los textos y botones de la tienda a la vista (RevisarTextos: 48 dp, sin cortes) y las tarjetas dentro de la pantalla.</summary>
        void ComprobarTienda(string caso)
        {
            var vista = pantalla.Tienda;
            if (vista == null) { Debug.LogError($"PriceMap: la tienda ({caso}) no está abierta."); return; }
            int malos = 0;
            string ejemplo = "-";
            void Mal(string que) { malos++; if (ejemplo == "-") ejemplo = que; }
            int textos = RevisarTextos(vista, Mal);
            foreach (var t in vista.Tarjetas)
            {
                if (t.worldBound.xMax > vista.worldBound.xMax + 0.5f || t.worldBound.xMin < vista.worldBound.xMin - 0.5f) Mal($"{t.name} se sale por un lado");
                if (t.Boton.worldBound.xMax > t.worldBound.xMax + 0.5f) Mal($"el botón de {t.name} se sale de la tarjeta");
            }
            if (vista.Saldo.worldBound.xMax > vista.worldBound.xMax + 0.5f) Mal("el saldo se sale");
            Debug.Log($"PriceMap: tienda ({caso}): {textos} textos; mal {malos} ({ejemplo}); " +
                      $"TalkBack: {string.Join(" | ", pantalla.Accesibilidad.Recorrido())}");
            if (textos == 0 || malos > 0) Debug.LogError($"PriceMap: la tienda ({caso}) tiene {malos} fallos: {ejemplo}");
        }
    }
}
