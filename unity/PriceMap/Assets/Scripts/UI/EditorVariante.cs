using System;
using System.Collections.Generic;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Formulario de una variante de un concepto declarado (historia 8.3, FR60): un solo tipo de condición (horario, días de la
    /// semana o tipo de cliente) y su propio precio. Las horas se eligen por pasos de 30 minutos y pueden cruzar la medianoche.
    /// </summary>
    internal sealed class EditorVariante : VisualElement
    {
        // Lunes primero, como en España; la letra de cada botón y la clave de su nombre para TalkBack
        public static readonly DayOfWeek[] Semana =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
        };
        static readonly string[] Letras = { "L", "M", "X", "J", "V", "S", "D" };
        public static readonly string[] ClavesDia =
        {
            ClavesTexto.DiaLunes, ClavesTexto.DiaMartes, ClavesTexto.DiaMiercoles, ClavesTexto.DiaJueves, ClavesTexto.DiaViernes,
            ClavesTexto.DiaSabado, ClavesTexto.DiaDomingo,
        };

        readonly VarianteDeclarada original;
        readonly Dictionary<TipoCondicion, Button> chips = new Dictionary<TipoCondicion, Button>();
        readonly VisualElement panelHorario = new VisualElement(), panelDias = new VisualElement(), panelCliente = new VisualElement();
        readonly HashSet<DayOfWeek> dias = new HashSet<DayOfWeek>();

        /// <summary>La variante que se edita (null: una nueva).</summary>
        public VarianteDeclarada Original => original;
        public TipoCondicion Tipo { get; private set; } = TipoCondicion.Horario;
        public IEnumerable<Button> ChipsTipo => chips.Values;
        public Button ChipTipo(TipoCondicion tipo) => chips[tipo];
        public SelectorHora Desde { get; }
        public SelectorHora Hasta { get; }
        public Label Resumen { get; }
        public Label ErrorHoras { get; } = CamposEditor.Error();
        public readonly List<Button> BotonesDia = new List<Button>();
        public Label ErrorDias { get; } = CamposEditor.Error();
        public TextField Cliente { get; }
        public Label ErrorCliente { get; } = CamposEditor.Error();
        public SelectorPrecio Precio { get; }
        public Button Guardar { get; }
        public Button Quitar { get; }
        public EditorVariante(VarianteDeclarada variante, Action guardar, Action quitar)
        {
            original = variante;
            name = "editor-variante";
            Add(CamposEditor.Etiqueta(ClavesTexto.EditorCuando));
            var fila = new VisualElement(); fila.AddToClassList("alta-tipos"); Add(fila);
            Chip(fila, TipoCondicion.Horario, ClavesTexto.EditorHorario);
            Chip(fila, TipoCondicion.Dia, ClavesTexto.EditorDias);
            Chip(fila, TipoCondicion.TipoCliente, ClavesTexto.EditorCliente);

            // Horario: desde y hasta con − y ＋
            Add(panelHorario);
            panelHorario.Add(CamposEditor.Etiqueta(ClavesTexto.EditorDesde));
            Desde = new SelectorHora(Textos.T(ClavesTexto.EditorDesde), "editor-desde", 20 * 60); panelHorario.Add(Desde);
            panelHorario.Add(CamposEditor.Etiqueta(ClavesTexto.EditorHasta));
            Hasta = new SelectorHora(Textos.T(ClavesTexto.EditorHasta), "editor-hasta", 0); panelHorario.Add(Hasta);
            Resumen = HojaPregunta.Texto("", "t-meta"); Resumen.name = "editor-horas-resumen"; Resumen.AddToClassList("editor-resumen"); panelHorario.Add(Resumen);
            panelHorario.Add(ErrorHoras);
            Desde.Cambiado += HorasCambiadas; Hasta.Cambiado += HorasCambiadas;

            // Días de la semana: siete botones
            Add(panelDias);
            panelDias.Add(CamposEditor.Etiqueta(ClavesTexto.EditorDiasTitulo));
            var filaDias = new VisualElement(); filaDias.AddToClassList("editor-dias"); panelDias.Add(filaDias);
            for (int i = 0; i < Semana.Length; i++)
            {
                var dia = Semana[i];
                var b = new Button { name = "editor-dia-" + i, text = Letras[i] };
                b.clickable = new Clickable(() => AlternarDia(dia)); CamposEditor.Registrar(b, () => AlternarDia(dia));
                b.AddToClassList("editor-dia"); b.AddToClassList("t-label");
                BotonesDia.Add(b); filaDias.Add(b);
            }
            panelDias.Add(ErrorDias);

            // Tipo de cliente: texto corto
            Add(panelCliente);
            Cliente = CamposEditor.Texto(ClavesTexto.EditorClienteCampo, ParametrosNegocio.DeclaracionClienteMaximo);
            Cliente.name = "editor-cliente";
            Cliente.RegisterValueChangedCallback(_ => { CamposEditor.PonerError(ErrorCliente, null); });
            panelCliente.Add(Cliente); panelCliente.Add(ErrorCliente);

            Precio = new SelectorPrecio("editor-variante"); Add(Precio);
            Guardar = CamposEditor.Boton(ClavesTexto.EditorGuardarVariante, guardar, true, "editor-variante-guardar"); Add(Guardar);
            Quitar = CamposEditor.Boton(ClavesTexto.EditorQuitarVariante, quitar, false, "editor-variante-quitar"); Add(Quitar);
            Quitar.style.display = variante == null ? DisplayStyle.None : DisplayStyle.Flex;

            if (variante != null) Poner(variante);
            else Elegir(TipoCondicion.Horario);
            HorasCambiadas();
        }

        void Chip(VisualElement fila, TipoCondicion tipo, string clave)
        {
            var b = CamposEditor.Boton(clave, () => Elegir(tipo), nombre: "editor-tipo-" + tipo);
            b.AddToClassList("alta-tipo"); chips[tipo] = b; fila.Add(b);
        }

        void Poner(VarianteDeclarada v)
        {
            Desde.Poner(v.DesdeMinutos); Hasta.Poner(v.HastaMinutos);
            dias.Clear(); foreach (var d in v.Dias) dias.Add(d);
            PintarDias();
            Cliente.SetValueWithoutNotify(v.TipoCliente ?? "");
            Precio.Poner(v.Forma, v.ImporteCent, v.MaxCent);
            Elegir(v.Tipo);
        }

        public void Elegir(TipoCondicion tipo)
        {
            Tipo = tipo;
            foreach (var par in chips) par.Value.EnableInClassList("alta-tipo--elegido", par.Key == tipo);
            panelHorario.style.display = tipo == TipoCondicion.Horario ? DisplayStyle.Flex : DisplayStyle.None;
            panelDias.style.display = tipo == TipoCondicion.Dia ? DisplayStyle.Flex : DisplayStyle.None;
            panelCliente.style.display = tipo == TipoCondicion.TipoCliente ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public bool EsDia(DayOfWeek dia) => dias.Contains(dia);

        public void AlternarDia(DayOfWeek dia)
        {
            if (!dias.Remove(dia)) dias.Add(dia);
            CamposEditor.PonerError(ErrorDias, null);
            PintarDias();
        }

        void PintarDias()
        {
            for (int i = 0; i < Semana.Length; i++) BotonesDia[i].EnableInClassList("editor-dia--elegido", dias.Contains(Semana[i]));
        }

        void HorasCambiadas()
        {
            CamposEditor.PonerError(ErrorHoras, null);
            int d = Desde.Minutos, h = Hasta.Minutos;
            // Cruza la medianoche si acaba antes de empezar y no es a las 00:00 (que es el final del mismo día)
            bool cruza = h < d && h != 0;
            Resumen.text = d == h ? "" : Textos.T(cruza ? ClavesTexto.EditorHorasCruza : ClavesTexto.EditorHorasMismoDia,
                CamposEditor.Hora(d), h == 0 ? "24:00" : CamposEditor.Hora(h));
        }

        /// <summary>La variante tal como está el formulario (con el id de la original si no cambió el tipo de condición, o vacío para que se rehaga).</summary>
        public VarianteDeclarada Leer()
        {
            // El id sale del tipo de condición (y del tipo de cliente): si cambia, el id viejo ya no describe la variante y se rehace
            bool mismoId = original != null && original.Tipo == Tipo
                && (Tipo != TipoCondicion.TipoCliente || ReglaDeclaracion.Slug(original.TipoCliente) == ReglaDeclaracion.Slug((Cliente.value ?? "").Trim()));
            var v = new VarianteDeclarada { Id = mismoId ? original.Id : "", Tipo = Tipo };
            if (Tipo == TipoCondicion.Horario) { v.DesdeMinutos = Desde.Minutos; v.HastaMinutos = Hasta.Minutos; }
            else if (Tipo == TipoCondicion.Dia) { foreach (var d in Semana) if (dias.Contains(d)) v.Dias.Add(d); }
            else v.TipoCliente = (Cliente.value ?? "").Trim();
            v.Forma = Precio.Forma;
            Precio.Leer(out v.ImporteCent, out v.MaxCent);
            return v;
        }

        /// <summary>Pone cada error junto a su campo, todos a la vez, sin borrar nada de lo escrito.</summary>
        public void MostrarFallos(IReadOnlyList<FalloDeclaracion> fallos)
        {
            var precio = new List<ErrorDeclaracion>();
            string horas = null, diasError = null, cliente = null;
            foreach (var f in fallos)
                switch (f.Error)
                {
                    case ErrorDeclaracion.HorasIguales: horas = Textos.T(ClavesTexto.EditorErrorHoras); break;
                    case ErrorDeclaracion.SinDias: diasError = Textos.T(ClavesTexto.EditorErrorDias); break;
                    case ErrorDeclaracion.SinTipoCliente: cliente = Textos.T(ClavesTexto.EditorErrorCliente); break;
                    case ErrorDeclaracion.TipoClienteLargo: cliente = Textos.T(ClavesTexto.EditorErrorClienteLargo); break;
                    default: precio.Add(f.Error); break;
                }
            CamposEditor.PonerError(ErrorHoras, horas);
            CamposEditor.PonerError(ErrorDias, diasError);
            CamposEditor.PonerError(ErrorCliente, cliente);
            Precio.MostrarErrores(precio);
        }
    }
}
