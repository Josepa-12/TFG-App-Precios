using System.Collections.Generic;
using System.IO;
using PriceMap.UI;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.UIElements;

namespace PriceMap.EditorTools
{
    /// <summary>
    /// Crea (o actualiza) lo que necesita la interfaz y no es código:
    ///  - Localization: ajustes, locale es-ES y la tabla "Textos" con todos los textos de la app (NFR-5);
    ///  - PanelSettings de UI Toolkit: 1 px = 1 dp (tamaño físico constante a 160 dpi) y el tema PriceMap.tss.
    /// Menú: PriceMap ▸ Preparar interfaz. Lo llama también la preparación de la escena.
    /// </summary>
    public static class PrepararInterfaz
    {
        public const string CarpetaLocalizacion = "Assets/Localizacion";
        public const string RutaPanelSettings = "Assets/UI/PanelSettings.asset";
        public const string RutaTema = "Assets/UI/Estilos/PriceMap.tss";
        public const string RutaPantallaMapa = "Assets/UI/PantallaMapa.uxml";
        static readonly LocaleIdentifier Espanol = new LocaleIdentifier("es-ES");

        /// <summary>Textos en castellano (tuteo, frases cortas: EXPERIENCE.md · Voice and Tone).</summary>
        public static readonly Dictionary<string, string> TextosEs = new Dictionary<string, string>
        {
            [ClavesTexto.TemaCambiar] = "Cambiar tema",
            [ClavesTexto.TemaClaro] = "Tema claro",
            [ClavesTexto.TemaOscuro] = "Tema oscuro",
            [ClavesTexto.MapaAcercar] = "Acercar",
            [ClavesTexto.MapaAlejar] = "Alejar",
            [ClavesTexto.MapaAtribucion] = "OpenFreeMap © OpenMapTiles · Datos © colaboradores de OpenStreetMap",
            [ClavesTexto.MarcadorConPrecio] = "{0}, {1}, desde {2}",
            [ClavesTexto.MarcadorSinPrecio] = "{0}, {1}, aún no tiene precio",
            [ClavesTexto.PreciosControl] = "Precios en el mapa",
            [ClavesTexto.PreciosVer] = "Ver precios",
            [ClavesTexto.PreciosTodos] = "Todos los precios",
            [ClavesTexto.PreciosTitulo] = "Mostrar precios en el mapa",
            [ClavesTexto.PreciosOpcionNinguno] = "Ninguno",
            [ClavesTexto.PreciosOpcionTodos] = "Todos",
            [ClavesTexto.PreciosOpcionServicios] = "Servicios locales",
            [ClavesTexto.PreciosOpcionHosteleria] = "Hostelería",
            [ClavesTexto.PreciosOpcionOcio] = "Ocio",
            [ClavesTexto.PreciosAnuncio] = "Precios en el mapa: {0}",
            [ClavesTexto.PoiAnuncio] = "{0}, {1}",
            [ClavesTexto.PoiSanidadPublica] = "centro sanitario público",
            [ClavesTexto.PoiComer] = "restaurante",
            [ClavesTexto.PoiRapida] = "comida rápida",
            [ClavesTexto.PoiCafe] = "cafetería",
            [ClavesTexto.PoiBares] = "bar",
            [ClavesTexto.PoiSuper] = "supermercado",
            [ClavesTexto.PoiTiendas] = "tienda",
            [ClavesTexto.PoiGasolina] = "gasolinera",
            [ClavesTexto.PoiCarga] = "punto de carga",
            [ClavesTexto.PoiParking] = "aparcamiento",
            [ClavesTexto.PoiHoteles] = "alojamiento",
            [ClavesTexto.PoiFarmacia] = "farmacia",
            [ClavesTexto.PoiSalud] = "salud",
            [ClavesTexto.PoiDeporte] = "deporte",
            [ClavesTexto.PoiParques] = "parque",
            [ClavesTexto.PoiCultura] = "cultura",
            [ClavesTexto.PoiBancos] = "banco",
            [ClavesTexto.PoiBelleza] = "peluquería",
            [ClavesTexto.PoiTalleres] = "taller",
            [ClavesTexto.PoiTransporte] = "transporte",
            [ClavesTexto.PoiEducacion] = "centro educativo",
            [ClavesTexto.PoiPublico] = "servicio público",
            [ClavesTexto.PoiCulto] = "lugar de culto",
            [ClavesTexto.UbicacionCentrar] = "Centrar en mi posición",
            [ClavesTexto.UbicacionExplicacion] = "PriceMap usa tu ubicación con la app abierta y durante una ruta, para verte en el mapa y guiarte. No guarda por dónde vas.",
            [ClavesTexto.UbicacionPermitir] = "Permitir",
            [ClavesTexto.UbicacionAhoraNo] = "Ahora no",
            [ClavesTexto.UbicacionNorte] = "Orientar al norte",
            [ClavesTexto.UbicacionBuscando] = "Buscando tu posición",
            [ClavesTexto.UbicacionDesactivada] = "Ubicación desactivada",
            [ClavesTexto.UbicacionAvisoDenegado] = "La ubicación está desactivada. Puedes activarla en Ajustes > Aplicaciones > PriceMap > Permisos.",
            [ClavesTexto.UbicacionAvisoApagada] = "La ubicación del móvil está apagada. Actívala en los ajustes rápidos del móvil.",
            [ClavesTexto.UbicacionAbrirAjustes] = "Abrir Ajustes",
            [ClavesTexto.UbicacionCerrar] = "Cerrar",
            [ClavesTexto.UbicacionAvisoNotificaciones] = "Sin permiso de notificaciones, la navegación se pausa al apagar la pantalla.",
            [ClavesTexto.FichaCerrar] = "Cerrar ficha",
            [ClavesTexto.FichaTipo] = "{0} · {1}",
            [ClavesTexto.PlantillaServicio] = "Servicio local",
            [ClavesTexto.PlantillaHosteleria] = "Hostelería",
            [ClavesTexto.PlantillaOcio] = "Ocio",
            [ClavesTexto.FichaSinPrecio] = "Aún no tiene precio",
            [ClavesTexto.FichaConsultar] = "Consultar",
            [ClavesTexto.FichaPrecioDesde] = "desde {0}",
            [ClavesTexto.FichaPrecioRango] = "{0}–{1} por persona",
            [ClavesTexto.FichaPrecioRangoAbierto] = "más de {0} por persona",
            [ClavesTexto.FichaUnidad] = "/{0}",
            [ClavesTexto.FichaOrigenWeb] = "Publicado en su web · {0}",
            [ClavesTexto.FichaOrigenDeclarado] = "Declarado por el negocio",
            [ClavesTexto.FichaOrigenClientes] = "Según lo que pagaron {0} clientes",
            [ClavesTexto.FrescuraAlDia] = "Al día",
            [ClavesTexto.FrescuraPodria] = "Podría haber cambiado",
            [ClavesTexto.FrescuraAntiguo] = "Antiguo",
            [ClavesTexto.FichaAhora] = "Ahora",
            [ClavesTexto.VarianteHorario] = "De {0} a {1}",
            [ClavesTexto.VarianteDiasSeguidos] = "{0} a {1}",
            [ClavesTexto.VarianteDiasLista] = "{0} y {1}",
            [ClavesTexto.VarianteConBono] = "Con bono",
            [ClavesTexto.DiaLunes] = "lun",
            [ClavesTexto.DiaMartes] = "mar",
            [ClavesTexto.DiaMiercoles] = "mié",
            [ClavesTexto.DiaJueves] = "jue",
            [ClavesTexto.DiaViernes] = "vie",
            [ClavesTexto.DiaSabado] = "sáb",
            [ClavesTexto.DiaDomingo] = "dom",
            [ClavesTexto.FichaAnuncioConcepto] = "{0}, {1}",
            [ClavesTexto.FichaAnuncioUnidad] = "{0} por {1}",
            [ClavesTexto.FichaAnuncioOrigenWeb] = "Publicado en su web el {0}",
            [ClavesTexto.FichaAnuncioFrase] = "{0}. {1}",
            [ClavesTexto.FichaAnuncioVariante] = "{0}, {1}",
            [ClavesTexto.FichaAnuncioVarianteAhora] = "{0}: {1}, {2}",
            [ClavesTexto.BuscadorCampo] = "Buscar en Sanlúcar",
            [ClavesTexto.BuscadorCerca] = "Encuentra cerca",
            [ClavesTexto.BuscadorExpandir] = "Expandir",
            [ClavesTexto.BuscadorContraer] = "Contraer",
            [ClavesTexto.BuscadorComer] = "Restaurantes",
            [ClavesTexto.BuscadorBares] = "Bares",
            [ClavesTexto.BuscadorSuper] = "Supermercados",
            [ClavesTexto.BuscadorFarmacia] = "Farmacias",
            [ClavesTexto.BuscadorGasolina] = "Gasolineras",
            [ClavesTexto.BuscadorDeporte] = "Deporte",
            [ClavesTexto.BuscadorSalud] = "Salud",
            [ClavesTexto.BuscadorCultura] = "Cultura",
            [ClavesTexto.BuscadorSinResultados] = "No hay resultados",
            [ClavesTexto.BuscadorUnResultado] = "1 resultado",
            [ClavesTexto.BuscadorResultados] = "{0} resultados",
            [ClavesTexto.BuscadorBorrar] = "Borrar búsqueda",
            [ClavesTexto.BuscadorDetalle] = "{0} · {1}",
            [ClavesTexto.BuscadorAnuncioResultado] = "{0}, {1}, a {2}",
            [ClavesTexto.BuscadorAnuncioResultadoPrecio] = "{0}, {1}, a {2}, {3}",
            [ClavesTexto.BuscadorDireccion] = "Dirección",
            [ClavesTexto.BuscadorDistanciaA] = "a {0}",
            [ClavesTexto.BuscadorDireccionesSinConexion] = "Las direcciones necesitan conexión",
            [ClavesTexto.BuscadorBuscarDireccion] = "Buscar como dirección",
            [ClavesTexto.BuscadorAnuncioDireccion] = "{0}, {1}, {2}, a {3}",
            [ClavesTexto.BuscadorCercaCategoria] = "{0} cerca",
            [ClavesTexto.BuscadorCercaTitulo] = "Cerca",
            [ClavesTexto.BuscadorCercaDesdeCentro] = "desde el centro del mapa",
            [ClavesTexto.BuscadorCercaVacio] = "No hay {0} cerca",
            [ClavesTexto.CercaNombreComer] = "restaurantes",
            [ClavesTexto.CercaNombreBares] = "bares",
            [ClavesTexto.CercaNombreSuper] = "supermercados",
            [ClavesTexto.CercaNombreFarmacia] = "farmacias",
            [ClavesTexto.CercaNombreGasolina] = "gasolineras",
            [ClavesTexto.CercaNombreDeporte] = "sitios de deporte",
            [ClavesTexto.CercaNombreSalud] = "sitios de salud",
            [ClavesTexto.CercaNombreCultura] = "sitios de cultura",
            [ClavesTexto.BuscadorQuitarCategoria] = "Quitar categoría",
            [ClavesTexto.PildoraQuitarCategoria] = "Quitar categoría {0}",
            [ClavesTexto.BuscadorCercaJuntar] = "{0}, {1}",
            [ClavesTexto.PuntoTipo] = "Punto en el mapa",
            [ClavesTexto.PuntoCoordenadas] = "{0}, {1}",
            [ClavesTexto.PuntoCalleNumero] = "{0}, {1}",
            [ClavesTexto.PuntoBuscando] = "Buscando la dirección…",
            [ClavesTexto.PuntoAnuncio] = "{0}, {1}",
            [ClavesTexto.BuscadorIrAPunto] = "Ir a este punto",
            [ClavesTexto.BuscadorAnuncioPunto] = "{0}, {1}",
            [ClavesTexto.BuscadorComprobandoEnlace] = "Comprobando el enlace…",
            [ClavesTexto.BuscadorEnlaceNoReconocido] = "No reconozco esta ubicación. Prueba a copiar el enlace completo.",
            [ClavesTexto.FichaModoCoche] = "Coche",
            [ClavesTexto.FichaModoPie] = "A pie",
            [ClavesTexto.FichaIr] = "Ir",
            [ClavesTexto.FichaIrA] = "Ir a {0}",
            [ClavesTexto.FichaIrPunto] = "Ir a este punto",
            [ClavesTexto.FichaMinutos] = "{0} min",
            [ClavesTexto.FichaCalculando] = "…",
            [ClavesTexto.FichaSinTiempo] = "—",
            [ClavesTexto.FichaAnuncioMinutos] = "{0}, {1} minutos",
            [ClavesTexto.FichaAnuncioMinuto] = "{0}, 1 minuto",
            [ClavesTexto.FichaAnuncioSinTiempo] = "{0}, sin tiempo",
            [ClavesTexto.FichaAnuncioCalculando] = "{0}, calculando el tiempo",
            [ClavesTexto.FichaModoElegido] = "{0}, seleccionado",
            [ClavesTexto.RutaCalculando] = "Calculando la ruta…",
            [ClavesTexto.RutaFallo] = "No se ha podido calcular la ruta",
            [ClavesTexto.RutaA] = "Ruta a {0}",
            [ClavesTexto.RutaDespues] = "{0}. Después, {1}",
            [ClavesTexto.RutaLlegada] = "Llegada",
            [ClavesTexto.RutaMin] = "min",
            [ClavesTexto.RutaAnuncio] = "Llegada {0}, {1} minutos, {2}",
            [ClavesTexto.RutaAnuncioMinuto] = "Llegada {0}, 1 minuto, {1}",
            [ClavesTexto.RutaAnuncioCalculando] = "Calculando la hora de llegada",
            [ClavesTexto.RutaQuitar] = "Quitar ruta",
            [ClavesTexto.RutaAproximada] = "Ruta aproximada por las calles guardadas",
            [ClavesTexto.RutaValorAprox] = "≈ {0}",
            [ClavesTexto.RutaAnuncioAprox] = "Ruta aproximada. Llegada hacia las {0}, unos {1} minutos, unos {2}",
            [ClavesTexto.RutaAnuncioAproxMinuto] = "Ruta aproximada. Llegada hacia las {0}, alrededor de 1 minuto, unos {1}",
            [ClavesTexto.FichaMinutosAprox] = "≈ {0} min",
            [ClavesTexto.FichaAnuncioMinutosAprox] = "{0}, unos {1} minutos",
            [ClavesTexto.FichaAnuncioMinutoAprox] = "{0}, alrededor de 1 minuto",
            [ClavesTexto.ToastRutaAproximada] = "Sin conexión: ruta aproximada",
            [ClavesTexto.ToastSinCalles] = "Sin conexión: no hay calles guardadas para esta ruta",
            [ClavesTexto.RutaEn] = "En {0}",
            [ClavesTexto.RutaQuedan] = "Quedan {0}",
            [ClavesTexto.RutaAnuncioManiobra] = "{0}, {1}",
            [ClavesTexto.ToastRecalculoFallo] = "No se ha podido recalcular la ruta",
            [ClavesTexto.NotificacionNavegando] = "Navegando a {0} · {1} min",
            [ClavesTexto.UbicacionRecentrar] = "Volver a centrar",
            [ClavesTexto.UbicacionSiguiendo] = "Siguiendo tu posición",
            [ClavesTexto.SenalBuscando] = "Buscando señal GPS",
            [ClavesTexto.SenalRecuperada] = "Señal GPS recuperada",
            [ClavesTexto.VozBoton] = "Indicaciones por voz",
            [ClavesTexto.VozTodo] = "Todas las indicaciones",
            [ClavesTexto.VozImportante] = "Solo las importantes",
            [ClavesTexto.VozNada] = "Sin voz",
            [ClavesTexto.VozValorTodo] = "todas",
            [ClavesTexto.VozValorImportante] = "solo las importantes",
            [ClavesTexto.VozValorNada] = "sin voz",
            [ClavesTexto.RutaFinalizar] = "Finalizar ruta",
            [ClavesTexto.RutaDesplegar] = "Desplegar",
            [ClavesTexto.RutaPlegar] = "Plegar",
            [ClavesTexto.RutaEnCoche] = "en coche",
            [ClavesTexto.RutaAPie] = "a pie",
            [ClavesTexto.RutaDestinoDetalle] = "{0} · {1}",
            [ClavesTexto.RutaAnuncioDestino] = "Destino: {0}, {1}",
            [ClavesTexto.ComoLlegarTitulo] = "Cómo llegar",
            [ClavesTexto.ComoLlegarA] = "a {0}",
            [ClavesTexto.ComoLlegarCerrar] = "Cerrar",
            [ClavesTexto.ComoLlegarCalculando] = "Calculando…",
            [ClavesTexto.ComoLlegarDetalle] = "Llegada {0} · {1}",
            [ClavesTexto.ComoLlegarMasRapida] = "{0} · Más rápida",
            [ClavesTexto.ComoLlegarIniciar] = "Iniciar",
            [ClavesTexto.ComoLlegarAnuncio] = "{0} minutos, llegada {1}, {2}",
            [ClavesTexto.ComoLlegarAnuncioMinuto] = "1 minuto, llegada {0}, {1}",
            [ClavesTexto.ComoLlegarAnuncioAprox] = "Ruta aproximada, unos {0} minutos, llegada hacia las {1}, unos {2}",
            [ClavesTexto.ComoLlegarAnuncioAproxMinuto] = "Ruta aproximada, alrededor de 1 minuto, llegada hacia las {0}, unos {1}",
            [ClavesTexto.ComoLlegarAnuncioRapida] = "{0}, más rápida",
            [ClavesTexto.ComoLlegarElegida] = "{0}, seleccionada",
            [ClavesTexto.LlegadaTitulo] = "Has llegado",
            [ClavesTexto.LlegadaA] = "Has llegado a {0}",
            [ClavesTexto.LlegadaCierre] = "La ruta se cerrará en 1 minuto",
            [ClavesTexto.LlegadaAnuncio] = "Has llegado a {0}. La ruta se cerrará en un minuto.",
            [ClavesTexto.BienvenidaTituloPrecios] = "Precios reales de Sanlúcar, en el mapa",
            [ClavesTexto.BienvenidaMira] = "Mira cuánto cuesta antes de ir: fisios, restaurantes, pistas…",
            [ClavesTexto.BienvenidaNegocios] = "Los negocios publican su precio y los clientes lo confirman.",
            [ClavesTexto.BienvenidaGuia] = "Te lleva hasta la puerta, en coche o a pie.",
            [ClavesTexto.BienvenidaSiguiente] = "Siguiente",
            [ClavesTexto.BienvenidaTituloPrivacidad] = "Tu privacidad",
            [ClavesTexto.BienvenidaPrivacidadUbicacion] = "Usamos tu ubicación con la app abierta y durante una ruta, también con la pantalla apagada. Al acabar la ruta, se para.",
            [ClavesTexto.BienvenidaPrivacidadEnvios] = "Para buscar y calcular rutas se envían el texto y los puntos a servicios de mapas. No guardamos por dónde vas.",
            [ClavesTexto.BienvenidaPrivacidadAportes] = "Los precios que aportes serán anónimos.",
            [ClavesTexto.BienvenidaPrivacidadCuenta] = "La cuenta es opcional.",
            [ClavesTexto.BienvenidaLeerAviso] = "Leer el aviso completo",
            [ClavesTexto.BienvenidaTituloPermisos] = "Tú decides",
            [ClavesTexto.BienvenidaUbicacion] = "Ubicación",
            [ClavesTexto.BienvenidaUbicacionPara] = "Para verte en el mapa y guiarte.",
            [ClavesTexto.BienvenidaNotificaciones] = "Notificaciones",
            [ClavesTexto.BienvenidaNotificacionesPara] = "Para que la ruta siga con la pantalla apagada.",
            [ClavesTexto.BienvenidaPermitido] = "Permitido",
            [ClavesTexto.BienvenidaDespues] = "Puedes activarlo después en Ajustes.",
            [ClavesTexto.BienvenidaCambiar] = "Puedes cambiarlo después en los Ajustes del móvil.",
            [ClavesTexto.BienvenidaEmpezar] = "Empezar",
            [ClavesTexto.BienvenidaAtras] = "Atrás",
            [ClavesTexto.BienvenidaPasoDe] = "Paso {0} de {1}",
            [ClavesTexto.BienvenidaAnuncioPermiso] = "{0}, {1}",
            [ClavesTexto.AvisoTitulo] = "Aviso de privacidad",
            [ClavesTexto.AvisoDatosTitulo] = "Qué datos usa PriceMap",
            [ClavesTexto.AvisoDatos] = "Tu ubicación, para verte en el mapa y guiarte. Solo con la app abierta y mientras dura una ruta.",
            [ClavesTexto.AvisoSaleTitulo] = "Qué sale del móvil",
            [ClavesTexto.AvisoSale] = "El texto que buscas y los puntos que marcas en el mapa van a Photon; los de una ruta, con tu posición exacta, a Valhalla u OSRM. El mapa se descarga de OpenFreeMap. Al buscar, tu posición va redondeada a unos 100 m. Si pegas un enlace corto de Google Maps, se consulta a Google.",
            [ClavesTexto.AvisoGuardaTitulo] = "Qué se guarda",
            [ClavesTexto.AvisoGuarda] = "En el móvil: tus ajustes y el mapa ya visto. Ni búsquedas ni recorridos. Si creas una cuenta, Google (Firebase) guarda tu correo, tus favoritos y tus ajustes y, según cómo entres, tu nombre y tu foto o tu contraseña cifrada.",
            [ClavesTexto.AvisoResponsableTitulo] = "Quién es el responsable",
            [ClavesTexto.AvisoResponsable] = "Jose Antonio Segovia Sarmiento, autor de este Trabajo de Fin de Grado.",
            [ClavesTexto.AvisoCorreo] = "jcoete37@gmail.com",
            // Entrar en la cuenta (historia 3.3)
            [ClavesTexto.CuentaTitulo] = "Entra en PriceMap",
            [ClavesTexto.CuentaTituloCompleta] = "Crea tu cuenta",
            [ClavesTexto.CuentaPara] = "Para guardar tus favoritos y no perder nada si cambias de móvil.",
            [ClavesTexto.CuentaGoogle] = "Continuar con Google",
            [ClavesTexto.CuentaEntrando] = "Entrando…",
            [ClavesTexto.CuentaReintentar] = "Reintentar",
            [ClavesTexto.CuentaErrorConexion] = "Necesitas conexión para entrar.",
            [ClavesTexto.CuentaErrorServidor] = "Ahora no se puede iniciar sesión en este móvil. Puedes seguir sin cuenta.",
            [ClavesTexto.CuentaError] = "No se pudo iniciar sesión. Inténtalo de nuevo.",
            [ClavesTexto.CuentaHola] = "Hola, {0}",
            [ClavesTexto.CuentaAvatar] = "Tu cuenta",
            [ClavesTexto.CuentaSinSesion] = "Sin sesión",
            // Con correo (parte 2)
            [ClavesTexto.CuentaConCorreo] = "Con correo",
            [ClavesTexto.CuentaCorreo] = "Correo",
            [ClavesTexto.CuentaContrasena] = "Contraseña",
            [ClavesTexto.CuentaContrasenaAyuda] = "8 caracteres como mínimo.",
            [ClavesTexto.CuentaVer] = "Ver",
            [ClavesTexto.CuentaOcultar] = "Ocultar",
            [ClavesTexto.CuentaVerLector] = "Ver la contraseña",
            [ClavesTexto.CuentaOcultarLector] = "Ocultar la contraseña",
            [ClavesTexto.CuentaCrear] = "Crear cuenta",
            [ClavesTexto.CuentaCreando] = "Creando la cuenta…",
            [ClavesTexto.CuentaYaTengo] = "Ya tengo cuenta",
            [ClavesTexto.CuentaEntrar] = "Entrar",
            [ClavesTexto.CuentaOlvidada] = "He olvidado la contraseña",
            [ClavesTexto.CuentaNuevaContrasena] = "Nueva contraseña",
            [ClavesTexto.CuentaOlvidadaPara] = "Te enviaremos un enlace para poner otra contraseña.",
            [ClavesTexto.CuentaEnviar] = "Enviar enlace",
            [ClavesTexto.CuentaEnviando] = "Enviando…",
            [ClavesTexto.CuentaEnviarOtro] = "Enviar otro",
            [ClavesTexto.CuentaEnviado] = "Si hay una cuenta con ese correo, te llegará un enlace para poner otra contraseña. Mira también en spam.",
            [ClavesTexto.CuentaVolverEntrar] = "Volver a entrar",
            [ClavesTexto.CuentaErrorCorreo] = "Escribe un correo válido, como ana@example.com.",
            [ClavesTexto.CuentaErrorCorreoUsado] = "Ya hay una cuenta con ese correo. Entra o, si la creaste con Google, usa Google.",
            [ClavesTexto.CuentaErrorContrasena] = "La contraseña debe tener 8 caracteres como mínimo.",
            [ClavesTexto.CuentaErrorNoCoinciden] = "El correo o la contraseña no coinciden.",
            [ClavesTexto.CuentaErrorIntentos] = "Demasiados intentos. Espera un rato.",
            [ClavesTexto.CuentaErrorContrasenaVacia] = "Escribe la contraseña.",
            [ClavesTexto.CuentaErrorCrear] = "No se pudo crear la cuenta. Inténtalo de nuevo.",
            [ClavesTexto.CuentaErrorEnviar] = "No se pudo enviar el correo. Inténtalo de nuevo.",
            [ClavesTexto.CuentaErrorServidorCorreo] = "Ahora no se pueden usar las cuentas en este móvil. Puedes seguir sin cuenta.",
            // Tipo de cuenta (historia 3.4, parte 2)
            [ClavesTexto.TipoCuentaTitulo] = "¿Cómo vas a usar PriceMap?",
            [ClavesTexto.TipoCuentaPara] = "Elige el tipo de cuenta.",
            [ClavesTexto.TipoCuentaCliente] = "Cliente",
            [ClavesTexto.TipoCuentaClientePara] = "Descubre precios y gana monedas aportando.",
            [ClavesTexto.TipoCuentaNegocio] = "Negocio",
            [ClavesTexto.TipoCuentaNegocioPara] = "Gestiona los precios de tu local.",
            [ClavesTexto.TipoCuentaAviso] = "No podrás cambiarlo después.",
            [ClavesTexto.TipoCuentaContinuar] = "Continuar",
            [ClavesTexto.TipoCuentaInactivo] = "No disponible hasta que elijas un tipo",
            [ClavesTexto.TipoCuentaOpcion] = "{0}. {1}",
            [ClavesTexto.TipoCuentaMarcada] = "{0}, seleccionado",
            [ClavesTexto.PerfilTitulo] = "Perfil",
            [ClavesTexto.PerfilInvitacion] = "Entra para guardar tu progreso",
            [ClavesTexto.PerfilInvitacionPara] = "Sin cuenta puedes usar el mapa, las fichas y la navegación. Con ella guardas favoritos y aportas precios.",
            [ClavesTexto.PerfilEntrar] = "Entrar o crear cuenta",
            [ClavesTexto.PerfilCliente] = "Cuenta de cliente",
            [ClavesTexto.PerfilNegocio] = "Cuenta de negocio",
            [ClavesTexto.PerfilSeccionCuenta] = "Cuenta",
            [ClavesTexto.PerfilCerrarSesion] = "Cerrar sesión",
            [ClavesTexto.PerfilBorrarCuenta] = "Borrar cuenta",
            [ClavesTexto.PerfilCancelar] = "Cancelar",
            [ClavesTexto.PerfilCerrarTitulo] = "¿Cerrar sesión?",
            [ClavesTexto.PerfilCerrarPara] = "Seguirás usando el mapa sin cuenta. Tus favoritos y tu progreso siguen guardados en tu cuenta para cuando vuelvas a entrar.",
            [ClavesTexto.PerfilSesionCerrada] = "Has cerrado la sesión",
            [ClavesTexto.PerfilBorrarTitulo] = "Borrar tu cuenta",
            [ClavesTexto.PerfilSeBorra] = "Se borra",
            [ClavesTexto.PerfilSeBorraPara] = "Tu cuenta, tu tipo de cuenta, tu progreso (monedas y nivel), tus favoritos y los ajustes guardados en la nube.",
            [ClavesTexto.PerfilNoSeBorra] = "No se borra",
            [ClavesTexto.PerfilNoSeBorraPara] = "Los precios que has aportado: son anónimos y nadie puede saber que fueron tuyos.",
            [ClavesTexto.PerfilBorrarContinuar] = "Continuar",
            [ClavesTexto.PerfilConfirmarTitulo] = "¿Seguro que quieres borrarla?",
            [ClavesTexto.PerfilConfirmarParaGoogle] = "No se puede deshacer. Por seguridad, confírmalo eligiendo tu cuenta de Google.",
            [ClavesTexto.PerfilConfirmarParaCorreo] = "No se puede deshacer. Por seguridad, confírmalo con tu contraseña.",
            [ClavesTexto.PerfilBorrarBoton] = "Borrar mi cuenta",
            [ClavesTexto.PerfilBorrando] = "Borrando…",
            [ClavesTexto.PerfilCuentaBorrada] = "Tu cuenta se ha borrado",
            [ClavesTexto.PerfilErrorConexion] = "Necesitas conexión para borrar la cuenta.",
            [ClavesTexto.PerfilErrorContrasena] = "La contraseña no es correcta.",
            [ClavesTexto.PerfilErrorOtraCuenta] = "Esa no es la cuenta con la que has entrado. Elige la tuya.",
            [ClavesTexto.PerfilError] = "No se pudo borrar la cuenta. Inténtalo de nuevo.",
            // Ajustes de la app (historia 3.5, parte 2)
            [ClavesTexto.PerfilSeccionApp] = "Aplicación",
            [ClavesTexto.AjustesFila] = "Ajustes de la app",
            [ClavesTexto.AjustesTitulo] = "Ajustes",
            [ClavesTexto.AjustesApariencia] = "Apariencia",
            [ClavesTexto.AjustesTema] = "Tema",
            [ClavesTexto.AjustesSistema] = "Sistema",
            [ClavesTexto.AjustesClaro] = "Claro",
            [ClavesTexto.AjustesOscuro] = "Oscuro",
            [ClavesTexto.AjustesNavegacion] = "Navegación y voz",
            [ClavesTexto.AjustesIrPorDefecto] = "Ir por defecto",
            [ClavesTexto.AjustesVoz] = "Indicaciones por voz",
            [ClavesTexto.AjustesVozTodo] = "Todo",
            [ClavesTexto.AjustesVozImportante] = "Lo importante",
            [ClavesTexto.AjustesVozNada] = "Nada",
            [ClavesTexto.AjustesNotificaciones] = "Notificaciones",
            [ClavesTexto.AjustesNotificacionesSi] = "Permitidas",
            [ClavesTexto.AjustesNotificacionesNo] = "No permitidas",
            [ClavesTexto.AjustesNotificacionesPara] = "Solo se usan para la ruta en curso.",
            [ClavesTexto.AjustesActivar] = "Activar",
            [ClavesTexto.AjustesActivarNotificaciones] = "Activar las notificaciones",
            [ClavesTexto.AjustesActivarUbicacion] = "Activar la ubicación",
            [ClavesTexto.AjustesPrivacidad] = "Privacidad y ubicación",
            [ClavesTexto.AjustesUbicacionSi] = "Ubicación permitida",
            [ClavesTexto.AjustesUbicacionNo] = "Ubicación no permitida",
            [ClavesTexto.AjustesUbicacionApagada] = "Ubicación del móvil apagada",
            [ClavesTexto.AjustesAccesibilidad] = "Accesibilidad",
            [ClavesTexto.AjustesReducir] = "Reducir animaciones",
            [ClavesTexto.AjustesSi] = "Sí",
            [ClavesTexto.AjustesNo] = "No",
            [ClavesTexto.AjustesReducirPara] = "Quita el movimiento de las hojas y de la cámara.",
            [ClavesTexto.AjustesIdioma] = "Idioma",
            [ClavesTexto.AjustesEspanol] = "Español",
            [ClavesTexto.AjustesMasIdiomas] = "Más idiomas próximamente",
            [ClavesTexto.AjustesAyuda] = "Ayuda",
            [ClavesTexto.AjustesVersion] = "Versión {0}",
            [ClavesTexto.AjustesContacto] = "Contacto",
            [ClavesTexto.FavoritosTitulo] = "Favoritos",
            [ClavesTexto.FavoritosNombreCampo] = "Nombre del favorito, campo de texto",
            [ClavesTexto.FavoritosNombreGuardar] = "Guardar",
            [ClavesTexto.FavoritosNombreCancelar] = "Cancelar",
            [ClavesTexto.FavoritosNombreContador] = "{0}/40",
            [ClavesTexto.FavoritosGuardar] = "Guardar en favoritos",
            [ClavesTexto.FavoritosQuitar] = "Quitar de favoritos",
            [ClavesTexto.FavoritosQuitado] = "Quitado de favoritos",
            [ClavesTexto.FavoritosDeshacer] = "Deshacer",
            [ClavesTexto.FavoritosTodos] = "Ver todos ({0})",
            [ClavesTexto.FavoritosMenos] = "Ver menos",
            [ClavesTexto.FavoritosError] = "No se han podido actualizar tus favoritos. Inténtalo de nuevo.",
            [ClavesTexto.PreguntasTitulo] = "Preguntas pendientes",
            [ClavesTexto.PreguntasSubtitulo] = "Elige un sitio para contarnos cuánto pagaste.",
            [ClavesTexto.PreguntasCaducan] = "Las preguntas caducan 24 horas después de la visita.",
            [ClavesTexto.PreguntasAnuncio] = "Preguntas pendientes, {0}",
            [ClavesTexto.PreguntasNinguna] = "Sin preguntas pendientes, desactivado",
            [ClavesTexto.PreguntasCerrar] = "Cerrar preguntas pendientes",
            [ClavesTexto.PreguntasHoy] = "Hoy, {0}",
            [ClavesTexto.PreguntasAyer] = "Ayer, {0}",
            [ClavesTexto.PreguntaHoy] = "hoy, {0}",
            [ClavesTexto.PreguntaAyer] = "ayer, {0}",
            [ClavesTexto.PreguntaVisita] = "Visita de {0}",
            [ClavesTexto.PreguntaMasTarde] = "Más tarde",
            [ClavesTexto.PreguntaNotificacionTitulo] = "¿Qué tal en {0}?",
            [ClavesTexto.PreguntaNotificacionTexto] = "Cuéntanos cuánto pagaste y gana monedas.",
        };

