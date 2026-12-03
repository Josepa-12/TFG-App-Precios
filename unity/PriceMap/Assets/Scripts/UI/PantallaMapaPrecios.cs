using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// «Mis precios» del dueño verificado (historia 8.3): el botón «Editar precios» de la ficha de su local, la hoja con sus
    /// conceptos, el formulario de cada concepto y de cada variante. La 8.5 lo abre desde su panel con
    /// <see cref="AbrirEditorPrecios"/>. Lo declarado se guarda por concepto con <see cref="ServicioDeclaraciones"/>.
    /// </summary>
    public partial class PantallaMapa
    {
        public EditorPrecios EditorVista { get; private set; }
        public bool EditorPreciosAbierto => EditorVista != null;
        ServicioLugares lugaresPrecios;
        object exclusivoAntesEditor;
        string uidEditor;
        int indiceVarianteEditor = -1;

        void CrearPrecios(ServicioLugares lugares)
        {
            lugaresPrecios = lugares;
            ficha.PedirEditarPrecios += TocarEditarPrecios;
            CrearOfertas(); // 8.4
            if (cuentas == null) return;
            cuentas.SesionCambiada += AlCambiarSesionPrecios;
            cuentas.TipoCambiado += AlCambiarSesionPrecios;
            if (cuentas.Declaraciones != null)
            {
                cuentas.Declaraciones.Cambiado += AlCambiarDeclaraciones;
                cuentas.Declaraciones.EstadoCambiado += AlCambiarDeclaraciones;
                cuentas.Declaraciones.Rechazada += AlRechazarDeclaracion;
            }
        }

        void OlvidarPrecios()
        {
            CerrarEditorPrecios(false);
            OlvidarOfertas();
            if (ficha != null) ficha.PedirEditarPrecios -= TocarEditarPrecios;
            if (cuentas == null) return;
            cuentas.SesionCambiada -= AlCambiarSesionPrecios;
            cuentas.TipoCambiado -= AlCambiarSesionPrecios;
            if (cuentas.Declaraciones != null)
            {
                cuentas.Declaraciones.Cambiado -= AlCambiarDeclaraciones;
                cuentas.Declaraciones.EstadoCambiado -= AlCambiarDeclaraciones;
                cuentas.Declaraciones.Rechazada -= AlRechazarDeclaracion;
            }
        }

        void AlCambiarSesionPrecios()
        {
            if (EditorPreciosAbierto && (cuentas?.Usuario?.Uid != uidEditor || cuentas?.Tipo != TipoCuenta.Negocio)) CerrarEditorPrecios();
        }

        // Lo declarado cambió (también lo que llega de otro móvil): la lista se pone al día
        void AlCambiarDeclaraciones(string lugarId)
        {
            var v = EditorVista;
            if (v != null && v.Paso == PasoEditor.Lista && v.Dialogo == null && lugarId == v.Lugar.Id) MostrarListaEditor();
        }

        // Una escritura que se dejó en cola la rechazó el servidor después (como el alta)
        void AlRechazarDeclaracion(string error) => MostrarToast(Textos.T(ClavesTexto.EditorRechazado));

        void TocarEditarPrecios()
        {
            var lugar = ficha?.Lugar;
            if (lugar == null || !ficha.EditarPreciosVisible) return;
            AbrirEditor(lugar);
        }

        /// <summary>
        /// Abre «Mis precios» de ese local si la sesión es su dueño verificado (lo comprueba en el servidor). Lo usa el panel del
        /// negocio (historia 8.5). Devuelve si se abrió.
        /// </summary>
        public async Task<bool> AbrirEditorPrecios(string lugarId)
        {
            var lugar = lugaresPrecios?.Buscar(lugarId);
            if (lugar == null || lugar.Publico || cuentas?.Usuario == null || cuentas.Negocio == null || cuentas.Declaraciones == null) return false;
            string uid = cuentas.Usuario.Uid;
            Resultado<Propiedad> r;
            try { r = await cuentas.Negocio.De(lugarId); }
            catch { return false; }
            if (!r.Ok || !cuentas.Negocio.Mia(r.Valor) || cuentas.Usuario?.Uid != uid || cuentas.Tipo != TipoCuenta.Negocio || !cuentas.Declaraciones.Puede) return false;
            AbrirEditor(lugar);
            return EditorPreciosAbierto;
        }

        void AbrirEditor(Lugar lugar)
        {
            if (EditorPreciosAbierto || lugar == null || lugar.Publico || cuentas?.Usuario == null || cuentas.Declaraciones == null
                || cuentas.Tipo != TipoCuenta.Negocio || !cuentas.Declaraciones.Puede) return;
            cuentas.Declaraciones.Retener(lugar.Id);
            cuentas.Ofertas?.Retener(lugar.Id); // 8.4
            uidEditor = cuentas.Usuario.Uid; indiceVarianteEditor = -1;
            exclusivoAntesEditor = accesibilidad.Exclusivo;
            var v = EditorVista = new EditorPrecios(lugar, AtrasEditorPrecios);
            (raiz.Q("hueco-editar-precios") ?? raiz).Add(v);
            SubirHuecoEditor(); // 8.5: desde el panel «Mi negocio» sale por encima del perfil
            v.RegisterCallback<GeometryChangedEvent>(_ => EscalaFuente.Aplicar(v, EscalaFuente.Sistema));
            v.Cambiado += () => { if (EditorVista == v) DeclararEditorPrecios(v); };
            accesibilidad.Exclusivo = v; ModalNuevo();
            MostrarListaEditor();
            accesibilidad.PedirFoco(v.Titulo);
        }

        Lugar LugarEditor => lugaresPrecios?.Buscar(EditorVista.Lugar.Id) ?? EditorVista.Lugar;

        IReadOnlyList<ConceptoDeclarado> DeclaradosEditor => cuentas.Declaraciones.De(EditorVista.Lugar.Id);

        void MostrarListaEditor()
        {
            var v = EditorVista; if (v == null) return;
            var lugar = LugarEditor; var declarados = DeclaradosEditor;
            var items = new List<ItemEditor>();
            foreach (var c in lugar.Conceptos)
            {
                var d = declarados.FirstOrDefault(x => x.Id == c.Id);
                string estado;
                if (d != null) estado = Textos.T(ClavesTexto.EditorEstadoDeclarado, EditorConcepto.TextoPrecio(d.Forma, d.ImporteCent, d.MaxCent));
                else
                {
                    var web = CalculadoraPrecio.Calcular(c.Fuentes, ahora);
                    estado = web.TienePrecio ? Textos.T(ClavesTexto.EditorEstadoWeb, FormatoPrecio.Precio(web.Valor.Value))
                        : web.EsConsultar ? Textos.T(ClavesTexto.EditorEstadoWeb, Textos.T(ClavesTexto.FichaConsultar))
                        : Textos.T(ClavesTexto.EditorEstadoSinPrecio);
                }
                items.Add(new ItemEditor(c.Id, c.Nombre, estado, d != null));
            }
            // Lo declarado que la web no tiene, detrás
            foreach (var d in declarados)
                if (!lugar.Conceptos.Any(c => c.Id == d.Id))
                    items.Add(new ItemEditor(d.Id, d.Nombre, Textos.T(ClavesTexto.EditorEstadoDeclarado, EditorConcepto.TextoPrecio(d.Forma, d.ImporteCent, d.MaxCent)), true));
            v.MostrarLista(items, ElegirConceptoEditor, NuevoConceptoEditor, cuentas.Declaraciones.Estado(v.Lugar.Id),
                () => cuentas.Declaraciones.Reintentar(v.Lugar.Id));
            PintarOfertasEditor(); // 8.4: la sección «Ofertas» al final de la lista
        }

        bool DeclaracionesCargadas => EditorVista != null && cuentas.Declaraciones.Estado(EditorVista.Lugar.Id) == EstadoLectura.Cargada;

        void ElegirConceptoEditor(ItemEditor item)
        {
            var v = EditorVista; if (v == null || v.Ocupada || !DeclaracionesCargadas) return;
            var lugar = LugarEditor;
            var c = lugar.Conceptos.FirstOrDefault(x => x.Id == item.Id);
            var d = DeclaradosEditor.FirstOrDefault(x => x.Id == item.Id);
            if (d != null)
            {
                AbrirConceptoEditor(d.Clonar(), nombreEditable: c == null, tieneDeclaracion: true,
                    Textos.T(c == null ? ClavesTexto.EditorConceptoDeclarado : ClavesTexto.EditorConceptoWeb));
                return;
            }
            if (c == null) return;
            var borrador = new ConceptoDeclarado { Id = c.Id, Area = c.Area, Nombre = c.Nombre, Unidad = c.Unidad };
            // «Declarar mi precio» parte del precio de la web, si lo hay
            if (c.Fuentes.Web?.Valor is ValorPrecio web && web.EsValido)
            {
                borrador.Forma = web.Forma == FormaPrecio.Desde ? FormaDeclarada.Desde : web.Forma == FormaPrecio.Rango ? FormaDeclarada.Rango : FormaDeclarada.Fijo;
                borrador.ImporteCent = web.ImporteCent; borrador.MaxCent = web.MaxCent ?? 0;
            }
            AbrirConceptoEditor(borrador, false, false, Textos.T(ClavesTexto.EditorConceptoWeb));
        }

        void NuevoConceptoEditor()
        {
            var v = EditorVista; if (v == null || v.Ocupada || !DeclaracionesCargadas) return;
            AbrirConceptoEditor(new ConceptoDeclarado(), true, false, Textos.T(ClavesTexto.EditorConceptoNuevo));
        }

        string subtituloConceptoEditor;

        void AbrirConceptoEditor(ConceptoDeclarado borrador, bool nombreEditable, bool tieneDeclaracion, string subtitulo)
        {
            var v = EditorVista; if (v == null) return;
            subtituloConceptoEditor = subtitulo;
            var concepto = new EditorConcepto(borrador, nombreEditable, tieneDeclaracion, () => { _ = GuardarConceptoEditor(); },
                PedirBorrarEditor, AbrirVarianteEditor);
            v.MostrarConcepto(concepto, subtitulo);
            accesibilidad.PedirFoco(v.Titulo);
        }

        async Task GuardarConceptoEditor()
        {
            var v = EditorVista; var e = v?.Concepto;
            if (v == null || e == null || v.Ocupada || v.Dialogo != null) return;
            CamposEditor.PonerError(e.ErrorEnvio, null);
            if (!DeclaracionesCargadas) { CamposEditor.PonerError(e.ErrorEnvio, Textos.T(ClavesTexto.EditorNoCargado)); return; }
            var c = e.Leer().Clonar();
            string idAnterior = null;
            // Un concepto declarado por el negocio que cambia de nombre cambia de id: nace el nuevo y se borra el viejo
            if (e.NombreEditable && !string.IsNullOrEmpty(e.IdOriginal) && ReglaDeclaracion.IdConcepto(c.Nombre) != e.IdOriginal)
            { c.Id = ""; idAnterior = e.IdOriginal; }
            var otros = LugarEditor.Conceptos.Select(x => x.Id).Concat(DeclaradosEditor.Select(x => x.Id)).Where(id => id != e.IdOriginal).ToList();
            v.PonerOcupada(true);
            try
            {
                var r = await cuentas.Declaraciones.Guardar(v.Lugar.Id, c, idAnterior, otros, e.NombreEditable);
                if (EditorVista != v) return;
                if (r.Estado == EstadoGuardado.Invalida) { e.MostrarFallos(r.Fallos); return; }
                if (r.Ok)
                {
                    MostrarToast(Textos.T(r.ViejoSinBorrar ? ClavesTexto.EditorViejoSinBorrar
                        : r.Estado == EstadoGuardado.EnCola ? ClavesTexto.EditorGuardadoCola : ClavesTexto.EditorGuardado));
                    MostrarListaEditor(); accesibilidad.PedirFoco(v.Titulo);
                }
                else if (r.Estado == EstadoGuardado.NoPermitido) { CerrarEditorPrecios(); MostrarToast(Textos.T(ClavesTexto.EditorSinPermiso)); }
                else CamposEditor.PonerError(e.ErrorEnvio, Textos.T(ClavesTexto.EditorError));
            }
            catch { if (EditorVista == v) CamposEditor.PonerError(e.ErrorEnvio, Textos.T(ClavesTexto.EditorError)); }
            finally { if (EditorVista == v) v.PonerOcupada(false); }
        }

        void PedirBorrarEditor()
        {
            var v = EditorVista; var e = v?.Concepto;
            if (v == null || e == null || v.Ocupada || v.Dialogo != null || !e.TieneDeclaracion) return;
            v.MostrarBorrar(e.Borrador.Nombre, () => { _ = BorrarConceptoEditor(); }, () => v.QuitarDialogo());
            accesibilidad.PedirFoco(v.DialogoTitulo);
        }

        async Task BorrarConceptoEditor()
        {
            var v = EditorVista; var e = v?.Concepto;
            if (v == null || e == null || v.Ocupada) return;
            v.PonerOcupada(true);
            try
            {
                var r = await cuentas.Declaraciones.Borrar(v.Lugar.Id, e.IdOriginal);
                if (EditorVista != v) return;
                v.QuitarDialogo();
                if (r.Ok) { MostrarToast(Textos.T(ClavesTexto.EditorBorrado)); MostrarListaEditor(); accesibilidad.PedirFoco(v.Titulo); }
                else if (r.Estado == EstadoGuardado.NoPermitido) { CerrarEditorPrecios(); MostrarToast(Textos.T(ClavesTexto.EditorSinPermiso)); }
                else CamposEditor.PonerError(e.ErrorEnvio, Textos.T(ClavesTexto.EditorError));
            }
            catch { if (EditorVista == v) { v.QuitarDialogo(); CamposEditor.PonerError(e.ErrorEnvio, Textos.T(ClavesTexto.EditorError)); } }
            finally { if (EditorVista == v) v.PonerOcupada(false); }
        }

        void AbrirVarianteEditor(int indice)
        {
            var v = EditorVista; var e = v?.Concepto;
            if (v == null || e == null || v.Ocupada) return;
            if (indice < 0 && e.Borrador.Variantes.Count >= ParametrosNegocio.DeclaracionVariantesMaximo) return;
            e.Leer(); // lo escrito en el concepto se conserva en el borrador
            indiceVarianteEditor = indice;
            var original = indice >= 0 && indice < e.Borrador.Variantes.Count ? e.Borrador.Variantes[indice] : null;
            v.MostrarVariante(new EditorVariante(original, () => GuardarVarianteEditor(), QuitarVarianteEditor));
            accesibilidad.PedirFoco(v.Titulo);
        }

        void GuardarVarianteEditor()
        {
            var v = EditorVista; var e = v?.Concepto; var ev = v?.Variante;
            if (v == null || e == null || ev == null || v.Paso != PasoEditor.Variante) return;
            var variante = ev.Leer();
            var fallos = ReglaDeclaracion.ValidarVariante(variante);
            if (fallos.Count > 0) { ev.MostrarFallos(fallos); return; }
            if (indiceVarianteEditor >= 0 && indiceVarianteEditor < e.Borrador.Variantes.Count) e.Borrador.Variantes[indiceVarianteEditor] = variante;
            else e.Borrador.Variantes.Add(variante);
            VolverAlConceptoEditor();
        }

        void QuitarVarianteEditor()
        {
            var v = EditorVista; var e = v?.Concepto;
            if (v == null || e == null || v.Paso != PasoEditor.Variante) return;
            if (indiceVarianteEditor >= 0 && indiceVarianteEditor < e.Borrador.Variantes.Count) e.Borrador.Variantes.RemoveAt(indiceVarianteEditor);
            VolverAlConceptoEditor();
        }

        void VolverAlConceptoEditor()
        {
            var v = EditorVista; if (v?.Concepto == null) return;
            indiceVarianteEditor = -1;
            v.Concepto.PintarVariantes();
            v.VolverAlConcepto(subtituloConceptoEditor);
            accesibilidad.PedirFoco(v.Titulo);
        }

        /// <summary>Atrás: del diálogo a la hoja, de una variante al concepto, del concepto a la lista y de la lista, al mapa.</summary>
        void AtrasEditorPrecios()
        {
            var v = EditorVista; if (v == null || v.Ocupada) return;
            if (v.Dialogo != null) { v.QuitarDialogo(); accesibilidad.PedirFoco(v.Titulo); return; }
            switch (v.Paso)
            {
                case PasoEditor.Variante: VolverAlConceptoEditor(); break;
                case PasoEditor.Concepto:
                case PasoEditor.Oferta: MostrarListaEditor(); accesibilidad.PedirFoco(v.Titulo); break;
                default: CerrarEditorPrecios(); break;
            }
        }

        public void CerrarEditorPrecios(bool enfocar = true)
        {
            var v = EditorVista; if (v == null) return;
            EditorVista = null; indiceVarianteEditor = -1; cuentas?.Declaraciones?.Retener(null); cuentas?.Ofertas?.Retener(null); TecladoAndroid.PasarToques(false);
            EscalaFuente.Olvidar(v); v.RemoveFromHierarchy(); accesibilidad?.QuitarControles(v);
            BajarHuecoEditor();
            if (accesibilidad == null) return;
            accesibilidad.Exclusivo = exclusivoAntesEditor; exclusivoAntesEditor = null;
            accesibilidad.Modal = ModalUbicacionAbierta || FichaAbierta || BuscadorAbierto || MenuAbierto || PanelNegocioAbierto;
            accesibilidad.Reconstruir();
            // 8.5: si salió del panel «Mi negocio», el panel vuelve a pedir su local y recibe el foco
            if (PanelNegocioAbierto)
            {
                RetenerLocalPanel();
                if (enfocar) accesibilidad.PedirFoco(vistaPanel.EditarPrecios != null ? (VisualElement)vistaPanel.EditarPrecios : vistaPanel.Titulo);
            }
            else if (enfocar && FichaAbierta) accesibilidad.PedirFoco(ficha.EditarPreciosVisible ? (VisualElement)ficha.BotonEditarPrecios : ficha.Titulo);
        }

        // TalkBack: todos los campos y botones del paso que se ve, en el orden de la pantalla; con el diálogo, solo él
        void DeclararEditorPrecios(EditorPrecios v)
        {
            accesibilidad.QuitarControles(v);
            bool Visible(VisualElement e)
            {
                for (var p = e; p != null && p != v.parent; p = p.parent)
                    if (p.style.display == DisplayStyle.None) return false;
                return EditorVista == v && !ExplicacionAbierta && !AvisoAbierto;
            }
            void Desplazar(VisualElement e) { if (v.panel != null && v.Lista.Contains(e)) v.Lista.ScrollTo(e); }
            void Declarar(VisualElement e)
            {
                if (e is TextField campo)
                    accesibilidad.Boton(campo, () => campo.label, () => campo.Focus(), valor: () => campo.value,
                        visible: () => Visible(campo), enModal: true, grupo: v, alEnfocar: () => Desplazar(campo));
                else if (e is SelectorHora hora)
                    accesibilidad.Ajustable(hora, () => hora.Etiqueta, () => hora.Valor.text, () => hora.Sumar(SelectorHora.Paso),
                        () => hora.Sumar(-SelectorHora.Paso), () => Visible(hora), true, v, () => Desplazar(hora));
                else if (e is SelectorDia finDia)
                    accesibilidad.Ajustable(finDia, () => finDia.Etiqueta, () => finDia.Valor.text, () => finDia.Sumar(1),
                        () => finDia.Sumar(-1), () => Visible(finDia), true, v, () => Desplazar(finDia));
                else if (e is Button b)
                {
                    int dia = v.Variante != null ? v.Variante.BotonesDia.IndexOf(b) : -1;
                    string TextoBoton() => dia >= 0 ? Textos.T(EditorVariante.ClavesDia[dia])
                        : b == v.Cerrar ? v.EtiquetaCerrar
                        : b.userData is string detalle ? b.text + ", " + detalle : b.text;
                    bool Elegido() => b.ClassListContains("alta-tipo--elegido") || b.ClassListContains("editor-dia--elegido");
                    accesibilidad.Boton(b, TextoBoton, () => { if (b.enabledInHierarchy) CamposEditor.Pulsar(b); }, visible: () => Visible(b),
                        seleccionado: dia >= 0 || b.ClassListContains("alta-tipo") ? (Func<bool>)Elegido : null, enModal: true, grupo: v,
                        alEnfocar: () => Desplazar(b));
                }
                else if (e is Label l)
                    accesibilidad.Texto(l, () => l.text, () => Visible(l) && !string.IsNullOrEmpty(l.text), enModal: true, grupo: v,
                        alEnfocar: () => Desplazar(l));
                else foreach (var hijo in e.Children()) Declarar(hijo);
            }
            if (v.Dialogo != null) Declarar(v.Dialogo); else foreach (var hijo in v.Children()) Declarar(hijo);
            accesibilidad.Reconstruir();
        }
    }
}
