using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Piezas de los formularios del editor de precios (historia 8.3): campo de texto, botón, etiqueta, error y chips.</summary>
    internal static class CamposEditor
    {
        public static TextField Texto(string clave, int maximo, TouchScreenKeyboardType teclado = TouchScreenKeyboardType.Default)
        {
            var c = new TextField(Textos.T(clave)) { maxLength = maximo, keyboardType = teclado };
            c.AddToClassList("negocio-correo"); c.AddToClassList("t-body");
            // Sin pasar los toques, la app deja de dibujar con el teclado (ver TecladoAndroid)
            c.RegisterCallback<FocusInEvent>(_ => { TecladoAndroid.PasarToques(true); c.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(c); });
            c.RegisterCallback<FocusOutEvent>(_ => TecladoAndroid.PasarToques(false));
            c.RegisterCallback<DetachFromPanelEvent>(_ => TecladoAndroid.PasarToques(false));
            return c;
        }

        public static Label Error()
        {
            var l = new Label(); l.AddToClassList("negocio-error"); l.AddToClassList("t-meta"); l.style.display = DisplayStyle.None;
            return l;
        }

        public static void PonerError(Label l, string texto)
        {
            l.text = texto ?? "";
            l.style.display = string.IsNullOrEmpty(texto) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        static readonly ConditionalWeakTable<Button, Action> Acciones = new ConditionalWeakTable<Button, Action>();

        /// <summary>Lo que hace el botón al pulsarlo (para TalkBack, que no toca: pulsa).</summary>
        public static void Pulsar(Button b) { if (Acciones.TryGetValue(b, out var accion)) accion?.Invoke(); }
        public static void Registrar(Button b, Action accion) { Acciones.Remove(b); Acciones.Add(b, accion); }

        public static Button Boton(string clave, Action accion, bool principal = false, string nombre = null)
        {
            var b = new Button(accion) { text = Textos.T(clave) };
            Registrar(b, accion);
            if (nombre != null) b.name = nombre;
            b.AddToClassList("pregunta-boton"); b.AddToClassList(principal ? "pregunta-principal" : "pregunta-secundario"); b.AddToClassList("t-label");
            return b;
        }

        public static Label Etiqueta(string clave)
        {
            var l = HojaPregunta.Texto(Textos.T(clave), "t-label"); l.AddToClassList("editor-etiqueta");
            return l;
        }

        /// <summary>Importe en céntimos como se escribe: «12,50» (coma, dos decimales).</summary>
        public static string Importe(int cent) =>
            cent <= 0 ? "" : (cent / 100m).ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');

        public static string Hora(int minutos) => $"{minutos / 60:00}:{minutos % 60:00}";
    }

    /// <summary>Campo de un importe en euros con su error al lado (historia 8.3); lo lee <see cref="ReglaImporte"/>.</summary>
    internal sealed class CampoImporte : VisualElement
    {
        public TextField Campo { get; }
        public Label Error { get; } = CamposEditor.Error();
        /// <summary>Qué falló al leer el texto la última vez (null si valió).</summary>
        public MotivoImporte? Motivo { get; private set; }

        public CampoImporte(string clave, string nombre)
        {
            Campo = CamposEditor.Texto(clave, 12, TouchScreenKeyboardType.DecimalPad);
            Campo.name = nombre;
            Campo.RegisterValueChangedCallback(_ => CamposEditor.PonerError(Error, null));
            Add(Campo); Add(Error);
        }

        public void Poner(int cent) { Campo.SetValueWithoutNotify(CamposEditor.Importe(cent)); CamposEditor.PonerError(Error, null); }

        /// <summary>El importe en céntimos; con un texto que no vale, 0 (la validación lo marcará junto al campo).</summary>
        public int Leer()
        {
            var lectura = ReglaImporte.Leer(Campo.value);
            Motivo = lectura.Motivo;
            return lectura.Ok ? lectura.ImporteCent.Value : (lectura.Motivo == MotivoImporte.Alto ? int.MaxValue : 0);
        }
    }

    /// <summary>
    /// Forma del precio (fijo, desde, rango o «a consultar») con su importe o su mínimo y máximo (historia 8.3). Lo usan el
    /// concepto y cada variante.
    /// </summary>
    internal sealed class SelectorPrecio : VisualElement
    {
        static readonly FormaDeclarada[] Formas = { FormaDeclarada.Fijo, FormaDeclarada.Desde, FormaDeclarada.Rango, FormaDeclarada.Consultar };
        static readonly string[] ClavesForma =
        {
            ClavesTexto.EditorFormaFijo, ClavesTexto.EditorFormaDesde, ClavesTexto.EditorFormaRango, ClavesTexto.EditorFormaConsultar,
        };

        readonly Dictionary<FormaDeclarada, Button> chips = new Dictionary<FormaDeclarada, Button>();
        public FormaDeclarada Forma { get; private set; } = FormaDeclarada.Fijo;
        public CampoImporte Importe { get; }
        public CampoImporte Maximo { get; }
        public IEnumerable<Button> Chips => chips.Values;
        public event Action Cambiado;

        public SelectorPrecio(string prefijo)
        {
            Add(CamposEditor.Etiqueta(ClavesTexto.EditorForma));
            var fila = new VisualElement(); fila.AddToClassList("alta-tipos"); Add(fila);
            for (int i = 0; i < Formas.Length; i++)
            {
                var forma = Formas[i];
                var b = CamposEditor.Boton(ClavesForma[i], () => Elegir(forma), nombre: prefijo + "-forma-" + ReglaDeclaracion.Clave(forma));
                b.AddToClassList("alta-tipo"); chips[forma] = b; fila.Add(b);
            }
            Importe = new CampoImporte(ClavesTexto.EditorImporte, prefijo + "-importe"); Add(Importe);
            Maximo = new CampoImporte(ClavesTexto.EditorMaximo, prefijo + "-maximo"); Add(Maximo);
            Elegir(FormaDeclarada.Fijo);
        }

        public void Elegir(FormaDeclarada forma)
        {
            Forma = forma;
            foreach (var par in chips) par.Value.EnableInClassList("alta-tipo--elegido", par.Key == forma);
            Importe.style.display = forma == FormaDeclarada.Consultar ? DisplayStyle.None : DisplayStyle.Flex;
            Maximo.style.display = forma == FormaDeclarada.Rango ? DisplayStyle.Flex : DisplayStyle.None;
            Importe.Campo.label = Textos.T(forma == FormaDeclarada.Rango ? ClavesTexto.EditorMinimo : ClavesTexto.EditorImporte);
            Cambiado?.Invoke();
        }

        public void Poner(FormaDeclarada forma, int importe, int max)
        {
            Importe.Poner(importe); Maximo.Poner(max);
            Elegir(forma);
        }

        public void Leer(out int importe, out int max)
        {
            importe = Forma == FormaDeclarada.Consultar ? 0 : Importe.Leer();
            max = Forma == FormaDeclarada.Rango ? Maximo.Leer() : 0;
        }

        /// <summary>Pone junto a su campo los errores de este precio (los de la variante o del concepto que se le den).</summary>
        public void MostrarErrores(IEnumerable<ErrorDeclaracion> errores)
        {
            string importe = null, max = null;
            foreach (var e in errores)
                switch (e)
                {
                    case ErrorDeclaracion.ImporteCero: importe = Importe.Motivo == MotivoImporte.NoValido ? ClavesTexto.EditorErrorImporteNoValido : ClavesTexto.EditorErrorImporteCero; break;
                    case ErrorDeclaracion.ImporteAlto: importe = ClavesTexto.EditorErrorImporteAlto; break;
                    case ErrorDeclaracion.MaximoCero: max = Maximo.Motivo == MotivoImporte.NoValido ? ClavesTexto.EditorErrorImporteNoValido : ClavesTexto.EditorErrorImporteCero; break;
                    case ErrorDeclaracion.MaximoAlto: max = ClavesTexto.EditorErrorImporteAlto; break;
                    case ErrorDeclaracion.RangoInvertido: max = ClavesTexto.EditorErrorRango; break;
                }
            CamposEditor.PonerError(Importe.Error, importe == null ? null : Textos.T(importe));
            CamposEditor.PonerError(Maximo.Error, max == null ? null : Textos.T(max));
        }
    }

    /// <summary>
    /// Hora en pasos de 30 minutos con − y ＋ de 48 dp, sin teclado (historia 8.3, maqueta A). Un toque largo repite el paso;
    /// con TalkBack es un control ajustable (la pantalla lo declara). Da la vuelta a las 24 h.
    /// </summary>
    internal sealed class SelectorHora : VisualElement
    {
        public const int Paso = ParametrosNegocio.DeclaracionHoraPasoMinutos;
        public Button Menos { get; }
        public Button Mas { get; }
        public Label Valor { get; }
        /// <summary>Lo que se lee con TalkBack: «Desde» o «Hasta».</summary>
        public string Etiqueta { get; }
        public int Minutos { get; private set; }
        public event Action Cambiado;

        public SelectorHora(string etiqueta, string nombre, int minutos)
        {
            Etiqueta = etiqueta; name = nombre;
            AddToClassList("editor-hora");
            Menos = Boton("−", -Paso, nombre + "-menos");
            Valor = new Label { name = nombre + "-valor", pickingMode = PickingMode.Ignore }; Valor.AddToClassList("t-title"); Valor.AddToClassList("editor-hora__valor");
            Mas = Boton("＋", Paso, nombre + "-mas");
            Add(Menos); Add(Valor); Add(Mas);
            Poner(minutos);
        }

        Button Boton(string texto, int delta, string nombre)
        {
            var b = new Button { name = nombre, text = texto };
            // Pulsar ya mueve media hora; si se mantiene, repite cada 120 ms pasados 400 ms
            b.clickable = new Clickable(() => Sumar(delta), 400, 120);
            b.AddToClassList("editor-hora__boton"); b.AddToClassList("t-title");
            return b;
        }

        public void Poner(int minutos)
        {
            Minutos = ((minutos % ReglaDeclaracion.MinutosDia) + ReglaDeclaracion.MinutosDia) % ReglaDeclaracion.MinutosDia;
            Valor.text = CamposEditor.Hora(Minutos);
        }

        public void Sumar(int delta) { Poner(Minutos + delta); Cambiado?.Invoke(); }
    }
}
