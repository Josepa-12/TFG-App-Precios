using System;
using System.Collections.Generic;
using System.Globalization;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Fecha de fin de una oferta en pasos de un día con − y ＋ de 48 dp, sin teclado (historia 8.4). Va de hoy a 90 días
    /// después; con TalkBack es un control ajustable (la pantalla lo declara).
    /// </summary>
    internal sealed class SelectorDia : VisualElement
    {
        public Button Menos { get; }
        public Button Mas { get; }
        public Label Valor { get; }
        public string Etiqueta { get; }
        public DateTime Dia { get; private set; }
        public DateTime Hoy { get; }
        public event Action Cambiado;

        public SelectorDia(string etiqueta, string nombre, DateTime hoy, DateTime dia)
        {
            Etiqueta = etiqueta; name = nombre; Hoy = hoy.Date;
            AddToClassList("editor-hora");
            Menos = Boton("−", -1, nombre + "-menos");
            Valor = new Label { name = nombre + "-valor", pickingMode = PickingMode.Ignore }; Valor.AddToClassList("t-title"); Valor.AddToClassList("editor-hora__valor");
            Mas = Boton("＋", 1, nombre + "-mas");
            Add(Menos); Add(Valor); Add(Mas);
            Poner(dia);
        }

        Button Boton(string texto, int delta, string nombre)
        {
            var b = new Button { name = nombre, text = texto };
            b.clickable = new Clickable(() => Sumar(delta), 400, 120);
            b.AddToClassList("editor-hora__boton"); b.AddToClassList("t-title");
            return b;
        }

        public void Poner(DateTime dia)
        {
            var d = dia.Date;
            if (d < Hoy) d = Hoy;
            if (d > Hoy.AddDays(ReglaOferta.DiasMaximo)) d = Hoy.AddDays(ReglaOferta.DiasMaximo);
            Dia = d;
            Valor.text = d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        public void Sumar(int dias) { Poner(Dia.AddDays(dias)); Cambiado?.Invoke(); }
    }

    /// <summary>
    /// Formulario de una oferta nueva (historia 8.4): texto, precio opcional y último día. Lo que se escribe no se pierde al
    /// mostrar errores.
    /// </summary>
    internal sealed class EditorOferta : VisualElement
    {
        public TextField Texto { get; }
        public Label ErrorTexto { get; } = CamposEditor.Error();
        public CampoImporte Precio { get; }
        public SelectorDia Fin { get; }
        public Label ErrorFin { get; } = CamposEditor.Error();
        public Label ErrorEnvio { get; } = CamposEditor.Error();
        public Button Publicar { get; }
        public event Action Cambiado;

        public EditorOferta(DateTime hoy, Action publicar)
        {
            name = "editor-oferta";
            Texto = CamposEditor.Texto(ClavesTexto.OfertaEditorTexto, ReglaOferta.TextoMaximo);
            Texto.name = "oferta-campo-texto";
            Texto.RegisterValueChangedCallback(_ => CamposEditor.PonerError(ErrorTexto, null));
            Add(Texto); Add(ErrorTexto);
            Precio = new CampoImporte(ClavesTexto.OfertaEditorPrecio, "oferta-campo-precio"); Add(Precio);
            Add(CamposEditor.Etiqueta(ClavesTexto.OfertaEditorFin));
            Fin = new SelectorDia(Textos.T(ClavesTexto.OfertaEditorFin), "oferta-fin", hoy, hoy.AddDays(7));
            Fin.Cambiado += () => { CamposEditor.PonerError(ErrorFin, null); Cambiado?.Invoke(); };
            Add(Fin); Add(ErrorFin);
            Add(ErrorEnvio);
            Publicar = CamposEditor.Boton(ClavesTexto.OfertaEditorPublicar, publicar, true, "oferta-publicar"); Add(Publicar);
        }

        /// <summary>El precio escrito: null si el campo está vacío; con un texto que no vale, 0 (la validación lo marca).</summary>
        public int? LeerPrecio() => string.IsNullOrWhiteSpace(Precio.Campo.value) ? (int?)null : Precio.Leer();

        public void MostrarErrores(IReadOnlyList<ErrorOferta> errores)
        {
            string texto = null, precio = null, fin = null;
            foreach (var e in errores)
                switch (e)
                {
                    case ErrorOferta.TextoCorto: texto = ClavesTexto.OfertaErrorTextoCorto; break;
                    case ErrorOferta.TextoLargo: texto = ClavesTexto.OfertaErrorTextoLargo; break;
                    case ErrorOferta.PrecioCero: precio = Precio.Motivo == MotivoImporte.NoValido ? ClavesTexto.EditorErrorImporteNoValido : ClavesTexto.EditorErrorImporteCero; break;
                    case ErrorOferta.PrecioAlto: precio = ClavesTexto.EditorErrorImporteAlto; break;
                    case ErrorOferta.FinPasado: fin = ClavesTexto.OfertaErrorFinPasado; break;
                    case ErrorOferta.FinLejano: fin = ClavesTexto.OfertaErrorFinLejano; break;
                }
            CamposEditor.PonerError(ErrorTexto, texto == null ? null : Textos.T(texto));
            CamposEditor.PonerError(Precio.Error, precio == null ? null : Textos.T(precio));
            CamposEditor.PonerError(ErrorFin, fin == null ? null : Textos.T(fin));
        }
    }
}
