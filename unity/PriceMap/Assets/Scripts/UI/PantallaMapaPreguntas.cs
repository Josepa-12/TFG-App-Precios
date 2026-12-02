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
        long xpAntesPregunta, aportesAntesPregunta; // lo de antes de la pregunta (4.11b y 5.4: el ascenso de reputación)
        ServicioProgreso progresoPreguntas;
        public PantallaRecompensa RecompensaVista { get; private set; }
        public bool PreguntasAbiertas => RecompensaVista != null || PendientesVista != null || PreguntaVista != null;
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
            SoltarAportes();
            aportesPreguntas = cuentas?.Aportes;
            if (aportesPreguntas != null)
            {
                aportesPreguntas.Cambiado += PintarPregunta;
                aportesPreguntas.AportePublicado += AvisarPublicado;
                aportesPreguntas.AporteRechazado += AvisarRechazado;
                if (aportesPreguntas.Flujo != null) PintarPregunta();
            }
        }
        void SoltarAportes()
        {
            if (aportesPreguntas == null) return;
            aportesPreguntas.Cambiado -= PintarPregunta;
            aportesPreguntas.AportePublicado -= AvisarPublicado;
            aportesPreguntas.AporteRechazado -= AvisarRechazado;
        }
        // 4.9: avisos del aporte que pasó la espera; salen con la hoja cerrada o con otra pregunta abierta
        void AvisarPublicado(Aporte aporte) => MostrarToast(Textos.T(ClavesTexto.AportePublicado));
        void AvisarRechazado(Aporte aporte, string error)
        {
            RecompensaVista?.Cerrar(); // no se queda a la vista lo ganado con un aporte rechazado
            MostrarToast(Textos.T(error == ErroresServidor.SinPermiso ? ClavesTexto.AporteCaducado : ClavesTexto.AporteFallido));
        }
        // 4.11b: la XP de antes se sigue mientras la pregunta está abierta y no se ha enviado nada (abrir en frío
        // desde la notificación, antes de que el progreso lea el documento); tras enviar, ya incluiría lo ganado.
        void SeguirProgresoPregunta()
        {
            SoltarProgresoPregunta();
            progresoPreguntas = cuentas?.Progreso;
            if (progresoPreguntas != null) progresoPreguntas.Cambiado += ActualizarXpAntes;
        }
        void SoltarProgresoPregunta()
        {
            if (progresoPreguntas != null) progresoPreguntas.Cambiado -= ActualizarXpAntes;
            progresoPreguntas = null;
        }
        void ActualizarXpAntes()
        {
            if (PreguntaVista == null || progresoPreguntas == null) return;
            if (aportesPreguntas != null && (aportesPreguntas.Enviando || aportesPreguntas.Recompensa != null)) return;
            xpAntesPregunta = progresoPreguntas.Xp;
            aportesAntesPregunta = progresoPreguntas.Aportes;
        }
        void AplazarPregunta() { if (aportesPreguntas != null) aportesPreguntas.MasTarde(); else visitasPreguntas.MasTarde(); }
        void PintarPregunta()
        {
            EngancharAportes();
            var flujo = aportesPreguntas?.Flujo;
            if (flujo?.Paso == PasoPregunta.Gracias || flujo?.Paso == PasoPregunta.GraciasNoFui)
            {
                string lugarNombre = PreguntaVista?.Lugar?.Nombre;
                var recompensa = aportesPreguntas.Recompensa;
                if (flujo.Paso == PasoPregunta.Gracias && recompensa != null && !recompensa.EsNada)
                {
                    bool pendiente = aportesPreguntas.EnvioPendiente;
                    long xpAntes = xpAntesPregunta, aportesAntes = aportesAntesPregunta;
                    SoltarProgresoPregunta();
                    aportesPreguntas.MasTarde();
                    MostrarRecompensa(recompensa, xpAntes, lugarNombre, pendiente, aportesAntes);
                    return;
                }
                // 4.9: si el envío pasó la espera, el toast dice que se enviará (también en pionero)
                string texto = flujo.Paso == PasoPregunta.Gracias && aportesPreguntas.EnvioPendiente
                    ? Textos.T(ClavesTexto.AportePendiente)
                    // 4.11: solo si fue pionero de verdad (nadie había dado ese precio en el lugar)
                    : flujo.Paso == PasoPregunta.Gracias && aportesPreguntas.Recompensa?.Pionero == true && !string.IsNullOrEmpty(lugarNombre)
                    ? Textos.Formatear(Textos.T(ClavesTexto.PreguntaGraciasPionero), lugarNombre)
                    : Textos.T(flujo.Paso == PasoPregunta.Gracias ? ClavesTexto.PreguntaGracias : ClavesTexto.PreguntaGraciasNoFui);
                aportesPreguntas.MasTarde(); MostrarToast(texto); return;
            }
            var visita = visitasPreguntas?.PreguntaAbierta;
            if ((visita == null && flujo == null) ||
                (visita != null && PreguntaVista != null && PreguntaVista.VisitaId != visita.Id))
            {
                var anterior = PreguntaVista; PreguntaVista = null; QuitarHojaPreguntas(anterior);
                SoltarProgresoPregunta();
                if (visita == null) return;
            }
            if (PreguntaVista == null)
            {
                if (visita == null) return;
                RecompensaVista?.Cerrar();
                xpAntesPregunta = cuentas?.Progreso?.Xp ?? 0; aportesAntesPregunta = cuentas?.Progreso?.Aportes ?? 0;
                SeguirProgresoPregunta();
                toast?.Ocultar();
                CerrarPendientes(); PlegarBuscadorPorOtraVentana();
                exclusivoAntesPreguntas = accesibilidad.Exclusivo;
                PreguntaVista = new HojaPregunta(visita, lugaresPreguntas?.Buscar(visita.LugarId), AplazarPregunta, aportesPreguntas);
                var nueva = PreguntaVista;
                // 4.10c: pastillas con los aportes del lugar, que se escucha mientras la hoja está abierta
                nueva.ConAportes(() => aportesLugares?.De(nueva.LugarId), () => System.DateTime.UtcNow); // reloj vivo: la ventana avanza
                ActualizarAportes();
                nueva.ValoracionCambiada += fila => accesibilidad.RefrescarEtiqueta(fila);
                nueva.PrecioCambiado += () =>
                {
                    accesibilidad.RefrescarEtiqueta(nueva.Numero);
                    accesibilidad.RefrescarEtiqueta(nueva.Aviso);
                    accesibilidad.RefrescarEtiqueta(nueva.Regla);
                    accesibilidad.RefrescarEtiqueta(nueva.Campo);
                    foreach (var p in nueva.Pastillas) accesibilidad.RefrescarEtiqueta(p); // su estado elegido
                };
                nueva.EdicionCambiada += () =>
                {
                    if (PreguntaVista != nueva || nueva.panel == null) return;
                    accesibilidad.Reconstruir();
                    accesibilidad.PedirFoco(nueva.Editando ? (VisualElement)nueva.Campo : nueva.Numero);
                };
                nueva.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(nueva, EscalaFuente.Sistema));
                raiz.Q("hueco-preguntas").Add(nueva);
                sonidos?.Pregunta();
            }
            var vista = PreguntaVista;
            accesibilidad.QuitarControles(vista);
            EscalaFuente.Olvidar(vista);
            vista.ConServicio(aportesPreguntas);
            vista.Pintar(flujo, aportesPreguntas?.Error, aportesPreguntas?.Enviando ?? false);
            if (vista.Regla != null) DeclararPrecio(vista);
            else if (vista.Criterios.Count > 0) DeclararValorar(vista);
            else
            {
                accesibilidad.Texto(vista.Titulo, () => vista.Titulo.text, enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(vista.Titulo); });
                foreach (var t in vista.TextosPaso)
                    if (t != vista.Titulo) accesibilidad.Texto(t, () => t.text, enModal: true, grupo: vista,
                        alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(t); });
                foreach (var b in vista.Botones)
                    accesibilidad.Boton(b.boton, () => b.boton == vista.Numero ? vista.AnuncioNumero : b.anuncio, () => { if (b.boton.enabledInHierarchy) b.accion(); }, enModal: true, grupo: vista,
                        alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(b.boton); });
            }
            accesibilidad.Exclusivo = vista; ModalNuevo(); accesibilidad.Reconstruir(); accesibilidad.PedirFoco(vista.ErrorEnvio ?? vista.Titulo);
            ColocarBotonPreguntas();
        }
        void MostrarRecompensa(Recompensa recompensa, long xpAntes, string lugar, bool pendiente, long aportesAntes)
        {
            exclusivoAntesPreguntas = accesibilidad.Exclusivo;
            toast?.Ocultar();
            var vista = RecompensaVista = new PantallaRecompensa(conTienda: TiendaDisponible);
            raiz.Q("hueco-preguntas").Add(vista);
            sonidos?.Monedas();
            vista.Mostrar(recompensa, Nivel.De(xpAntes), Nivel.De(xpAntes + recompensa.Xp), lugar,
                pendiente, AnimacionesQuitadasAhora(), !AccesibilidadPantalla.LectorActivo,
                ReglaReputacion.Asciende(aportesAntes, aportesAntes + 1)); // cada recompensa es un aporte de precio (+1)
            zonaSeguraToast?.BringToFront();
            vista.Cerrada += () =>
            {
                zonaSeguraToast?.PlaceBehind(raiz.Q("hueco-explicacion"));
                RecompensaVista = null; QuitarHojaPreguntas(vista);
            };
            foreach (var t in vista.Etiquetas)
                accesibilidad.Texto(t, () => t.text, enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(t); });
            accesibilidad.Boton(vista.Volver, () => vista.Volver.text, vista.Cerrar, enModal: true, grupo: vista);
            if (vista.IrATienda != null)
            {
                // 5.1b: «Ir a la tienda» cierra la recompensa y abre el perfil con la tienda encima
                vista.TiendaPulsada += IrATiendaDesdeRecompensa;
                accesibilidad.Boton(vista.IrATienda, () => vista.IrATienda.text, vista.PulsarTienda, enModal: true, grupo: vista);
            }
            accesibilidad.Exclusivo = vista; ModalNuevo(); accesibilidad.Reconstruir();
            accesibilidad.PedirFoco(vista.Titulo);
            AccesibilidadPantalla.Anunciar(vista.Anuncio);
            ColocarBotonPreguntas();
        }
        void DeclararValorar(HojaPregunta vista)
        {
            void Texto(Label texto)
            {
                if (texto != null) accesibilidad.Texto(texto, () => texto.text, enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(texto); });
            }
            Texto(vista.Titulo); Texto(vista.Explicacion);
            foreach (var criterio in vista.Criterios)
            {
                var c = criterio;
                accesibilidad.Ajustable(c.fila, () => HojaPregunta.NombreCriterio(c.id), () => vista.ValorCriterio(c.id),
                    () => vista.Puntuar(c.id, vista.Puntuacion(c.id) + 1),
                    () => vista.Puntuar(c.id, vista.Puntuacion(c.id) - 1), enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(c.fila); });
            }
            Texto(vista.ErrorEnvio);
            foreach (var b in vista.Botones)
                accesibilidad.Boton(b.boton, () => b.anuncio, () => { if (b.boton.enabledInHierarchy) b.accion(); },
                    enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(b.boton); });
        }
        void DeclararPrecio(HojaPregunta vista)
        {
            void Texto(Label texto)
            {
                if (texto != null) accesibilidad.Texto(texto, () => texto.text, enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(texto); });
            }
            void Boton(Button boton)
            {
                var b = vista.Botones.Find(x => x.boton == boton);
                accesibilidad.Boton(boton, () => boton == vista.Numero ? vista.AnuncioNumero : b.anuncio,
                    () => { if (boton.enabledInHierarchy) b.accion(); },
                    visible: () => boton != vista.Numero || !vista.Editando, enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(boton); });
            }
            Boton(vista.Botones[0].boton); Boton(vista.MasTarde);
            Texto(vista.Cabecera); Texto(vista.Titulo); Texto(vista.Explicacion);
            Boton(vista.Numero);
            accesibilidad.Boton(vista.Campo, () => Textos.T(ClavesTexto.PrecioEtiqueta),
                () => { if (vista.Campo.enabledInHierarchy) vista.Campo.Focus(); },
                valor: () => string.IsNullOrEmpty(vista.Campo.value) ? Textos.T(ClavesTexto.PrecioVacio) : vista.Campo.value,
                visible: () => vista.Editando, enModal: true, grupo: vista,
                alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(vista.Campo); });
            Texto(vista.Aviso);
            // 4.10c: rótulo y pastillas tras el texto de ayuda y antes de la regla (solo si hay pastillas)
            if (vista.RotuloPastillas != null)
                accesibilidad.Texto(vista.RotuloPastillas, () => vista.RotuloPastillas.text, visible: () => vista.Pastillas.Count > 0,
                    enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(vista.RotuloPastillas); });
            for (int i = 0; i < vista.Pastillas.Count; i++)
            {
                int indice = i; var pastilla = vista.Pastillas[i];
                accesibilidad.Boton(pastilla,
                    () => indice < vista.Aportados.Count ? FormatoPrecio.Hablado(vista.Aportados[indice].ImporteCent) : "",
                    () =>
                    {
                        if (!pastilla.enabledInHierarchy) return;
                        bool editaba = vista.Editando;
                        vista.ElegirPastilla(indice);
                        if (editaba) accesibilidad.PedirFoco(pastilla); // terminar la edición no lleva el foco al número
                    },
                    seleccionado: () => vista.PastillaElegida(indice), enModal: true, grupo: vista,
                    alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(pastilla); });
            }
            accesibilidad.Ajustable(vista.Regla, () => Textos.T(ClavesTexto.PrecioEtiqueta), () => FormatoPrecio.Hablado(vista.Valor),
                vista.Regla.Subir, vista.Regla.Bajar, visible: () => !vista.Editando, enModal: true, grupo: vista,
                alEnfocar: () => { if (vista.panel != null) vista.Contenido.ScrollTo(vista.Regla); });
            Texto(vista.ErrorEnvio); Boton(vista.Enviar);
        }
        /// <summary>
        /// 4.10c: llegan aportes del lugar de la pregunta abierta. Solo se rehace la fila de pastillas (el valor, lo escrito y
        /// la edición siguen); si cambia cuántas hay, se redeclara el paso en TalkBack y el foco vuelve donde estaba.
        /// </summary>
        void RefrescarPastillasPregunta(string lugarId)
        {
            var vista = PreguntaVista;
            if (vista == null || vista.Regla == null || vista.LugarId != lugarId) return;
            var foco = accesibilidad?.UltimoFoco;
            int pastillaEnfocada = foco is Button b ? vista.Pastillas.IndexOf(b) : -1;
            if (!vista.RefrescarPastillas())
            {
                foreach (var p in vista.Pastillas) accesibilidad?.RefrescarEtiqueta(p);
                return;
            }
            if (accesibilidad == null) return;
            accesibilidad.QuitarControles(vista);
            DeclararPrecio(vista);
            accesibilidad.Reconstruir();
            if (accesibilidad.RecuperarFoco()) return;
            if (pastillaEnfocada >= 0 && AccesibilidadPantalla.LectorActivo)
                accesibilidad.PedirFoco(vista.Pastillas.Count > 0 ? vista.Pastillas[System.Math.Min(pastillaEnfocada, vista.Pastillas.Count - 1)] : (VisualElement)vista.Aviso);
        }
        void QuitarHojaPreguntas(VisualElement vista)
        {
            if (vista == null) return;
            EscalaFuente.Olvidar(vista); vista.RemoveFromHierarchy();
            accesibilidad.QuitarControles(vista); accesibilidad.Exclusivo = exclusivoAntesPreguntas;
            exclusivoAntesPreguntas = null;
            accesibilidad.Modal = ModalUbicacionAbierta || FichaAbierta || BuscadorAbierto || MenuAbierto;
            accesibilidad.Reconstruir(); ColocarBotonPreguntas();
            if (BotonPreguntasVisible && vistaActividad == null) accesibilidad.PedirFoco(BotonPreguntas);
        }
        void OlvidarPreguntas()
        {
            RecompensaVista?.Cancelar();
            SoltarProgresoPregunta(); SoltarAportes();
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
