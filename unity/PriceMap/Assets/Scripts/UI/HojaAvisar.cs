using System;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// «¿Qué está mal?» (historia 7.1, maqueta del 02/12 opción B): hoja modal de la ficha de un lugar para avisar de un
    /// precio incorrecto. «Sobre qué» (chips: todo el negocio y un chip por concepto del lugar) y «Motivo» (botones de radio).
    /// «El negocio ha cerrado» solo va con «Todo el negocio» y los otros dos motivos piden un concepto, como el
    /// <see cref="Aviso"/>: marcar «cerrado» pasa a «Todo el negocio» (y desactiva los conceptos); elegir «Todo el negocio»
    /// quita un motivo de precio; marcar un motivo de precio con «Todo el negocio» pasa al primer concepto. Sin texto libre y
    /// anónimo. Esta clase no envía nada: llama a <c>enviar</c> y la pantalla (PantallaMapaAvisos) llama a ServicioAvisos.
    /// </summary>
    public sealed class HojaAvisar : VisualElement
    {
        /// <summary>Elegido «Todo el negocio» (el concepto de un aviso de cierre).</summary>
        public const string TodoElNegocio = Aviso.TodoElNegocio;
        public const string ClaseElegido = "aviso-elegido";

        readonly Action<string, TipoAviso> enviar;
        readonly string primerConcepto;

        public Lugar Lugar { get; }
        public Label Titulo { get; }
        public Label Subtitulo { get; }
        public Label RotuloSobre { get; }
        public Label RotuloMotivo { get; }
        public BotonRedondo Cerrar { get; }
        public ScrollView Lista { get; }
        public Button Enviar { get; }
        /// <summary>«Todo el negocio» primero y luego un chip por concepto (id del concepto, chip).</summary>
        public IReadOnlyList<(string id, string nombre, Button boton)> Chips => chips;
        /// <summary>Los tres motivos en el orden de la maqueta (con su frase y su botón).</summary>
        public IReadOnlyList<(TipoAviso tipo, string texto, Button boton)> Motivos => motivos;
        readonly List<(string id, string nombre, Button boton)> chips = new List<(string, string, Button)>();
        readonly List<(TipoAviso tipo, string texto, Button boton)> motivos = new List<(TipoAviso, string, Button)>();

        /// <summary>Lo elegido en «Sobre qué»: el id de un concepto o <see cref="TodoElNegocio"/>.</summary>
        public string Concepto { get; private set; }
        /// <summary>Lo elegido en «Motivo»; null hasta que se elija.</summary>
        public TipoAviso? Motivo { get; private set; }
        public bool Enviando { get; private set; }
        /// <summary>Ha cambiado lo elegido o el envío (TalkBack relee sus controles).</summary>
        public event Action Cambiado;

        public HojaAvisar(Lugar lugar, IEnumerable<Concepto> conceptos, Action cerrar, Action<string, TipoAviso> enviar)
        {
            Lugar = lugar ?? throw new ArgumentNullException(nameof(lugar));
            this.enviar = enviar;
            name = "hoja-avisar"; AddToClassList("preguntas-velo");
            RegisterCallback<ClickEvent>(e => { if (e.target == this) cerrar(); });
            var hoja = new VisualElement { name = "avisar-hoja" }; hoja.AddToClassList("preguntas-hoja"); hoja.AddToClassList("aviso-hoja"); Add(hoja);
            var cabecera = new VisualElement(); cabecera.AddToClassList("preguntas-cabecera"); hoja.Add(cabecera);
            Titulo = HojaPregunta.Texto(Textos.T(ClavesTexto.AvisarTitulo), "t-title"); cabecera.Add(Titulo);
            Cerrar = new BotonRedondo(Icono.Cerrar, cerrar) { name = "avisar-cerrar" }; cabecera.Add(Cerrar);
            Lista = new ScrollView { name = "avisar-lista" }; Lista.AddToClassList("preguntas-lista"); hoja.Add(Lista);
            Subtitulo = HojaPregunta.Texto(Textos.T(ClavesTexto.AvisarAnonimo), "t-body"); Lista.Add(Subtitulo);

            RotuloSobre = HojaPregunta.Texto(Textos.T(ClavesTexto.AvisarSobreQue), "t-label"); RotuloSobre.AddToClassList("aviso-rotulo"); Lista.Add(RotuloSobre);
            var fila = new VisualElement { name = "avisar-chips" }; fila.AddToClassList("aviso-chips"); Lista.Add(fila);
            var vistos = new HashSet<string>();
            var lista = (conceptos ?? Enumerable.Empty<Concepto>()).Where(c => c != null && vistos.Add(c.Id)).ToList();
            primerConcepto = lista.Count > 0 ? lista[0].Id : null;
            Chip(TodoElNegocio, Textos.T(ClavesTexto.AvisarTodo), fila);
            foreach (var c in lista) Chip(c.Id, c.Nombre, fila);

            RotuloMotivo = HojaPregunta.Texto(Textos.T(ClavesTexto.AvisarMotivo), "t-label"); RotuloMotivo.AddToClassList("aviso-rotulo"); Lista.Add(RotuloMotivo);
            Radio(TipoAviso.PrecioCambiado, ClavesTexto.AvisarPrecioCambiado);
            Radio(TipoAviso.NoSeOfrece, ClavesTexto.AvisarNoSeOfrece);
            Radio(TipoAviso.Cerrado, ClavesTexto.AvisarCerrado);

            Enviar = new Button(Pulsar) { name = "avisar-enviar", text = Textos.T(ClavesTexto.AvisarEnviar) };
            Enviar.AddToClassList("pregunta-boton"); Enviar.AddToClassList("pregunta-principal"); Enviar.AddToClassList("t-label");
            Enviar.AddToClassList("aviso-enviar");
            hoja.Add(Enviar);

            // Con conceptos, el primero ya está elegido (un aviso de precio lo pide); «cerrado» lo cambia a todo el negocio
            Concepto = primerConcepto ?? TodoElNegocio;
            Actualizar();
        }

        void Chip(string id, string nombre, VisualElement padre)
        {
            var b = new Button(() => ElegirConcepto(id)) { name = "avisar-chip-" + id, text = nombre };
            b.AddToClassList("aviso-chip"); b.AddToClassList("t-label");
            padre.Add(b); chips.Add((id, nombre, b));
        }

        void Radio(TipoAviso tipo, string clave)
        {
            string texto = Textos.T(clave);
            var b = new Button(() => ElegirMotivo(tipo)) { name = "avisar-motivo-" + TiposAviso.Texto(tipo), text = "" };
            b.AddToClassList("aviso-radio");
            var punto = new VisualElement { pickingMode = PickingMode.Ignore }; punto.AddToClassList("aviso-radio__punto"); b.Add(punto);
            var etiqueta = HojaPregunta.Texto(texto, "t-body"); etiqueta.pickingMode = PickingMode.Ignore;
            etiqueta.AddToClassList("aviso-radio__texto"); b.Add(etiqueta);
            Lista.Add(b); motivos.Add((tipo, texto, b));
        }

        /// <summary>Elige «Sobre qué»; no hace nada con «cerrado» marcado (los conceptos están desactivados) ni enviando.</summary>
        public void ElegirConcepto(string id)
        {
            if (Enviando || !chips.Exists(c => c.id == id)) return;
            if (id != TodoElNegocio && Motivo == TipoAviso.Cerrado) return;
            if (id == TodoElNegocio && Motivo.HasValue && Motivo != TipoAviso.Cerrado) Motivo = null;
            Concepto = id;
            Actualizar();
        }

        /// <summary>Elige el motivo, con las reglas de la clase; sin ningún concepto, los de precio no se pueden elegir.</summary>
        public void ElegirMotivo(TipoAviso tipo)
        {
            if (Enviando || !motivos.Exists(m => m.tipo == tipo)) return;
            if (tipo == TipoAviso.Cerrado) Concepto = TodoElNegocio;
            else
            {
                if (primerConcepto == null) return;
                if (Concepto == TodoElNegocio) Concepto = primerConcepto;
            }
            Motivo = tipo;
            Actualizar();
        }

        /// <summary>«Enviar aviso»: llama a <c>enviar</c> con lo elegido si hay motivo y no se está enviando.</summary>
        public void Pulsar()
        {
            if (Enviando || !Motivo.HasValue) return;
            enviar?.Invoke(Concepto, Motivo.Value);
        }

        /// <summary>Marca el envío en curso (todo desactivado hasta la respuesta) o lo quita.</summary>
        public void PonerEnviando(bool enviando)
        {
            if (Enviando == enviando) return;
            Enviando = enviando;
            Actualizar();
        }

        /// <summary>Si ese chip se puede tocar ahora.</summary>
        public bool ChipActivo(string id) =>
            !Enviando && (id == TodoElNegocio || Motivo != TipoAviso.Cerrado);

        /// <summary>Si ese motivo se puede elegir ahora.</summary>
        public bool MotivoActivo(TipoAviso tipo) =>
            !Enviando && (tipo == TipoAviso.Cerrado || primerConcepto != null);

        void Actualizar()
        {
            foreach (var c in chips)
            {
                c.boton.EnableInClassList(ClaseElegido, c.id == Concepto);
                c.boton.SetEnabled(ChipActivo(c.id));
            }
            foreach (var m in motivos)
            {
                m.boton.EnableInClassList(ClaseElegido, m.tipo == Motivo);
                m.boton.SetEnabled(MotivoActivo(m.tipo));
            }
            Enviar.SetEnabled(!Enviando && Motivo.HasValue);
            Cambiado?.Invoke();
        }
    }
}
