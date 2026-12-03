using System;
using System.Collections.Generic;
using System.Globalization;
using PriceMap.Dominio;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>
    /// Bloque «Ofertas» de la ficha (historia 8.4), bajo la fila de acciones: por cada oferta vigente, su texto, «Por 9,90 €»
    /// si lo dice y «Hasta el 30/11», con «¿Ya no está vigente?» para avisar (clientes y sin cuenta; el aviso lo hace la pantalla).
    /// </summary>
    public sealed class BloqueOfertas : VisualElement
    {
        readonly List<(VisualElement elemento, string texto)> talkBack = new List<(VisualElement, string)>();
        readonly List<Button> botones = new List<Button>();
        readonly Action<Oferta> avisarAccion;

        public Label Titulo { get; }
        /// <summary>Cada «¿Ya no está vigente?», en el orden de las ofertas.</summary>
        public IReadOnlyList<Button> Avisos => botones;
        public IReadOnlyList<Oferta> Ofertas { get; }

        public BloqueOfertas(IReadOnlyList<Oferta> ofertas, Func<string, string> textos, Action<Oferta> avisar, bool puedeAvisar)
        {
            Ofertas = ofertas ?? throw new ArgumentNullException(nameof(ofertas));
            avisarAccion = avisar;
            name = "ficha-ofertas";
            AddToClassList("ficha__ofertas");
            Titulo = Nuevo(textos(ClavesTexto.OfertaTitulo), "ficha__ofertas-titulo", "t-label");
            Titulo.name = "ficha-ofertas-titulo";
            Add(Titulo);
            talkBack.Add((Titulo, Titulo.text));
            foreach (var oferta in ofertas)
            {
                var o = oferta;
                var tarjeta = new VisualElement { name = "oferta-" + o.Id }; tarjeta.AddToClassList("oferta"); Add(tarjeta);
                var texto = Nuevo(o.Texto, "oferta__texto", "t-body"); texto.name = "oferta-texto-" + o.Id; tarjeta.Add(texto);
                string anuncio = o.Texto;
                if (o.PrecioCent.HasValue)
                {
                    var precio = Nuevo(Textos.Formatear(textos(ClavesTexto.OfertaPrecio), FormatoPrecio.Euros(o.PrecioCent.Value)), "oferta__precio", "t-title");
                    precio.name = "oferta-precio-" + o.Id; tarjeta.Add(precio);
                    anuncio += ". " + precio.text;
                }
                var hasta = Nuevo(Textos.Formatear(textos(ClavesTexto.OfertaHasta), Fecha(ReglaOferta.UltimoDia(o))), "oferta__hasta", "t-meta");
                hasta.name = "oferta-hasta-" + o.Id; tarjeta.Add(hasta);
                anuncio += ". " + hasta.text;
                // Las tres líneas se leen juntas con TalkBack
                talkBack.Add((tarjeta, anuncio));
                var b = new Button(() => avisar?.Invoke(o)) { name = "oferta-avisar-" + o.Id, text = textos(ClavesTexto.OfertaAvisar) };
                b.AddToClassList("oferta__avisar"); b.AddToClassList("t-meta-fuerte");
                b.userData = o;
                tarjeta.Add(b); botones.Add(b);
                talkBack.Add((b, b.text + ", " + o.Texto));
            }
            PonerPuedeAvisar(puedeAvisar);
        }

        /// <summary>Lo que lee TalkBack, en orden: título, cada oferta (todo junto) y su botón.</summary>
        public IReadOnlyList<(VisualElement elemento, string texto)> TextosTalkBack => talkBack;

        public bool PuedeAvisar { get; private set; }

        /// <summary>Pulsa «¿Ya no está vigente?» de esa oferta (lo que hace TalkBack).</summary>
        public void Avisar(Oferta oferta) { if (PuedeAvisar) avisarAccion?.Invoke(oferta); }

        public void PonerPuedeAvisar(bool valor)
        {
            PuedeAvisar = valor;
            foreach (var b in botones) b.style.display = valor ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>«30/11» (día y mes, como en el resto de la app).</summary>
        public static string Fecha(DateTime dia) => dia.ToString("dd/MM", CultureInfo.InvariantCulture);

        static Label Nuevo(string texto, string clase, string tipo)
        {
            var l = new Label(texto) { pickingMode = PickingMode.Ignore };
            l.AddToClassList(clase); l.AddToClassList(tipo);
            return l;
        }
    }
}
