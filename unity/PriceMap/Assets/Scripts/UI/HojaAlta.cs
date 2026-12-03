using System;
using System.Collections.Generic;
using System.Linq;
using PriceMap.Aplicacion;
using PriceMap.Dominio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PriceMap.UI
{
    /// <summary>Formulario único de alta. Ocultarlo para elegir en el mapa conserva los campos.</summary>
    public sealed class HojaAlta : VisualElement
    {
        public Label Titulo { get; }
        public Label Contador { get; }
        public Label EstadoUbicacion { get; }
        public Label ErrorEnvio { get; }
        public TextField Nombre { get; }
        public TextField Direccion { get; }
        public TextField Correo { get; }
        public TextField Busqueda { get; }
        public ScrollView Lista { get; }
        public Button Principal { get; }
        public Button Cerrar { get; }
        public VisualElement Resultados { get; }
        public string Tipo { get; private set; }
        public Coordenada? Posicion { get; private set; }
        public bool Ocupada { get; private set; }
        public event Action Cambiado;
        public event Action<string> Buscar;
        public readonly Dictionary<ErrorAlta, Label> Errores = new Dictionary<ErrorAlta, Label>();
        readonly Dictionary<Button, Action> acciones = new Dictionary<Button, Action>();
        readonly Dictionary<string, Button> tipos = new Dictionary<string, Button>();
        readonly Action crear;
        readonly VisualElement campos;

        public HojaAlta(Action cerrar, Action crear, Action posicion, Action mapa)
        {
            this.crear = crear;
            name = "hoja-alta"; AddToClassList("preguntas-velo");
            RegisterCallback<ClickEvent>(e => { if (e.target == this && !Ocupada) cerrar(); });
            var hoja = new VisualElement(); hoja.AddToClassList("preguntas-hoja"); hoja.AddToClassList("alta-hoja"); Add(hoja);
            var cabecera = new VisualElement(); cabecera.AddToClassList("preguntas-cabecera"); hoja.Add(cabecera);
            Titulo = Texto(ClavesTexto.AltaTitulo, "t-title"); cabecera.Add(Titulo);
            Cerrar = Boton(ClavesTexto.AltaCerrar, cerrar); Cerrar.AddToClassList("alta-cerrar"); cabecera.Add(Cerrar);
            Lista = new ScrollView(); Lista.AddToClassList("preguntas-lista"); hoja.Add(Lista);
            campos = new VisualElement(); Lista.Add(campos);
            campos.Add(Texto(ClavesTexto.AltaDetalle));
            Nombre = Campo(ClavesTexto.AltaNombre, ReglaAlta.NombreMaximo);
            Contador = new Label(Textos.T(ClavesTexto.AltaContador, 0)); Contador.AddToClassList("t-meta"); campos.Add(Contador);
            Nombre.RegisterValueChangedCallback(_ => Contador.text = Textos.T(ClavesTexto.AltaContador, Nombre.value.Length));
            Error(ErrorAlta.NombreCorto); Error(ErrorAlta.NombreLargo);
            campos.Add(Texto(ClavesTexto.AltaTipo));
            Grupo(Plantilla.Hosteleria, ClavesTexto.AltaHosteleria, campos);
            var otros = new VisualElement(); otros.style.display = DisplayStyle.None;
            campos.Add(Boton(ClavesTexto.AltaOtrosTipos, () => { otros.style.display = otros.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None; Cambiado?.Invoke(); }));
            campos.Add(otros); Grupo(Plantilla.ServicioLocal, ClavesTexto.AltaServicio, otros); Grupo(Plantilla.Ocio, ClavesTexto.AltaOcio, otros);
            Error(ErrorAlta.TipoNoValido);
            campos.Add(Texto(ClavesTexto.AltaUbicacion));
            campos.Add(Boton(ClavesTexto.AltaPosicion, posicion));
            campos.Add(Boton(ClavesTexto.AltaBuscar, () => { Busqueda.style.display = DisplayStyle.Flex; Busqueda.Focus(); Cambiado?.Invoke(); }));
            campos.Add(Boton(ClavesTexto.AltaMapa, mapa));
            Busqueda = Campo(ClavesTexto.AltaBuscar, 200); Busqueda.style.display = DisplayStyle.None;
            Busqueda.RegisterValueChangedCallback(e => Buscar?.Invoke(e.newValue));
            Resultados = new VisualElement(); campos.Add(Resultados);
            EstadoUbicacion = Texto(ClavesTexto.AltaSinUbicacion, "t-meta"); campos.Add(EstadoUbicacion);
            Error(ErrorAlta.FueraDeZona);
            Direccion = Campo(ClavesTexto.AltaDireccion, ReglaAlta.DireccionMaxima); Error(ErrorAlta.DireccionLarga);
            Correo = Campo(ClavesTexto.AltaCorreo, ReglaAlta.CorreoMaximo); Correo.keyboardType = TouchScreenKeyboardType.EmailAddress;
            Error(ErrorAlta.CorreoNoValido);
            ErrorEnvio = new Label(); ErrorEnvio.AddToClassList("negocio-error"); ErrorEnvio.AddToClassList("t-body"); Lista.Add(ErrorEnvio);
            Principal = Boton(ClavesTexto.AltaCrear, PulsarCrear, true); Lista.Add(Principal);
            RegisterCallback<DetachFromPanelEvent>(_ => TecladoAndroid.PasarToques(false));
        }
        static Label Texto(string clave, string clase = "t-body") => HojaPregunta.Texto(Textos.T(clave), clase);
        TextField Campo(string clave, int maximo)
        {
            var c = new TextField(Textos.T(clave)) { maxLength = maximo };
            c.AddToClassList("negocio-correo"); c.AddToClassList("t-body"); campos.Add(c);
            c.RegisterCallback<FocusInEvent>(_ => { TecladoAndroid.PasarToques(true); if (panel != null) Lista.ScrollTo(c); });
            c.RegisterCallback<FocusOutEvent>(_ => TecladoAndroid.PasarToques(false));
            return c;
        }
        public Button Boton(string clave, Action accion, bool principal = false)
        {
            var b = new Button(() => { if (!Ocupada) accion(); }) { text = Textos.T(clave) };
            b.AddToClassList("pregunta-boton"); b.AddToClassList(principal ? "pregunta-principal" : "pregunta-secundario"); b.AddToClassList("t-label");
            acciones[b] = accion; return b;
        }
        void Grupo(Plantilla plantilla, string clave, VisualElement padre)
        {
            padre.Add(Texto(clave, "t-meta"));
            var fila = new VisualElement(); fila.AddToClassList("alta-tipos"); padre.Add(fila);
            foreach (string tipo in ReglaAlta.Tipos(plantilla))
            {
                var b = Boton(ClaveTipo(tipo), () => ElegirTipo(tipo));
                b.AddToClassList("alta-tipo"); tipos[tipo] = b; fila.Add(b);
            }
        }
        public static string ClaveTipo(string tipo) => ClavesTexto.TiposAlta[tipo];
        public void ElegirTipo(string tipo)
        {
            Tipo = tipo;
            foreach (var par in tipos) par.Value.EnableInClassList("alta-tipo--elegido", par.Key == tipo);
            Cambiado?.Invoke();
        }
        void Error(ErrorAlta error)
        {
            var l = new Label(); l.AddToClassList("negocio-error"); l.AddToClassList("t-meta"); l.style.display = DisplayStyle.None;
            Errores[error] = l; campos.Add(l);
        }
        public void PonerPosicion(Coordenada posicion)
        {
            Posicion = posicion;
            EstadoUbicacion.text = Textos.T(ClavesTexto.AltaFijada, posicion.Latitud.ToString("F5"), posicion.Longitud.ToString("F5"));
            Cambiado?.Invoke();
        }
        public bool Validar()
        {
            var errores = ReglaAlta.Validar(Nombre.value, Tipo, Posicion ?? default, Direccion.value, Correo.value);
            MostrarErrores(errores); return errores.Count == 0 && Posicion.HasValue;
        }
        public void MostrarErrores(IReadOnlyList<ErrorAlta> errores)
        {
            foreach (var par in Errores)
            {
                bool mostrar = errores.Contains(par.Key);
                par.Value.text = mostrar ? Textos.T(ClaveError(par.Key)) : "";
                par.Value.style.display = mostrar ? DisplayStyle.Flex : DisplayStyle.None;
            }
            Cambiado?.Invoke();
        }
        string ClaveError(ErrorAlta error)
        {
            switch (error)
            {
                case ErrorAlta.NombreCorto: return ClavesTexto.AltaNombreCorto;
                case ErrorAlta.NombreLargo: return ClavesTexto.AltaNombreLargo;
                case ErrorAlta.TipoNoValido: return ClavesTexto.AltaTipoNoValido;
                case ErrorAlta.FueraDeZona: return Posicion.HasValue ? ClavesTexto.AltaFueraDeZona : ClavesTexto.AltaSinUbicacion;
                case ErrorAlta.DireccionLarga: return ClavesTexto.AltaDireccionLarga;
                default: return ClavesTexto.AltaCorreoNoValido;
            }
        }
        public void LimpiarEnvio()
        {
            ErrorEnvio.text = ""; Principal.text = Textos.T(ClavesTexto.AltaCrear);
        }
        public void Fallar(bool tope = false)
        {
            ErrorEnvio.text = Textos.T(tope ? ClavesTexto.AltaTope : ClavesTexto.AltaError);
            Principal.text = Textos.T(ClavesTexto.AltaReintentar); Cambiado?.Invoke();
        }
        public void PonerOcupada(bool valor) { Ocupada = valor; campos.SetEnabled(!valor); Principal.SetEnabled(!valor); }
        public void PulsarCrear() { if (!Ocupada) crear(); }
        public void MostrarResultados(Resultado<IReadOnlyList<ResultadoBusqueda>> resultado, Action<ResultadoBusqueda> elegir)
        {
            foreach (var b in Resultados.Query<Button>().ToList()) acciones.Remove(b);
            Resultados.Clear();
            if (!resultado.Ok || resultado.Valor.Count == 0) Resultados.Add(Texto(resultado.Ok ? ClavesTexto.AltaSinResultados : ClavesTexto.AltaErrorBusqueda));
            else foreach (var r in resultado.Valor)
            {
                var b = Boton(ClavesTexto.AltaDireccion, () => elegir(r)); b.text = r.Direccion?.ToString() ?? r.Nombre; Resultados.Add(b);
            }
            Cambiado?.Invoke();
        }
        public Action Accion(Button boton) => () => { if (boton.enabledInHierarchy && !Ocupada && acciones.TryGetValue(boton, out var a)) a(); };
    }
}
