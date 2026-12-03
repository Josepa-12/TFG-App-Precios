using System;
using System.Collections.Generic;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Formulario de un concepto declarado (historia 8.3): nombre (solo si es nuevo o declarado por el negocio; el de la web no
    /// se cambia), forma e importe, unidad y variantes. Guarda un concepto cada vez. Lo que se escribe no se pierde al mostrar
    /// errores ni al editar una variante.
    /// </summary>
    internal sealed class EditorConcepto : VisualElement
    {
        readonly Action<int> abrirVariante;
        readonly List<Button> botonesVariante = new List<Button>();

        /// <summary>La copia con la que se trabaja: sus variantes se editan aquí y el resto se lee del formulario.</summary>
        public ConceptoDeclarado Borrador { get; }
        /// <summary>Id con el que se abrió (vacío si es nuevo): al renombrar uno declarado nace otro y este se borra.</summary>
        public string IdOriginal { get; }
        public bool NombreEditable { get; }
        /// <summary>Ya hay algo declarado en este concepto: se puede borrar.</summary>
        public bool TieneDeclaracion { get; }
        public TextField Nombre { get; }
        public Label ErrorNombre { get; } = CamposEditor.Error();
        public SelectorPrecio Precio { get; }
        public TextField Unidad { get; }
        public Label ErrorUnidad { get; } = CamposEditor.Error();
        public VisualElement FilaVariantes { get; } = new VisualElement();
        public Button AnadirVariante { get; }
        public Label ErrorVariantes { get; } = CamposEditor.Error();
        public Label ErrorEnvio { get; } = CamposEditor.Error();
        public Button Guardar { get; }
        public Button Borrar { get; }
        public IReadOnlyList<Button> BotonesVariante => botonesVariante;
        public event Action Cambiado;

        public EditorConcepto(ConceptoDeclarado borrador, bool nombreEditable, bool tieneDeclaracion, Action guardar, Action borrar, Action<int> variante)
        {
            Borrador = borrador ?? throw new ArgumentNullException(nameof(borrador));
            IdOriginal = borrador.Id ?? "";
            NombreEditable = nombreEditable; TieneDeclaracion = tieneDeclaracion; abrirVariante = variante;
            name = "editor-concepto";

            Nombre = CamposEditor.Texto(ClavesTexto.EditorNombre, ParametrosNegocio.DeclaracionNombreMaximo);
            Nombre.name = "editor-nombre"; Nombre.SetValueWithoutNotify(borrador.Nombre ?? "");
            Nombre.RegisterValueChangedCallback(_ => CamposEditor.PonerError(ErrorNombre, null));
            if (nombreEditable) { Add(Nombre); Add(ErrorNombre); }

            Precio = new SelectorPrecio("editor"); Add(Precio);
            Precio.Poner(borrador.Forma, borrador.ImporteCent, borrador.MaxCent);

            Unidad = CamposEditor.Texto(ClavesTexto.EditorUnidad, ParametrosNegocio.DeclaracionUnidadMaxima + 10);
            Unidad.name = "editor-unidad"; Unidad.SetValueWithoutNotify(borrador.Unidad ?? "");
            Unidad.RegisterValueChangedCallback(_ => CamposEditor.PonerError(ErrorUnidad, null));
            Add(Unidad); Add(ErrorUnidad);

            Add(CamposEditor.Etiqueta(ClavesTexto.EditorVariantes));
            Add(FilaVariantes);
            AnadirVariante = CamposEditor.Boton(ClavesTexto.EditorAnadirVariante, () => abrirVariante?.Invoke(-1), nombre: "editor-anadir-variante");
            Add(AnadirVariante); Add(ErrorVariantes);
            PintarVariantes();

            Add(ErrorEnvio);
            Guardar = CamposEditor.Boton(ClavesTexto.EditorGuardar, guardar, true, "editor-guardar"); Add(Guardar);
            Borrar = CamposEditor.Boton(ClavesTexto.EditorBorrar, borrar, false, "editor-borrar"); Borrar.AddToClassList("editor-borrar");
            Borrar.style.display = tieneDeclaracion ? DisplayStyle.Flex : DisplayStyle.None;
            Add(Borrar);
        }

        /// <summary>Vuelve a dibujar la lista de variantes del borrador (al añadir, cambiar o quitar una).</summary>
        public void PintarVariantes()
        {
            FilaVariantes.Clear(); botonesVariante.Clear();
            for (int i = 0; i < Borrador.Variantes.Count; i++)
            {
                int indice = i; var v = Borrador.Variantes[i];
                var fila = new VisualElement(); fila.AddToClassList("editor-fila"); FilaVariantes.Add(fila);
                var texto = HojaPregunta.Texto(ResumenVariante(v), "t-body"); texto.AddToClassList("editor-fila__texto"); fila.Add(texto);
                var b = CamposEditor.Boton(ClavesTexto.EditorEditar, () => abrirVariante?.Invoke(indice), nombre: "editor-variante-" + i);
                b.AddToClassList("editor-mini"); b.userData = ResumenVariante(v); fila.Add(b); botonesVariante.Add(b);
            }
            AnadirVariante.style.display = Borrador.Variantes.Count >= ParametrosNegocio.DeclaracionVariantesMaximo ? DisplayStyle.None : DisplayStyle.Flex;
            Cambiado?.Invoke();
        }

        /// <summary>«De 20:00 a 24:00 · 24 €» (o «Lun a vie · desde 9 €», «Jubilados · 8 €»).</summary>
        public static string ResumenVariante(VarianteDeclarada v)
        {
            string condicion = FilaConcepto.TextoCondicion(ReglaDeclaracion.Condicion(v), Textos.T);
            return condicion + " · " + TextoPrecio(v.Forma, v.ImporteCent, v.MaxCent);
        }

        public static string TextoPrecio(FormaDeclarada forma, int importe, int max)
        {
            var valor = ReglaDeclaracion.Valor(forma, importe, max);
            return valor.HasValue ? FormatoPrecio.Precio(valor.Value) : Textos.T(ClavesTexto.FichaConsultar);
        }

        /// <summary>Pasa lo escrito al borrador (importes que no valen se quedan en 0 y los marca la validación) y lo devuelve.</summary>
        public ConceptoDeclarado Leer()
        {
            if (NombreEditable) Borrador.Nombre = (Nombre.value ?? "").Trim();
            Borrador.Unidad = (Unidad.value ?? "").Trim();
            Borrador.Forma = Precio.Forma;
            Precio.Leer(out int importe, out int max);
            Borrador.ImporteCent = importe; Borrador.MaxCent = max;
            return Borrador;
        }

        /// <summary>Pone cada error junto a su campo, todos a la vez, sin borrar nada de lo escrito.</summary>
        public void MostrarFallos(IReadOnlyList<FalloDeclaracion> fallos)
        {
            var precio = new List<ErrorDeclaracion>();
            string nombre = null, unidad = null, variantes = null;
            foreach (var f in fallos)
            {
                if (f.Variante >= 0) { variantes = Textos.T(ClavesTexto.EditorError); continue; } // una variante guardada antes no debería fallar
                switch (f.Error)
                {
                    case ErrorDeclaracion.NombreCorto: nombre = Textos.T(ClavesTexto.EditorErrorNombreCorto); break;
                    case ErrorDeclaracion.NombreLargo: nombre = Textos.T(ClavesTexto.EditorErrorNombreLargo); break;
                    case ErrorDeclaracion.NombreRepetido: nombre = Textos.T(ClavesTexto.EditorErrorNombreRepetido); break;
                    case ErrorDeclaracion.UnidadLarga: unidad = Textos.T(ClavesTexto.EditorErrorUnidad); break;
                    case ErrorDeclaracion.DemasiadasVariantes: variantes = Textos.T(ClavesTexto.EditorErrorTope); break;
                    default: precio.Add(f.Error); break;
                }
            }
            CamposEditor.PonerError(ErrorNombre, nombre);
            CamposEditor.PonerError(ErrorUnidad, unidad);
            CamposEditor.PonerError(ErrorVariantes, variantes);
            Precio.MostrarErrores(precio);
        }
    }
}
