using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    public partial class PantallaMapa
    {
        ServicioAportes aportesPreguntas;
        ServicioVisitas visitasPreguntas;
        ServicioLugares lugaresPreguntas;
        object exclusivoAntesPreguntas;
        public BotonPendientes BotonPreguntas { get; private set; }
        public ListaPendientes PendientesVista { get; private set; }
        public HojaPregunta PreguntaVista { get; private set; }
        public bool PreguntasAbiertas => PendientesVista != null || PreguntaVista != null;
        public bool BotonPreguntasVisible => cuentas?.EsCliente == true && cuentas.Usuario != null
            && buscador?.Visible == true && !buscador.Abierta && !FichaAbierta && !rutaActiva && navegacion?.Activa != true && !EligiendoRuta && !ModalUbicacionAbierta;

        void CrearPreguntas(ServicioLugares lugares)
        {
            lugaresPreguntas = lugares;
            visitasPreguntas = cuentas?.Visitas;
            BotonPreguntas = new BotonPendientes(AbrirPendientes);
            raiz.Q("zona-segura").Add(BotonPreguntas);
            accesibilidad.Boton(BotonPreguntas, () => BotonPreguntas.Anuncio, AbrirPendientes, visible: () => BotonPreguntasVisible);
            if (cuentas != null)
            {
                cuentas.SesionCambiada += PintarPendientes;
                cuentas.TipoCambiado += PintarPendientes;
            }
            if (visitasPreguntas != null)
            {
                visitasPreguntas.PendientesCambiadas += PintarPendientes;
                visitasPreguntas.PreguntaCambiada += SeguirPreguntaVisitas;
            }
            PintarPendientes(); PintarPregunta();
        }
        void ColocarBotonPreguntas()
        {
            EngancharAportes();
            if (BotonPreguntas == null) return;
            bool visible = BotonPreguntasVisible;
            bool cambio = (BotonPreguntas.style.display != DisplayStyle.None) != visible;
            float abajo = (buscador?.AltoCapsula ?? 56f) + HojaBuscador.MargenAbajo + BotonPendientes.Separacion;
            bool movido = BotonPreguntas.style.bottom.keyword != StyleKeyword.Undefined || BotonPreguntas.style.bottom.value.value != abajo;
            if (!cambio && !movido) return; // nada que escribir: sin repintar cada fotograma
            BotonPreguntas.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            BotonPreguntas.style.bottom = abajo;
            BotonPreguntas.MarkDirtyRepaint();
            if (cambio) { ColocarAtribucion(); accesibilidad.Reconstruir(); }
        }
        void PintarPendientes()
        {
            BotonPreguntas?.Poner(visitasPreguntas?.Pendientes.Count ?? 0);
            ColocarBotonPreguntas();
            if (PendientesVista != null)
            {
                if (visitasPreguntas.Pendientes.Count == 0 || cuentas?.EsCliente != true) CerrarPendientes();
                else DeclararPendientes();
            }
            accesibilidad?.RefrescarEtiqueta(BotonPreguntas);
        }
        public void AbrirPendientes()
        {
            if (!BotonPreguntasVisible || visitasPreguntas == null || visitasPreguntas.Pendientes.Count == 0) return;
            if (visitasPreguntas.Pendientes.Count == 1) { visitasPreguntas.AbrirPregunta(visitasPreguntas.Pendientes[0].Id); return; }
            PlegarBuscadorPorOtraVentana();
            exclusivoAntesPreguntas = accesibilidad.Exclusivo;
            PendientesVista = new ListaPendientes(CerrarPendientes, ElegirPregunta);
            var lista = PendientesVista;
            lista.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(lista, EscalaFuente.Sistema));
            raiz.Q("hueco-preguntas").Add(PendientesVista);
            DeclararPendientes();
            accesibilidad.PedirFoco(PendientesVista.Titulo);
            ColocarBotonPreguntas();
        }
        void DeclararPendientes()
        {
            var vista = PendientesVista;
            accesibilidad.QuitarControles(vista);
            vista.Poner(visitasPreguntas.Pendientes, lugaresPreguntas);
            accesibilidad.Texto(vista.Titulo, () => vista.Titulo.text, enModal: true, grupo: vista);
            accesibilidad.Texto(vista.Subtitulo, () => vista.Subtitulo.text, enModal: true, grupo: vista);
            accesibilidad.Boton(vista.Cerrar, () => Textos.T(ClavesTexto.PreguntasCerrar), CerrarPendientes, enModal: true, grupo: vista);
            foreach (var fila in vista.Filas)
            {
                var f = fila;
                accesibilidad.Boton(f.boton, () => f.anuncio, () => ElegirPregunta(f.id), enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Lista.ScrollTo(f.boton); });
            }
            accesibilidad.Texto(vista.Nota, () => vista.Nota.text, enModal: true, grupo: vista,
                alEnfocar: () => { if (vista.panel != null) vista.Lista.ScrollTo(vista.Nota); });
            accesibilidad.Exclusivo = vista; ModalNuevo();
        }
        // Abrir primero (PintarPregunta ya cierra la lista); si ya caducó, Comprobar refresca o cierra la lista
        void ElegirPregunta(string id) { if (!visitasPreguntas.AbrirPregunta(id)) visitasPreguntas.Comprobar(); }
        void CerrarPendientes()
        {
            var vista = PendientesVista; PendientesVista = null; QuitarHojaPreguntas(vista);
        }
        // Visitas avisa en mitad de las transiciones del servicio. Esperar a Cambiado evita
        // limpiar Gracias antes de que ServicioAportes termine de notificar la respuesta.
        void SeguirPreguntaVisitas()
        {
            EngancharAportes();
            if (aportesPreguntas == null) PintarPregunta();
        }
        void EngancharAportes()
        {
            if (aportesPreguntas == cuentas?.Aportes) return;
            if (aportesPreguntas != null) aportesPreguntas.Cambiado -= PintarPregunta;
            aportesPreguntas = cuentas?.Aportes;
            if (aportesPreguntas != null)
            {
                aportesPreguntas.Cambiado += PintarPregunta;
                if (aportesPreguntas.Flujo != null) PintarPregunta();
            }
        }
        void AplazarPregunta() { if (aportesPreguntas != null) aportesPreguntas.MasTarde(); else visitasPreguntas.MasTarde(); }
        void PintarPregunta()
        {
            EngancharAportes();
            var flujo = aportesPreguntas?.Flujo;
            if (flujo?.Paso == PasoPregunta.Gracias || flujo?.Paso == PasoPregunta.GraciasNoFui)
            {
                string texto = Textos.T(flujo.Paso == PasoPregunta.Gracias ? ClavesTexto.PreguntaGracias : ClavesTexto.PreguntaGraciasNoFui);
                aportesPreguntas.MasTarde(); MostrarToast(texto); return;
            }
            var visita = visitasPreguntas?.PreguntaAbierta;
            if ((visita == null && flujo == null) ||
                (visita != null && PreguntaVista != null && PreguntaVista.VisitaId != visita.Id))
            {
                var anterior = PreguntaVista; PreguntaVista = null; QuitarHojaPreguntas(anterior);
                if (visita == null) return;
            }
            if (PreguntaVista == null)
            {
                if (visita == null) return;
                toast?.Ocultar();
                CerrarPendientes(); PlegarBuscadorPorOtraVentana();
                exclusivoAntesPreguntas = accesibilidad.Exclusivo;
                PreguntaVista = new HojaPregunta(visita, lugaresPreguntas?.Buscar(visita.LugarId), AplazarPregunta, aportesPreguntas);
                var nueva = PreguntaVista;
                nueva.PrecioCambiado += () =>
                {
                    accesibilidad.RefrescarEtiqueta(nueva.Numero);
                    accesibilidad.RefrescarEtiqueta(nueva.Aviso);
                };
                nueva.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(nueva, EscalaFuente.Sistema));
                raiz.Q("hueco-preguntas").Add(nueva);
            }
            var vista = PreguntaVista;
            accesibilidad.QuitarControles(vista);
            EscalaFuente.Olvidar(vista);
            vista.ConServicio(aportesPreguntas);
            vista.Pintar(flujo, aportesPreguntas?.Error, aportesPreguntas?.Enviando ?? false);
            accesibilidad.Texto(vista.Titulo, () => vista.Titulo.text, enModal: true, grupo: vista,
                alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(vista.Titulo); });
            foreach (var t in vista.TextosPaso)
                if (t != vista.Titulo) accesibilidad.Texto(t, () => t.text, enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(t); });
            foreach (var b in vista.Botones)
                accesibilidad.Boton(b.boton, () => b.boton == vista.Numero ? vista.AnuncioNumero : b.anuncio, () => { if (b.boton.enabledInHierarchy) b.accion(); }, enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(b.boton); });
            accesibilidad.Exclusivo = vista; ModalNuevo(); accesibilidad.Reconstruir(); accesibilidad.PedirFoco(vista.ErrorEnvio ?? vista.Titulo);
            ColocarBotonPreguntas();
        }
        void QuitarHojaPreguntas(VisualElement vista)
        {
            if (vista == null) return;
            EscalaFuente.Olvidar(vista); vista.RemoveFromHierarchy();
            accesibilidad.QuitarControles(vista); accesibilidad.Exclusivo = exclusivoAntesPreguntas;
            exclusivoAntesPreguntas = null;
            accesibilidad.Modal = ModalUbicacionAbierta || FichaAbierta || BuscadorAbierto || MenuAbierto;
            accesibilidad.Reconstruir(); ColocarBotonPreguntas();
            if (BotonPreguntasVisible) accesibilidad.PedirFoco(BotonPreguntas);
        }
        void OlvidarPreguntas()
        {
            if (aportesPreguntas != null) aportesPreguntas.Cambiado -= PintarPregunta;
            if (visitasPreguntas != null)
            {
                visitasPreguntas.PendientesCambiadas -= PintarPendientes;
                visitasPreguntas.PreguntaCambiada -= SeguirPreguntaVisitas;
            }
            if (cuentas != null)
            {
                cuentas.SesionCambiada -= PintarPendientes;
                cuentas.TipoCambiado -= PintarPendientes;
            }
        }
    }
}