        [MenuItem("PriceMap/Preparar interfaz")]
        public static void Asegurar()
        {
            AsegurarTextos();
            AsegurarPanelSettings();
            AssetDatabase.SaveAssets();
        }

        static void AsegurarTextos()
        {
            Directory.CreateDirectory(CarpetaLocalizacion);

            var ajustes = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (ajustes == null)
            {
                ajustes = ScriptableObject.CreateInstance<LocalizationSettings>();
                AssetDatabase.CreateAsset(ajustes, CarpetaLocalizacion + "/LocalizationSettings.asset");
                LocalizationEditorSettings.ActiveLocalizationSettings = ajustes;
            }

            var locale = LocalizationEditorSettings.GetLocale(Espanol);
            if (locale == null)
            {
                locale = Locale.CreateLocale(Espanol);
                AssetDatabase.CreateAsset(locale, CarpetaLocalizacion + "/Espanol (es-ES).asset");
                LocalizationEditorSettings.AddLocale(locale);
            }

            // Arranca siempre en es-ES (única locale de la v1)
            var selectores = ajustes.GetStartupLocaleSelectors();
            var especifico = selectores.Find(s => s is SpecificLocaleSelector) as SpecificLocaleSelector;
            if (especifico == null) selectores.Insert(0, new SpecificLocaleSelector { LocaleId = Espanol });
            else especifico.LocaleId = Espanol;
            EditorUtility.SetDirty(ajustes);

            var coleccion = LocalizationEditorSettings.GetStringTableCollection(ClavesTexto.Tabla)
                            ?? LocalizationEditorSettings.CreateStringTableCollection(ClavesTexto.Tabla, CarpetaLocalizacion);
            var tabla = coleccion.GetTable(Espanol) as StringTable ?? coleccion.AddNewTable(Espanol) as StringTable;
            foreach (var par in TextosEs)
            {
                var entrada = tabla.GetEntry(par.Key) ?? tabla.AddEntry(par.Key, par.Value);
                entrada.Value = par.Value;
            }
            EditorUtility.SetDirty(tabla);
            EditorUtility.SetDirty(tabla.SharedData);
        }

        static void AsegurarPanelSettings()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(RutaPanelSettings);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, RutaPanelSettings);
            }
            panel.scaleMode = PanelScaleMode.ConstantPhysicalSize; // 1 px del panel = 1 dp
            panel.referenceDpi = 160f;
            panel.fallbackDpi = 160f;
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(RutaTema);
            panel.clearColor = false; // el mapa se ve detrás
            EditorUtility.SetDirty(panel);
        }
    }
}
