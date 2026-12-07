- source_spec: `_bmad-output/implementation-artifacts/spec-1-2b-gestos-y-teselas-alrededor-de-la-vista.md`
  summary: Sacar la entrada de `CamaraMapa` de `Input` estático a algo simulable en EditMode y probar: el paso que aplica el gesto (`Tactil`: signo de la inclinación, sin zoom ni giro al inclinar) y las ramas de `ToqueTactil`/`ToqueRaton` (empezar sobre la interfaz cancela, segundo dedo anula, solo dedos en el móvil).
  evidence: Revisiones 1.2b y 1.8 (parte 1, hallazgo 4). Solo se prueban el clasificador y `DetectorToque`; invertir `if (gestoSobreInterfaz)` no rompe ninguna prueba.
- source_spec: `_bmad-output/implementation-artifacts/spec-1-4-lugares-reales-de-sanlucar-con-su-logo-en-el-mapa.md`
  summary: Probar la rama real del Arranque (no la de captura) con una fábrica estática: carga de lugares («PriceMap: 124 lugares cargados»), Valhalla principal + OSRM de reserva con espera real, Photon y el resolutor de enlaces.
  evidence: `PruebasArranque` pasa a `Componer` un repositorio vacío; ninguna prueba construye la rama que no es de captura (revisiones 1.4 y 2.6; maybe-false, medium si es cierto).
- source_spec: `_bmad-output/implementation-artifacts/spec-1-4-lugares-reales-de-sanlucar-con-su-logo-en-el-mapa.md`
  summary: Pruebas automáticas de `exportar-datos-unity.js` (tarifas de un lugar inexistente, ids repetidos, plantillas desconocidas).
  evidence: Revisión 1.4 (parte 1). No hay arnés de Node; se comprobó a mano. Conviene cuando `WEB_PRICES` tenga más negocios.
- source_spec: `_bmad-output/implementation-artifacts/spec-1-4-lugares-reales-de-sanlucar-con-su-logo-en-el-mapa.md`
  summary: Ignorar en git `unity/PriceMap/Assets/AddressableAssetsData/link.xml`, que cada build regenera.
  evidence: Se borró en `58e4bbb` y vuelve tras cada build de PC; hoy no está en `.gitignore`.
- source_spec: `_bmad-output/implementation-artifacts/spec-1-4b-marcadores-de-los-lugares-en-el-mapa.md`
  summary: En Android real con TalkBack, los marcadores se anuncian y sus nodos aparecen/desaparecen al mover el mapa; a ojo, al arrastrar, no van un fotograma por detrás.
  evidence: Revisión 1.4 (parte 2). Con el lector apagado `AnadirMarcas`/`ActualizarMarcadores` no corren; sin pruebas PlayMode de Update/LateUpdate; la captura mide con la cámara quieta (0,5 px).
- source_spec: `_bmad-output/implementation-artifacts/spec-1-5-filtro-precios-en-el-mapa.md`
  summary: Con toques reales (panel o móvil): la píldora abre el menú, una opción filtra y tocar fuera cierra (`Clickable` del velo, la píldora y las opciones).
  evidence: Revisión 1.5 (parte 1). Las pruebas llaman a `AlternarMenu`/`CerrarMenu`/`Pulsar` directamente.
- source_spec: `_bmad-output/implementation-artifacts/spec-1-5b-menu-precios-con-talkback-y-boton-atras.md`
  summary: En Android real: atrás cierra el menú «Precios» y, cerrado, no saca de la app; TalkBack lee el anuncio y lleva el foco a la píldora al elegir.
  evidence: Revisión 1.5 (parte 2). Las pruebas llaman a `Atras()`; `KeyCode.Escape` no se simula en EditMode; `Input.backButtonLeavesApp` = false por defecto.
- source_spec: `_bmad-output/implementation-artifacts/spec-1-6b-repetidos-solapes-y-talkback-de-los-puntos.md`
  summary: Con panel dispuesto o en el móvil: la caja de solape de un punto usa la medida real de su nombre (no la estimada) y los puntos no parpadean al mover el mapa.
  evidence: Revisión 1.6 (parte 2). EditMode no tiene disposición; solo lo comprueba la captura (0 pares solapados).
- source_spec: `_bmad-output/implementation-artifacts/spec-1-6c-talkback-de-los-puntos-de-interes.md`
  summary: En `PruebasTextos`, comparar el valor de cada clave de `ClavesTexto.Todas` en `Textos_es-ES.asset` con `PrepararInterfaz.TextosEs[clave]` (p. ej. `LaTablaTieneLosTextosDelGenerador`), no solo que exista.
  evidence: Revisiones 1.6 (parte 3) y 1.8 (parte 1, hallazgo 10). Hoy solo `ContainsKey`; las pruebas usan `TextosEs` (`Textos.Forzados`), así que un `{1}` perdido en `ficha.precio.rango` pasaría todo.
- source_spec: `_bmad-output/implementation-artifacts/spec-1-8-ficha-del-lugar-con-sus-precios.md`
  summary: Ver funcionando el desplazamiento interno de la ficha cuando no cabe (sin barras, ScrollView sin tema por defecto). Sin verificar; si falla, medium.
  evidence: Revisión 1.8 (parte 1, hallazgo 11). Clínica Areas cabe en el 68 %; hace falta un lugar sintético con muchos conceptos en la captura o el móvil.
- source_spec: `_bmad-output/implementation-artifacts/spec-1-8b-variantes-y-centrado-de-la-ficha.md`
  summary: Probar el recentrado de la ficha al recibir la hoja su medida real (`RecentrarFichaPendiente`) y al pasar de una ficha a otra (caso A→B en la captura o arnés PlayMode con panel).
  evidence: Revisión 1.8 (parte 2, hallazgo 5). Quitar el `RegisterCallback` o `if (yaAbierta)` no rompe ninguna prueba EditMode.
- source_spec: `_bmad-output/implementation-artifacts/spec-1-8c-talkback-de-la-ficha.md`
  summary: En móvil con TalkBack: doble toque en un marcador abre la ficha; deslizar recorre solo la ficha y la desplaza hasta el foco; ver si llega a nodos fuera de lo visible o dibuja el marco sobre el mapa; atrás devuelve el foco al marcador. Si falla, medium.
  evidence: Revisión 1.8 (parte 3, hallazgo 6). `frameGetter` da el marco sin recortar al `ScrollView`.
- source_spec: `_bmad-output/implementation-artifacts/spec-mapa-sin-solapes-con-precios.md`
  summary: Dos lugares reales comparten coordenada: uno queda oculto a cualquier zoom (ni toque ni TalkBack). Corregir el dato o decidir cómo mostrarlos (agrupar o desplazar).
  evidence: Revisión de solapes, hallazgo 8. `PruebasFiltro` espera 123 de 124 lugares por esa pareja.
- source_spec: `_bmad-output/implementation-artifacts/spec-mapa-sin-solapes-con-precios.md`
  summary: Probar en EditMode con panel dispuesto las zonas reales de los controles (`ZonasControles`) y que las filas de la ficha no se encogen.
  evidence: Revisión de solapes, hallazgo 9. Quitar `Ocupar(pildora)` o los `flex-shrink: 0` no rompe ninguna prueba.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-1-gps-activo-con-la-pantalla-apagada-durante-una-ruta.md`
  summary: En Android real: al iniciar la ruta sale la notificación fija «Navegando a …»; con la pantalla apagada 2 min, al volver llegan las posiciones en orden; al terminar desaparece. En Android 13+, la petición de `POST_NOTIFICATIONS` y el aviso si se deniega. Hasta la 2.7 nada llama a `IniciarRuta` (hace falta esa historia o un disparador temporal).
  evidence: Decisión del 19/11/2026 (spec 2.1). EditMode solo prueba con un servicio falso; el plugin Java solo se ha compilado.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-1-gps-activo-con-la-pantalla-apagada-durante-una-ruta.md`
  summary: `IUbicacion` solo entrega la coordenada de las posiciones de la ruta: se pierden rumbo de la marcha, velocidad, precisión y hora, que ya lee `LecturaRuta`.
  evidence: `UbicacionGps.RecogerRuta` usa solo `lectura.Posicion` e `IUbicacion` no tiene hora; la 2.7 (flecha con velocidad > 1 m/s) y la 4.2 necesitan distinguir una posición antigua de la cola de una actual.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-1-gps-activo-con-la-pantalla-apagada-durante-una-ruta.md`
  summary: La notificación de navegación usa el icono de la app a color como icono pequeño (mancha blanca en la barra); hace falta uno monocromo.
  evidence: `ServicioUbicacionRuta.notificacion` usa `setSmallIcon(getApplicationInfo().icon)`. Comprobar con la prueba en Android real.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-2-hoja-del-buscador-desplegable.md`
  summary: En el móvil, gestos reales de la hoja: arrastrar la lista frente a la hoja, tocar el avatar, soltar fuera y que el teclado salga al tocar.
  evidence: Sin panel en EditMode; las pruebas llaman a Bajar/Mover/Soltar sin pasar por los manejadores de `HojaBuscador`.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-2-hoja-del-buscador-desplegable.md`
  summary: Añadir a `PruebasContraste` los pares del buscador sin medir: texto de ayuda sobre `--color-capsula` y `--color-buscador-campo` (claro y oscuro), texto de los chips y de «Encuentra cerca», iconos blancos sobre colores de categoría, y en los resultados accent sobre surface-2 y muted en oscuro (revisar qué cubre ya la comprobación de `poi-*-texto`).
  evidence: Diffs de 2.2 y 2.3 (maybe-false, medium si es cierto). Ninguna prueba nombra esos tokens.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-2b-talkback-y-reducir-animaciones-del-buscador.md`
  summary: Que TalkBack anuncie el campo del buscador como campo de búsqueda (`AccessibilityRole.SearchField`) y lea lo escrito.
  evidence: Hoy es un Button con la etiqueta fija «Buscar en Sanlúcar»; `AccesibilidadPantalla` solo crea botones y textos.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-2b-talkback-y-reducir-animaciones-del-buscador.md`
  summary: Aplicar «quitar animaciones» del sistema también a los movimientos de cámara (centrar en la ficha o en mi posición, y el encuadre de la ruta), no solo a la hoja (UX-DR19).
  evidence: `IAccesibilidadSistema` solo lo consulta la hoja; `CamaraMapa` no mira el ajuste.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-2b-talkback-y-reducir-animaciones-del-buscador.md`
  summary: En móvil con TalkBack, la hoja del buscador (abrir desde la cápsula, recorrido, Expandir/Contraer, atrás) y el ajuste de Android «quitar animaciones».
  evidence: En EditMode, TalkBack se simula con `LectorForzado` y la escala con un puerto falso.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-3-buscar-lugares-puntos-de-interes-y-direcciones.md`
  summary: En el móvil, que arrastrar la lista de resultados no elija una fila sin querer (`Clickable` de `FilaResultado` dentro del ScrollView).
  evidence: Sin verificar (maybe-false, medium si es cierto).
- source_spec: `_bmad-output/implementation-artifacts/spec-2-3-buscar-lugares-puntos-de-interes-y-direcciones.md`
  summary: Con TalkBack real, que escribir deprisa no encadene anuncios «N resultados» ni corte el eco del teclado.
  evidence: Sin verificar (maybe-false, medium si es cierto). Solo se anuncia si cambian los resultados, pero el foco se pide a cada tecla con el lector activo.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-3b-direcciones-con-photon.md`
  summary: En el móvil, que la lista no salte arriba al llegar las direcciones (`MostrarResultados` con arriba falso).
  evidence: Sin verificar (maybe-false, medium si es cierto). EditMode no lee el `scrollOffset`.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-3b-direcciones-con-photon.md`
  summary: Photon no encuentra «calle ancha 10» en Sanlúcar (da Barrameda y calles de otras ciudades); estudiar más peso a la cercanía (`location_bias_scale`, `zoom`) o un bbox suave.
  evidence: Captura del 19/11/2026: los 7 resultados son de Marbella, Motril, etc. Se decidió sin bbox; medir con varias consultas reales.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-4-encuentra-cerca-por-categorias.md`
  summary: Rehacer la lista «Encuentra cerca» con la hoja abierta cuando cargan puntos nuevos o llega la primera posición (hoy solo al desplegar), sin mover el scroll ni el foco.
  evidence: Sin verificar (maybe-false, medium si es cierto). Se ve abriendo una categoría nada más arrancar.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-4-encuentra-cerca-por-categorias.md`
  summary: «Gimnasios» lista también piscinas, golf, pistas y el club náutico, y «Restaurantes» incluye cafeterías y heladerías; decidir si renombrar («Deporte», «Comer»).
  evidence: Etiquetas de la 2.2 frente a la tabla de categorías del 19/11/2026.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-4-encuentra-cerca-por-categorias.md`
  summary: En el móvil, que tocar chips, «Encuentra cerca» y la X funcione y que un arrastre que empieza en un chip no elija la categoría.
  evidence: Sin verificar (maybe-false, medium si es cierto).
- source_spec: `_bmad-output/implementation-artifacts/spec-2-5-ir-a-un-punto-libre-o-a-una-ubicacion-compartida.md`
  summary: Comprobar en Sanlúcar si Photon `/reverse` da calles lejanas al pulsar en el río, el pinar o la playa, y si hace falta `radius` o un límite de distancia antes de usar la calle como título.
  evidence: Sin verificar (maybe-false, medium si es cierto). El adaptador acepta la primera respuesta sin mirar su distancia.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-5-ir-a-un-punto-libre-o-a-una-ubicacion-compartida.md`
  summary: Vibración corta al dispararse la pulsación larga (como Android), y probar el gesto real en el móvil (dedo quieto, temblor, dos dedos, ratón en PC).
  evidence: La entrada de `CamaraMapa` lee `Input` estático (ver el primer pendiente); la vibración no estaba en el spec.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-5b-pegar-enlaces-o-coordenadas.md`
  summary: Ver en el móvil a qué URL llevan hoy los enlaces cortos de «Compartir» de Google Maps (sitio con nombre y chincheta). Si la primera URL larga no trae coordenadas (`?q=Nombre&ftid=…`, `/maps/place/Nombre/data=…!1s0x…`) o las trae como `/maps/search/36.778,+-6.351`, añadir esa forma al analizador o buscar el nombre con Photon.
  evidence: Sin verificar (maybe-false, medium si es cierto). El resolutor para en la primera URL no corta; el analizador lee `@`, `!3d!4d`, `q=`/`ll=`/`query=`; la URL final sale en el registro con `Debug.isDebugBuild`.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-5c-compartir-con-pricemap.md`
  summary: En el móvil, `PuenteCompartir.tomar`: lo compartido se aplica una vez y no vuelve al volver a la app, al abrirla desde recientes ni tras matar el proceso y volver con el icono (la actividad recreada podría traer el intent original). Si vuelve, marcar el intent como leído de otra forma.
  evidence: Sin verificar (maybe-false, medium si es cierto). `setIntent(new Intent())` no sobrevive a la recreación de la actividad.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-5c-compartir-con-pricemap.md`
  summary: Que `geo:0,0?q=Calle Ancha 3` (contactos y calendario) busque esa dirección en vez de dar «No reconozco esta ubicación».
  evidence: Hoy se trata como enlace sin coordenadas (prueba «geo sin coordenadas»); es una decisión de producto.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-6-ver-los-tiempos-y-calcular-la-ruta-mas-corta.md`
  summary: La fila de modos podría volver a pedir los minutos al moverse el usuario o al volver la red tras «—».
  evidence: Hoy solo se piden al abrir la ficha o al pasar la posición a `Activa` (Ir ya calcula desde la posición actual, con caché de 20 m).
- source_spec: `_bmad-output/implementation-artifacts/spec-2-6b-dibujar-la-ruta.md`
  summary: Historia 2.6 (parte 2b): sin conexión (fallan Valhalla y OSRM), ruta aproximada calculada en el móvil por las calles de las teselas guardadas (grafo de la capa de calles de las MVT en caché, sin sentidos únicos), dibujada en un azul más suave, tarjeta de arriba «Ruta aproximada por las calles guardadas», valores con «≈», y un toast nuevo «Sin conexión: ruta aproximada» (DESIGN.md: arriba y centrado, fondo `text`, 3 s, anunciado por TalkBack). Si no hay calles guardadas que unan origen y destino, decidir qué se enseña.
  evidence: El usuario eligió el 20/11/2026 la opción A (ruta por las calles guardadas) porque la recta atraviesa edificios; maqueta v2 aprobada (https://claude.ai/artifact/KnJ3R4DVbfBPPiQSVvwBTM).
- source_spec: `_bmad-output/implementation-artifacts/spec-2-6c-ruta-aproximada-sin-conexion.md`
  summary: Probar que la composición real (rama que no es de captura) da a la pantalla un `ServicioRutas` con `ConRutaAproximada` (servicio local de calles guardadas).
  evidence: Revisión de la 2.6c (verification gap). El servicio se crea en `Arranque.Start`, fuera de `Componer`; quitar `local: callesGuardadas` no rompe ninguna prueba. Mismo hueco que Valhalla/OSRM (pendiente de la 1.4/2.6).
- source_spec: `_bmad-output/implementation-artifacts/spec-2-6c-ruta-aproximada-sin-conexion.md`
  summary: Sin red, con una conexión que se cuelga en vez de fallar, «Calculando la ruta…» puede durar 16–24 s (8 s de Valhalla, 8 de OSRM y 8 de la local en serie); estudiar ir antes a la local con errores de red o `Application.internetReachability`.
  evidence: Revisión de la 2.6c (blind + edge, medium). `ServicioRutas.Calcular` usa `ConLimite` con 8 s en los tres; en modo avión los fallos suelen ser inmediatos.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-6c-ruta-aproximada-sin-conexion.md`
  summary: Medir en un móvil el peor caso de la ruta aproximada (5×5 teselas, unión de extremos y A*) frente al límite de 8 s; si no cabe, límite propio para la local o límite al tamaño del grafo.
  evidence: Sin verificar (maybe-false, medium si es cierto). Solo se ha medido en PC (563 m y 371 m); pasado el límite saldría el toast «no hay calles guardadas».
- source_spec: `_bmad-output/implementation-artifacts/spec-2-7-navegar-giro-a-giro.md`
  summary: Historia 2.7 (parte 2): la cámara sigue al usuario (inclinación 45°, arriba el rumbo de la marcha en coche y el de la brújula a pie; a los 2 s de pulsar Ir, al instante con «reducir animaciones»), deja de seguir si se mueve el mapa y sale «Volver a centrar»; flecha `#2F5BEA` con borde blanco orientada al rumbo GPS (velocidad > 1 m/s; si no, el último) en coche y, por pedido del usuario del 21/11, también a pie (concretar: solo navegando, o también fuera de ruta); sin señal 10 s, posición atenuada y «Buscando señal GPS» sin recálculo (UX-DR16); `Screen.sleepTimeout = NeverSleep` durante la navegación. Matriz: coche rumbo 90° a 5 m/s → flecha al este; 12 s sin posición → atenuada; arrastre → «Volver a centrar». Necesita que `IUbicacion` entregue el rumbo de la marcha y la velocidad (pendiente de la 2.1) o calcularlos de dos posiciones.
  evidence: El usuario partió la 2.7 el 21/11/2026 (total unos 2.800 tokens): primero el seguimiento y después la cámara y la posición.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-7-navegar-giro-a-giro.md`
  summary: En la llegada (2.9), la tarjeta de arriba y TalkBack dicen «En 130 m, ha llegado a su destino» (texto de Valhalla en pasado); usar una forma futura («Su destino está a 130 m») o el texto `verbal_pre_transition_instruction` de Valhalla.
  evidence: Revisión de la 2.7 parte 1 (blind, low). La prueba `Pantalla_PasarManiobra_SaleLaSiguienteYTalkBackLaAnunciaUnaVez` fija ese texto; la llegada queda fuera de la 2.7 por el intent.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-7-navegar-giro-a-giro.md`
  summary: `PantallaMapa.OnDestroy` termina la ruta con `MotivoFinRuta.Manual`; cuando `ServicioVisitas` (épica 4) escuche `RutaTerminada`, cerrar la app no debe contar como que el usuario terminó la ruta (otro motivo o sin evento).
  evidence: Revisión de la 2.7 parte 1 (blind, low). Hoy nadie escucha `RutaTerminada`; `OnDestroy` llama a `navegacion.Terminar()` con el motivo por defecto.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-7b-camara-que-sigue.md`
  summary: Historia 2.7 (parte 2c): flecha de posición (`#2F5BEA`/`#4C7DFF`, borde blanco, gira respecto al norte; rumbo de la marcha de `ReglaRumbo` en coche y brújula a pie) y 10 s sin posición → flecha atenuada (0,4), aviso «Buscando señal GPS» (anuncio al aparecer y «Señal GPS recuperada»), sin recálculo y con el contador de desvío a cero. Preguntas abiertas: flecha a pie solo navegando (recomendado) o siempre; aviso en pastilla fija bajo la tarjeta de arriba (recomendado) o en lugar de la distancia. Capturas `navegacion-flecha` y `sin-senal`.
  evidence: El usuario partió la 2.7 parte 2 el 22/11/2026 (unos 2.600 tokens): primero la cámara que sigue, «Volver a centrar» y la pantalla encendida (spec 2.7b); después la flecha y la falta de señal.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-7b-camara-que-sigue.md`
  summary: Siguiendo en coche, la cámara llega al punto en ≈ 0,6 s y espera la posición siguiente (≈ 1 s): comprobar en el móvil si se nota el «avanza y para»; si se nota, extrapolar la posición con la velocidad o ligar la transición al intervalo del GPS.
  evidence: Revisión de la 2.7b (blind, maybe-false; medium si es cierto). τ = 0,2 s en `CamaraMapa.AvanzarSeguimiento`; en PC no se puede juzgar.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-7b-camara-que-sigue.md`
  summary: Comprobar en el móvil que la pantalla no se apaga durante la ruta (`Arranque.Start` pasa `PantallaSistemaUnity` a `Componer`; sin prueba automática).
  evidence: Revisión de la 2.7b (verification gap, low). Quitar ese argumento no rompe ninguna prueba; necesita escena y Android.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-8-indicaciones-por-voz.md`
  summary: Historia 2.8 (parte 2): indicaciones por voz con la pantalla apagada (en curso: spec-2-8b, Unity sin pausar navegando).
  evidence: El usuario partió la 2.8 el 22/11/2026 (unos 2.300 tokens): primero la voz con la app delante; la pantalla apagada obliga a tocar el servicio de Android.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-8-indicaciones-por-voz.md`
  summary: Prueba propia de que `AccesibilidadPantalla.RefrescarEtiqueta` relee el valor del nodo (cambiar el modo de voz con la fila cerrada y mirar el valor de TalkBack).
  evidence: Revisión de la 2.8 (verification-gap). Hoy todo cambio de modo desde la UI reconstruye el recorrido y la prueba pasa aunque se quite esa línea.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-8-indicaciones-por-voz.md`
  summary: Probar `PuenteVoz` en un móvil real: castellano, foco de audio con atenuación, calla en silencio/vibración, frase pedida antes de que el motor esté listo.
  evidence: Revisión de la 2.8: en EditMode solo se lee el código Java; no hay pruebas de Android instrumentadas.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-8b-voz-con-la-pantalla-apagada.md`
  summary: Probar en el móvil `ActividadPrincipal` (Unity sin pausar navegando con el móvil bloqueado, vuelta, ruta terminada detrás) y el `WAKE_LOCK` del servicio; en EditMode solo se lee el código Java.
  evidence: Revisión de la 2.8b (verification-gap). Si Unity se pausa igualmente, pasar al respaldo decidido: la línea de la ruta al servicio de Android.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-8b-voz-con-la-pantalla-apagada.md`
  summary: Prueba que fije que `UbicacionUnity` y `Arranque` van en el mismo GameObject (destino de `AlPosicionRuta` y `AlSegundoPlano`).
  evidence: Revisión de la 2.8b (verification-gap): si se separan, `AlSegundoPlano` no llega y en segundo plano se dibuja a 60 fps sin que falle ninguna prueba.

- source_spec: `_bmad-output/implementation-artifacts/spec-red-android-tls13.md`
  summary: En Android 8 y 9 (minSdk 26) `HttpURLConnection` no tiene TLS 1.3, así que Valhalla y OSRM seguirán fallando por SSL en esos móviles (la ruta sale aproximada).
  evidence: TLS 1.3 viene activado desde Android 10; arreglarlo pediría Conscrypt en la APK o subir el minSdk a 29 (decisión del usuario).
- source_spec: `_bmad-output/implementation-artifacts/spec-red-android-tls13.md`
  summary: La ruta de Android de `ClienteHttp`/`PuenteRed` solo tiene pruebas de lectura del código; falta probarla en el móvil (ruta, búsqueda, enlace corto, modo avión, cancelar).
  evidence: EditMode no ejecuta JNI ni Java; queda para la prueba en el Redmi con `adb logcat`.
- source_spec: `_bmad-output/implementation-artifacts/spec-hoja-navegacion-finalizar-ruta.md`
  summary: Probar en el móvil el gesto de la hoja de la ruta (tocar, arrastrar arriba/abajo, pulsar «Finalizar ruta», arrastrar desde el botón) y TalkBack «Desplegar»/«Plegar».
  evidence: En EditMode los eventos de puntero se envían con el destino puesto a mano y la disposición forzada por reflexión.
- source_spec: `_bmad-output/implementation-artifacts/spec-ir-a-una-direccion-buscada.md`
  summary: Un resultado de dirección de Photon que es un lugar de la app (mismo nombre y sitio) abre una ficha de punto libre sin precios.
  evidence: Revisión (edge case). `ServicioBusqueda` quita los puntos repetidos con `ReglaPuntosInteres.EsRepetido`, pero las direcciones de Photon no se comparan; el lugar sale encima en la lista.
- source_spec: `_bmad-output/implementation-artifacts/spec-abrir-en-la-ultima-ubicacion-conocida.md`
  summary: Probar en el móvil que la app se abre ya en la última ubicación del sistema (precisa y solo aproximada).
  evidence: En EditMode solo se lee el código Java; nada ejecuta `getLastKnownLocation`.
- source_spec: `_bmad-output/implementation-artifacts/spec-varias-rutas-la-mas-rapida.md`
  summary: Probar en el móvil las alternativas reales (Valhalla y OSRM): ninguna prueba ejecuta los constructores sin parámetros de los dos adaptadores.
  evidence: Revisión de la 5a (verification-gap): cambiar de sitio la URL y el cuerpo no rompería ninguna prueba; ya pasaba antes.
- source_spec: `_bmad-output/implementation-artifacts/spec-como-llegar-elegir-ruta.md`
  summary: Al cerrar «Cómo llegar» con la X, recuperar también el zoom que había antes de encuadrar las rutas.
  evidence: Revisión de la 5b (ciega). `IMapa.Encuadrar` cambia la distancia desde la 2.6b y no hay cómo reponerla; la ficha vuelve centrada, pero con el mapa alejado.
- source_spec: `_bmad-output/implementation-artifacts/spec-como-llegar-elegir-ruta.md`
  summary: Probar «Cómo llegar» en un móvil (alternativas reales, desplazar las tarjetas, TalkBack, paso de Iniciar a navegar) y ver si las etiquetas de minutos se pisan o si bloquear el móvil justo tras «Iniciar» molesta.
  evidence: En el PC solo hay rutas falsas y sin TalkBack; si se bloquea en los 0,9 s de acercamiento, la navegación empieza al volver.
- source_spec: `_bmad-output/implementation-artifacts/spec-buscar-calles-guardadas.md`
  summary: Probar con un panel que las calles y direcciones que llegan tarde no mueven el desplazamiento de la lista del buscador, y probar la búsqueda de calles en el móvil (tiempo de la primera).
  evidence: Revisión (verification gap). Ninguna prueba mira `Panel.scrollOffset`; el tiempo solo se ha medido en el PC (20 ms la primera búsqueda).
- source_spec: `_bmad-output/implementation-artifacts/spec-2-9-llegar-y-terminar-la-ruta.md`
  summary: Probar con la pantalla en un panel que los marcadores y puntos no se dibujan debajo de las tarjetas de la ruta ni de «Has llegado» (`ZonasOcupadas`).
  evidence: Revisión de la 2.9 (verification gap). Ninguna prueba mira `ZonasOcupadas`; quitar `Ocupar` de esas tarjetas no rompe nada.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-9-llegar-y-terminar-la-ruta.md`
  summary: En el móvil: llegada real, cierre al minuto (también bloqueado) y que la notificación desaparezca.
  evidence: En el PC la posición es falsa y no hay notificación; si Android pausara Unity, el minuto se cerraría al volver.

- source_spec: `spec-pantalla-de-inicio.md`
  summary: Probar en el móvil la parte nativa de la pantalla de inicio (en el repositorio no hay pruebas instrumentadas de Android).
  evidence: Las pruebas solo leen el Java. Comprobar que sale, `irse` la quita y después se puede tocar el mapa; que se va sola a los 15 s; tema guardado oscuro con el sistema claro (y en Android 8–11 el arranque con el del sistema); sin fotograma negro; pin hasta el punto azul; sin animaciones; TalkBack; y que `hardwareAccelerated` no afecta al mapa ni al teclado.

- source_spec: `spec-3-1-bienvenida-privacidad-y-consentimientos.md`
  summary: Poder volver a leer el aviso de privacidad desde Ajustes · Privacidad (3.5) y completarlo con lo que pide el RGPD.
  evidence: Tras «Empezar» la bienvenida no vuelve a salir y nada más abre el aviso. Le faltan derechos (acceso, borrado, reclamar a la AEPD), base legal, plazos y fecha; el contenido lo decide el usuario.

- source_spec: `spec-3-1-bienvenida-privacidad-y-consentimientos.md`
  summary: Probar la bienvenida en un móvil (instalación limpia en Android 13+ y anterior, y actualización).
  evidence: Diálogos reales de permisos, denegar dos veces, cerrar el diálogo sin responder, TalkBack, fundido de la pantalla de inicio y copiar el correo (Unity no tiene menú de copiar en Android).

- source_spec: `spec-3-2-mis-datos-en-firebase-protegidos-y-disponibles-sin-conexion.md`
  summary: Meter el SDK de Firebase en la app (parte 2 de la 3.2; `spec-3-2b-firebase-dentro-de-la-app.md`).
  evidence: El spec entero medía 1.946 tokens y el usuario eligió partirlo.

- source_spec: `spec-3-2-mis-datos-en-firebase-protegidos-y-disponibles-sin-conexion.md`
  summary: Al abrir visitas y aportes (épica 4), sustituir la regla recursiva de `usuarios/<uid>` por subcolecciones con nombre y validar campos y tamaños.
  evidence: Firestore suma los `allow`: con `{resto=**}` no se puede estrechar `visitas` (AD-6), y una cuenta puede escribir cualquier campo o gastar la cuota.

- source_spec: `spec-3-2-mis-datos-en-firebase-protegidos-y-disponibles-sin-conexion.md`
  summary: En la 3.2b, comprobar desde la app que las reglas publicadas en `pricemap-98f78` son las del repositorio.
  evidence: Las pruebas usan el emulador; el usuario las publica a mano y nada compara lo publicado.

- source_spec: `spec-3-2b-firebase-dentro-de-la-app.md`
  summary: Comprobar Firebase en un móvil y Firestore de verdad con el emulador (dos escrituras parciales, `DelMovil`, escuchar, IL2CPP).
  evidence: Las pruebas usan un Firestore falso y `AccesoFirestore` nunca se ha ejecutado en la APK (recorte de IL2CPP, medium sin verificar); en el móvil falta ver «PriceMap: Firebase listo» y que sin conexión abre. Encaja en la 3.3.

- source_spec: `spec-3-2b-firebase-dentro-de-la-app.md`
  summary: Vaciar la copia de Firestore al cerrar sesión o cambiar de cuenta, y poder borrar documentos y campos.
  evidence: `IAlmacen` solo lee, escribe y escucha; lo necesitan la 3.3 (sesión), favoritos y borrar la cuenta.

- source_spec: `spec-3-2b-firebase-dentro-de-la-app.md`
  summary: Nombrar Firebase en «Qué sale del móvil» cuando la app empiece a usarlo (3.3).
  evidence: Firebase se inicia antes de la bienvenida; Analytics está apagado y no consta que salga nada (por confirmar con una captura de red), pero el aviso no lo menciona (medium sin verificar).

- source_spec: `spec-3-3-entrar-con-google-o-con-correo-o-seguir-sin-cuenta.md`
  summary: Entrar con correo y contraseña (parte 2 de la 3.3; `spec-3-3b-entrar-con-correo.md`).
  evidence: La spec entera medía unos 1.950 tokens y el usuario eligió partirla; el enlace mágico se descartó por el límite de 5 al día.

- source_spec: `spec-3-3-entrar-con-google-o-con-correo-o-seguir-sin-cuenta.md`
  summary: Probar la cuenta en un móvil: entrar con Google, cerrar el selector, SHA-1 mala, sin conexión, reabrir con sesión, TalkBack y zonas seguras (toast y hoja).
  evidence: El selector de Google y el Java solo se ejecutan en Android; `Screen.safeArea` no se puede fijar en EditMode.

- source_spec: `spec-3-3-entrar-con-google-o-con-correo-o-seguir-sin-cuenta.md`
  summary: Cerrar la hoja de la cuenta arrastrándola o tocando el velo.
  evidence: Lleva el asa de las demás hojas (maqueta aprobada), pero solo se cierra con «Ahora no» o atrás.

- source_spec: `spec-3-3-entrar-con-google-o-con-correo-o-seguir-sin-cuenta.md`
  summary: Enlazar el aviso de privacidad desde la hoja de la cuenta y completarlo (cómo salir y borrar la cuenta, sesión guardada en el móvil) con la 3.5.
  evidence: Quien ya pasó la bienvenida no ve que Google (Firebase) guarda la cuenta; hasta la 3.5 no hay cerrar sesión.

- source_spec: `spec-3-3b-entrar-con-correo.md`
  summary: Probar los formularios del correo en un móvil: teclado (tapa o no el botón, Intro, primer toque fuera), TalkBack en los campos, crear, entrar, contraseña mala, correo ya usado y recuperarla.
  evidence: El alto del teclado se supone (la mitad de la pantalla), el Intro del móvil se deduce de su cierre y el SDK no se ejecuta en EditMode; los campos se anuncian como botones.

- source_spec: `spec-3-3b-entrar-con-correo.md`
  summary: La 8.1 pide `email_verified` y las cuentas de correo y contraseña no se verifican.
  evidence: `spec-8-1` cuenta con el enlace de correo, que se descartó; habrá que enviar la verificación allí o antes.
- source_spec: `_bmad-output/implementation-artifacts/spec-hoja-del-buscador-en-el-movil.md`
  summary: Ver en el móvil si cerrar el teclado con atrás borra lo escrito en el buscador y qué pasa al tocar el campo ya enfocado; si se borra, conservarlo.
  evidence: `TouchScreenTextEditor` llama a `RestoreValueAndText` con el teclado `Canceled` (revisión del 24/11); medium sin verificar.
- source_spec: `_bmad-output/implementation-artifacts/spec-hoja-del-buscador-en-el-movil.md`
  summary: La lista del buscador no deja sitio al teclado: los resultados de abajo quedan tapados hasta cerrarlo.
  evidence: Ya era así; con la app dibujando durante el teclado ahora se nota. `FormularioCuenta.PonerTeclado` es el modelo.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-4-elegir-cuenta-de-cliente-o-de-negocio.md`
  summary: Historia 3.4, parte 2 (3.4b): la pantalla «¿Cómo vas a usar PriceMap?» sobre `ServicioCuentas.Eligiendo/Marcar/Continuar/Atras` — maqueta A aprobada (25/11, https://claude.ai/artifact/PkbRkWH2ihwzJeaY8gCUWJ): pantalla completa como «Crea tu cuenta», logo, título, dos tarjetas en columna con icono, frase y círculo de selección (Cliente: «Descubre precios y gana monedas aportando.»; Negocio: «Gestiona los precios de tu local.»), aviso «No podrás cambiarlo después.» con icono de información y «Continuar» activo al elegir; atrás cierra sesión; TalkBack como botones de opción, 48 dp, 200 %, modal exclusiva tras bienvenida y entrada; capturas `tipo-cuenta(-oscuro)`, `tipo-cuenta-200`.
  evidence: El spec de la 3.4 medía unos 2.300 tokens; el usuario eligió partirlo (25/11): la parte 1 deja reglas, tipo, servicio y guardado.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-4-elegir-cuenta-de-cliente-o-de-negocio.md`
  summary: Probar `CuentasFirebase.Salir` cuando `IAccesoAuth.Salir` lanza (no sale la excepción y se vuelve a leer la sesión) y decidir qué hace entonces `CancelarEleccion`; con la pantalla de la 3.4b.
  evidence: El `AuthFalso` de las pruebas nunca lanza; hasta la 3.4b nadie llama a `CancelarEleccion` (revisión del 25/11).
- source_spec: `_bmad-output/implementation-artifacts/spec-3-4-elegir-cuenta-de-cliente-o-de-negocio.md`
  summary: Poner al día `CLAUDE.md` y `docs/memoria-tfg.md` con `TipoCuenta`, `AlmacenEnMemoria`, `ICuentas.Salir`, lo nuevo de `ServicioCuentas` y `PruebasCuentasTipo`.
  evidence: Archivos de contexto; se hace al cerrar la parte 1 (revisión del 25/11).
- source_spec: `_bmad-output/implementation-artifacts/spec-3-4b-elegir-el-tipo-de-cuenta-en-pantalla.md`
  summary: Probar en el móvil la pantalla del tipo de cuenta: TalkBack (opciones con estado seleccionado, «Continuar» no disponible), atrás de Android que cierra la sesión y la elección real en Firestore con las reglas publicadas.
  evidence: Solo probada en EditMode y en la captura de PC (revisión del 25/11).
- source_spec: `_bmad-output/implementation-artifacts/spec-3-5-perfil-y-ajustes.md`
  summary: Historia 3.5, parte 2 (3.5b): Ajustes (FR58) en el perfil bajo «Ajustes de la app», con las siete secciones del spec original (Apariencia Sistema/Claro/Oscuro ampliando `ServicioTema`; Navegación y voz; Notificaciones; Privacidad y ubicación con el aviso de 3.1; Accesibilidad con «Reducir animaciones» Sistema/Sí/No que quita transiciones de hojas y suavizado de cámara; Idioma; Ayuda con versión y contacto), en `IPreferencias`, TalkBack con rol y estado.
  evidence: El usuario partió la 3.5 en dos (25/11): parte 1 = perfil, cerrar sesión y borrar cuenta (maqueta https://claude.ai/artifact/5dtyM5cXeVxthSGPwVLjUS); parte 2 = ajustes.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-5-perfil-y-ajustes.md`
  summary: Foto de avatar propia: «Cambiar foto» en el perfil, elegida de la galería (plugin de Android con el selector de fotos), recortada y reducida a unos 100 KB en `usuarios/<uid>` (Firebase Storage exige el plan de pago), con reglas de tamaño.
  evidence: Pedido por el usuario el 25/11; decidió foto de Google en la 3.5 y la propia aparte.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-5-perfil-y-ajustes.md`
  summary: Al crear subcolecciones bajo `usuarios/<uid>` (favoritos y progreso, 3.6), añadir sus documentos a `ServicioCuentas.DocumentosDe` para que «Borrar cuenta» los borre, como promete el paso 1.
  evidence: Revisión de la 3.5 (25/11): hoy `DocumentosDe` solo devuelve `usuarios/<uid>`; nada une esa lista con las subcolecciones de `firestore.rules`.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-5-perfil-y-ajustes.md`
  summary: Probar en el móvil la 3.5 parte 1: confirmar con Google antes de borrar, `ClearPersistence` al cerrar sesión, borrar sin conexión y la foto de Google real recortada en la cápsula y el perfil (descarga por `PuenteRed.datos`).
  evidence: Revisión de la 3.5 (25/11): la descarga de la foto solo se comprueba leyendo el código y la captura de PC no tiene foto; Google y Firestore reales solo existen en Android.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-5b-ajustes.md`
  summary: `NotificacionesAndroid.Concedido` debería mirar también `NotificationManagerCompat.areNotificationsEnabled()`, para que Ajustes no diga «Permitidas» con las notificaciones apagadas en el sistema.
  evidence: Revisión de la 3.5b (26/11): `Concedido` es `Version < 33 || permiso.Concedido` (lógica de la 3.1); en Android < 13 o con el interruptor del sistema apagado sale «Permitidas» sin «Activar».
- source_spec: `_bmad-output/implementation-artifacts/spec-3-6-favoritos-y-progreso-en-la-nube.md`
  summary: 3.6 parte 2: favorito de un punto libre del mapa con nombre obligatorio (máx. 40, «Casa de mamá»), id `punto:<autoId>` con `{tipo:'punto', nombre, lat, lon, direccion, creado}`, diálogo de nombre reutilizable (con `TecladoAndroid.PasarToques`) y reglas por `tipo`.
  evidence: Usuario 26/11: spec de 3.6 de ~2.600 tokens partido en tres; necesita un diálogo con campo de texto que hoy no existe.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-6-favoritos-y-progreso-en-la-nube.md`
  summary: 3.6 parte 3: ajustes en la nube en `usuarios/<uid>.ajustes` por campo (AD-18; `IAlmacen.Escribir` mezcla mapas anidados, no hay ruta "ajustes.x"), la nube manda al entrar en otro móvil; claves candidatas `tema`, `voz`, `viaje.modo`, `animaciones.reducir`.
  evidence: Usuario 26/11: spec de 3.6 partido en tres; objetivo independiente de los favoritos.

- source_spec: `_bmad-output/implementation-artifacts/spec-3-6-favoritos-y-progreso-en-la-nube.md`
  summary: Prueba de pantalla del orden de favoritos por distancia con una ubicación falsa que se mueve.
  evidence: `ReglaFavoritos.Ordenar` está probada, pero nada comprueba que `PantallaMapaFavoritos` le pasa la posición ni que repinta al moverse (revisión 3.6, hallazgo 25).

- source_spec: `_bmad-output/implementation-artifacts/spec-3-6b-favoritos-de-puntos-con-nombre.md`
  summary: Probar en el móvil que el diálogo del nombre queda encima del teclado (`TecladoAndroid.Alto` = `Screen.height - getWindowVisibleDisplayFrame.bottom`).
  evidence: Sin verificar (maybe-false, medium): con escala de resolución o la barra de navegación fuera de la superficie de Unity el hueco podría salir mal (revisión 3.6b, hallazgo 6).

- source_spec: `_bmad-output/implementation-artifacts/spec-3-6c-ajustes-en-la-nube.md`
  summary: Prueba de composición que pase `ServicioVoz` a `Arranque.Componer` y compruebe que la voz de la nube se aplica y la del móvil se sube.
  evidence: Hoy la prueba de `Componer` solo mira el tema; cambiar `voz` por `null` en `Arranque` no rompería ninguna prueba (revisión 3.6c, hallazgo 18).
- source_spec: `spec-4-1-reglas-que-protegen-los-aportes-y-el-anonimato.md`
  summary: Al crear visitas y copias privadas de aportes (4.2 y 4.4), añadirlas a `ServicioCuentas.DocumentosDe` y borrar `usuarios/<uid>` antes que ellas (hoy va el último).
  evidence: Decisión 2 de la 4.1 (26/11): las reglas solo dejan borrar visitas y copias privadas cuando el documento del usuario ya no existe.
- source_spec: `spec-4-1-reglas-que-protegen-los-aportes-y-el-anonimato.md`
  summary: Limitar la lectura en lista de `lugares/<id>/aportes` (p. ej. `request.query.limit`) cuando la 4.9 decida cómo lee los aportes.
  evidence: Revisión de la 4.1 (26/11): `allow read: if true` sin límite deja que un bucle anónimo gaste la cuota diaria de lecturas del plan Spark.
- source_spec: `spec-4-1-reglas-que-protegen-los-aportes-y-el-anonimato.md`
  summary: En la 4.2, al borrar la cuenta: borrar visitas y copias privadas antes de borrar la cuenta de Auth, y no ejecutar `Restaurar` si ya se borró `usuarios/<uid>` y quedan subcolecciones (o reintentarlas), para no dejar datos privados imposibles de borrar.
  evidence: Revisión 2 de la 4.1 (26/11): las reglas solo dejan borrar visitas y copias privadas sin `usuarios/<uid>`; si `Restaurar` lo reescribe a medias, quedan bloqueadas.
- source_spec: `spec-4-1-reglas-que-protegen-los-aportes-y-el-anonimato.md`
  summary: La rama «visita de ayer antes de las 03:00 UTC» solo se prueba si `npm test` corre en esa franja (el emulador no deja fijar `request.time`); buscar una forma determinista de probarla.
  evidence: Revisión 2 de la 4.1 (26/11): la prueba elige la aserción según la hora real.
- source_spec: `spec-4-2-la-visita-queda-verificada-al-acercarme.md`
  summary: En la 4.4, el `conceptoId` de los aportes: los ids de `lugares.json` llevan «/» (`traumatologia/consulta-de-traumatologia`) y la regla de la 4.1 solo admite `^[a-z0-9-]{1,60}$`; ampliar la regla (p. ej. `^[a-z0-9-]+(/[a-z0-9-]+)*$`, hasta 120) o codificar el id.
  evidence: Investigación de la 4.2 (26/11): grep de `"id"` en `Assets/Datos/Resources/lugares.json`.
- source_spec: `spec-4-2-la-visita-queda-verificada-al-acercarme.md`
  summary: 4.2b: «Borrar cuenta» borra también las visitas, en el orden que piden las reglas (favoritos → `usuarios/<uid>` → visitas), con los ids de una escucha de la colección enganchada en `ServicioCuentas`.
  evidence: El usuario partió la 4.2 (26/11) por tamaño (~2.600 tokens); pidió revisar las dos partes juntas al terminar ambas.
- source_spec: `spec-4-2b-borrar-la-cuenta-borra-las-visitas.md`
  summary: Antes de borrar la cuenta, esperar una lectura del servidor (no solo de la copia del móvil) de favoritos y visitas, y volver a suscribirse si la escucha da error (hoy queda en fallo hasta cambiar de sesión).
  evidence: Revisión de la 4.2 (26/11), sin verificar: `EsperarLectura` se resuelve con la primera instantánea; `EscucharColeccion` no dice si viene de la caché. Mismo patrón en `ServicioFavoritos` (3.6a).
- source_spec: `spec-4-3-la-pregunta-llega-una-hora-despues-o-la-retomo-con-el-boton.md`
  summary: 4.3b: botón € (amarillo `reward`, punto rojo con número, desactivado sin pendientes, TalkBack «Preguntas pendientes, 2»; solo clientes), lista para elegir con nombre y fecha («hoy 17:30»), hoja «Pregunta» con el nombre del lugar y «Más tarde», botón atrás y captura «pendientes»; maqueta antes.
  evidence: El usuario partió la 4.3 en lógica y pantalla (26/11) por tamaño (>3.000 tokens).
- source_spec: `spec-4-3-la-pregunta-llega-una-hora-despues-o-la-retomo-con-el-boton.md`
  summary: Maqueta de la 4.3b elegida por el usuario (26/11): **opción B**, el botón € suelto abajo a la derecha (56 dp, encima de la cápsula del buscador), con estados, lista y hoja de https://claude.ai/artifact/87BEiB2sAbbTFDKrwjNtCR.
  evidence: Respuesta del usuario a la maqueta («opción b»).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-4-confirmar-lo-que-pague.md`
  summary: Historia 4.4b, la hoja de la pregunta con los pasos de la 4.4a (¿Has ido? / ¿Qué usaste? / ¿Te costó X €? / Gracias), «‹ Atrás» y «Más tarde», «Paso N de M», Atrás de Android, TalkBack (título como primer foco, lista con «seleccionado»), mensaje «Esta visita ya no admite respuestas» y captura `Preguntas` de cada paso (claro, oscuro, 200 %), según `docs/diseno/capturas/11-pregunta-tras-espera.png` y `14-que-usaste.png`.
  evidence: El usuario partió la 4.4 en lógica y pantalla el 27/11 (spec de ~2.200 tokens).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-4-confirmar-lo-que-pague.md`
  summary: `AporteCreado` se lanza a los 8 s sin respuesta del servidor; la 4.11 (monedas) no debe premiar solo con ese evento, sino con el aporte confirmado.
  evidence: Revisión de la 4.4a, hallazgo 2 (low): el lote puede fallar después del plazo.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-4b-pantalla-de-los-pasos.md`
  summary: Actualizar FR29 (caducidad de la pregunta, 24 h) a 7 días en el PRD, `epics.md` y `epic-4-context.md`.
  evidence: Decisión del usuario del 27/11 en la 4.4b; la app y las reglas ya usan 7 días, los documentos de planificación aún dicen 24 h.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-5-decir-otro-precio-con-la-regla.md`
  summary: 4.5b, pantalla del paso «¿Cuánto te costó?»: regla de precio (marca cada 1 €, deslizar, se alarga sin tope), número que se toca para escribir con teclado decimal, «Enviar precio» con `EnviarOtro`, avisos de 0/alto, TalkBack ajustable (`AccessibilityRole.Slider`, `incremented/decremented` ±1 €) y capturas `pregunta-otro-precio*` (claro, oscuro, teclado, 200 %); maqueta antes.
  evidence: Decisión del usuario del 30/11: la 4.5 se parte en lógica (4.5a) y pantalla (4.5b); el spec entero medía unos 2.700 tokens.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-5-decir-otro-precio-con-la-regla.md`
  summary: En el paso de otro precio, pastillas con hasta 3 importes más repetidos de ese concepto en `lugares/<id>/aportes` (6 meses); tocar una pone la regla ahí (FR25).
  evidence: Decisión del usuario del 30/11: se deja para la 4.10, que es la que lee los aportes públicos.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-5-decir-otro-precio-con-la-regla.md`
  summary: Actualizar FR25 («sin tope») en el PRD, `epics.md` (l.46 y criterio de la 4.5) y `epic-4-context.md` al tope real de 100.000 € por aporte que fijaron las reglas de la 4.1.
  evidence: Revisión de la 4.5a, hallazgo 5: la app y las reglas usan `AporteMaximoCent` = 10.000.000 céntimos; los documentos de planificación aún dicen «sin tope».

- source_spec: `_bmad-output/implementation-artifacts/spec-4-5b-regla-de-precio-en-pantalla.md`
  summary: 4.5c, la regla de precio como control ajustable de TalkBack: `AccesibilidadPantalla.Ajustable` (rol `AccessibilityRole.Slider`, `nodo.incremented/decremented` → `ReglaPrecio.Subir/Bajar` ±1 €), etiqueta «Precio» y valor «14 euros» releído con `RefrescarEtiqueta` sin mover el foco; declarado en `PantallaMapaPreguntas.PintarPregunta` (UX-DR10).
  evidence: Decisión del usuario del 30/11: la 4.5b (unos 2.800 tokens) se parte y el ajustable de TalkBack va aparte.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-5b-regla-de-precio-en-pantalla.md`
  summary: Para la 4.5c, además del ajustable: declarar el campo de escribir en TalkBack (etiqueta y foco al abrirlo, foco de vuelta al número al cerrarlo), anunciar el aviso al aparecer, leer los céntimos como «14 euros con 50 céntimos», que `Subir/Bajar` redondeen antes al euro (desde 0,50 € hoy da 1,50 €) y una prueba de que la acción de TalkBack no hace nada con el botón desactivado.
  evidence: Revisión de la 4.5b, hallazgos 9, 10 y 23: fuera del TalkBack mínimo que pedía la 4.5b.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-5b-regla-de-precio-en-pantalla.md`
  summary: En el móvil, comprobar que tocar el número abre el teclado decimal con el texto seleccionado (`Focus()` en el mismo fotograma en que el campo pasa a visible) y que la hoja sube sobre el teclado.
  evidence: Revisión de la 4.5b, hallazgo 11 (maybe-false): en EditMode funciona; si en Android no abre, mover el foco a `schedule.Execute`. Sería medium.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-5c-regla-de-precio-con-talkback.md`
  summary: En un móvil con TalkBack, probar la regla de precio: subir/bajar con deslizar arriba/abajo, que el precio se oiga una sola vez por gesto («14 euros con 50 céntimos»), el campo al tocar dos veces el número y el aviso hablado.
  evidence: Verificación manual del spec de la 4.5c; las pruebas EditMode solo comprueban los nodos, no el lector real (hallazgo 8, posible doble lectura del valor).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-6-tramos-de-gasto-en-hosteleria.md`
  summary: Publicar en la consola de Firebase las reglas con la forma `tramo` (cinco pares exactos, `gasto-persona`, enteros) junto con las de 7 días de la 4.4b; hasta entonces el servidor rechaza los aportes de tramo.
  evidence: La 4.6 cambia `firebase/firestore.rules` (129/129 en el emulador); solo el usuario publica.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-ser-el-primero-en-dar-un-precio.md`
  summary: 4.7b, pantalla del pionero: paso «¿Qué pagaste en {lugar}?» («PASO 2 DE 3», «Aún no tiene precio: serás el primero en aportarlo.», un botón por sugerido con la unidad a la derecha), precio con «PASO 3 DE 3» y «{concepto} · por {unidad}», toast de 3 s «¡Pionero! Eres el primero en dar el precio de {lugar}», TalkBack genérico y capturas `pregunta-pionero*` (claro, oscuro, 200 %); maqueta antes.
  evidence: Decisión del usuario del 30/11: la 4.7 (unos 2.800 tokens) se parte en lógica (4.7a) y pantalla (4.7b).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-ser-el-primero-en-dar-un-precio.md`
  summary: En el pionero, poder escribir un concepto propio con su unidad, guardando nombre y unidad aparte (p. ej. `lugares/<id>/conceptos/<id>` en el mismo lote, con reglas y pruebas), cuando la 4.10 lea y muestre los aportes.
  evidence: Decisión del usuario del 30/11: los aportes solo guardan `conceptoId`; sin sitio para el nombre con tildes ni la unidad.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-ser-el-primero-en-dar-un-precio.md`
  summary: En la 4.10/4.11, decidir quién es de verdad pionero (hoy todo aporte en un sitio sin conceptos en la app sale `tipo: pionero` y el tipo no se guarda) y tratar los ids de `conceptos-sugeridos.json` como contrato: no renombrarlos ni reutilizarlos; la 4.10 debe sacar de ahí nombre y unidad de esos aportes y ver cómo conviven con conceptos que el negocio declare luego con el mismo id.
  evidence: Revisión de la 4.7a, hallazgos 5 y 6 (medium): hasta que se lean los aportes, varios clientes cobrarían el premio de pionero.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-8-valorar-si-quiero.md`
  summary: 4.8b, pantalla de la valoración: tres filas de cinco estrellas vectoriales (`Painter2D`, 48 dp por estrella), «Enviar valoración» activo con al menos un criterio, «Saltar» siempre, cuenta de pasos (hostelería pasa de «2 DE 2»), TalkBack ajustable («Calidad, 3 de 5 estrellas», subir/bajar 1) y capturas `pregunta-valorar*` (claro, oscuro, 200 %); maqueta antes.
  evidence: Decisión del usuario del 30/11: la 4.8 (unos 2.600 tokens) se parte en lógica y reglas (4.8a) y pantalla (4.8b).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-8-valorar-si-quiero.md`
  summary: Si el lote de la valoración (o del aporte) falla después de los 8 s, `Valorado`/`AporteCreado` ya se lanzaron; la 4.11 (monedas) debe decidir cómo deshacerlo.
  evidence: `ServicioAportes.Valorar` da por buena la valoración al pasar la espera y no observa el fallo tardío; daño real solo cuando la 4.11 escuche esos eventos (sin verificar).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-8b-pantalla-de-la-valoracion.md`
  summary: TalkBack no lee la cabecera «PASO 3 DE 3» en el paso de valorar (los demás pasos sí); decidir con el usuario si se añade antes del título.
  evidence: `DeclararValorar` no declara `vista.Cabecera`, y el orden congelado del spec 4.8b no la incluye.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-9-mi-aporte-llega-aunque-no-tenga-conexion-y-lo-ven-todos.md`
  summary: «Lo ven todos» (FR36): escuchar en tiempo real `lugares/<id>/aportes` de la ficha abierta y los lugares visibles (máx. 30, últimos 6 meses) y mezclarlos en `FuentesPrecio`; va con la 4.10.
  evidence: Decisión del usuario del 01/12: sin la regla de cálculo de la 4.10 no hay qué precio enseñar.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-9-mi-aporte-llega-aunque-no-tenga-conexion-y-lo-ven-todos.md`
  summary: 4.9b, reinicio con aportes en cola: al tener sesión de cliente, escuchar `usuarios/<uid>/aportes` con metadatos (`EscucharColeccion` con `MetadataChanges.Include` opcional en `IAlmacen`/`AccesoFirestore`/`AlmacenFirestore`, simulación en `AlmacenEnMemoria`; `IAportes.EscucharPendientes`); los documentos con `HasPendingWrites` entran en `Pendientes`; al confirmarse, toast «Tu precio ya está publicado»; si desaparecen sin confirmarse, «No se pudo enviar tu precio. Puedes repetirlo desde €».
  evidence: Decisión del usuario del 01/12: la 4.9 (unos 2.100 tokens) se parte en avisos con la app abierta (4.9a) y reinicio (4.9b).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-9-mi-aporte-llega-aunque-no-tenga-conexion-y-lo-ven-todos.md`
  summary: Si al vencer la espera del aporte se abre otra pregunta pendiente, `Seguir` cambia el flujo y no sale ni el «¡Gracias…!» ni el «Se enviará…» (el de publicado sí llega luego).
  evidence: `ServicioAportes.EnviarPrecio` llama a `Seguir()` cuando hay otra visita abierta; ya pasaba antes de la 4.9 con el agradecimiento normal.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-9-mi-aporte-llega-aunque-no-tenga-conexion-y-lo-ven-todos.md`
  summary: Comprobar en el móvil (modo avión) si un lote ya confirmado cuya respuesta se perdió puede volver como `SinPermiso`; entonces la app diría «la visita ha caducado» con el precio publicado.
  evidence: Sin verificar (maybe-false); las reglas rechazan una segunda escritura de `aporteId` en la visita.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-9-mi-aporte-llega-aunque-no-tenga-conexion-y-lo-ven-todos.md`
  summary: Prueba de que la pantalla destruida no recibe avisos de aportes (`OnDestroy` por reflexión, como `PruebasCuentas.Destruir`).
  evidence: Hueco de verificación; `PantallaMapa` solo se destruye al cerrar la app.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-9b-aportes-en-cola-tras-reiniciar.md`
  summary: La escucha de `usuarios/<uid>/aportes` (4.9b) lee toda la colección privada en cada arranque; limitarla a las copias de los últimos 7 días (nada más antiguo puede seguir en cola) o pararla cuando no quede nada por enviar.
  evidence: Revisión de la 4.9b: la colección crece con cada aporte y cada arranque la lee entera.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-10-mandan-los-clientes.md`
  summary: 4.10b, leer los aportes en tiempo real: escuchar `lugares/<id>/aportes` de la ficha abierta y de los lugares visibles (máx. 30, los más cercanos al centro; filtro de 6 meses en el cliente si `IAlmacen` no admite consultas), convertirlos a `AportePrecio`, rehacer el `Lugar` con sus `FuentesPrecio` al leer (nada se guarda), refrescar la ficha abierta (`FichaLugar.Abrir`) y el resumen de los marcadores (`MarcadorLugar` hoy inmutable); decidir dónde se ven los tramos de `gasto-persona` (ningún concepto de `lugares.json` se llama así). Incluye «lo ven todos» de la 4.9 y la prueba de que el precio calculado nunca se escribe.
  evidence: Decisión del usuario del 01/12: la 4.10 se parte en cálculo (4.10a), leer en tiempo real (4.10b) y pastillas (4.10c).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-10-mandan-los-clientes.md`
  summary: 4.10c, pastillas en «otro precio»: hasta 3 importes más repetidos de ese concepto en los aportes públicos de los últimos 6 meses; tocar una pone la regla ahí (FR25); maqueta antes.
  evidence: Decisión del usuario del 01/12 (viene de la 4.5, 30/11).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-10-mandan-los-clientes.md`
  summary: Decidir con el usuario si un precio oficial (declarado o web) más nuevo que todos los aportes debe ganar a los clientes (hoy, con ≥ 3 aportes en 183 días, mandan siempre los clientes y la ficha puede mostrar «Antiguo» aunque el negocio declarara ayer).
  evidence: Revisión de la 4.10a (medium): el spec aprobado dice que los clientes sustituyen siempre a lo oficial.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-10-mandan-los-clientes.md`
  summary: Prueba de la ficha con un precio de clientes («Según N clientes» y su anuncio de TalkBack) cuando la 4.10b meta los aportes en `FuentesPrecio`.
  evidence: Hueco de verificación de la 4.10a; hoy ningún camino real rellena `FuentesPrecio.Aportes`.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-10-oficial-mas-nuevo-gana.md`
  summary: Para «gana lo oficial más nuevo», la web usa su fecha de consulta: una web releída con el mismo precio taparía a los clientes; decidir si la web solo cuenta cuando su importe cambia (o guardar la fecha del cambio).
  evidence: Revisión del cambio (medium, producto); la pregunta sobre el precio oficial más nuevo ya la respondió el usuario el 01/12 (gana lo oficial).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-10-oficial-mas-nuevo-gana.md`
  summary: DECIDIDO (usuario, 01/12): la web solo cuenta como «más nueva» que los aportes cuando cambia su importe; guardar en los datos de la web la fecha del último cambio de precio (`PrecioWeb` con fecha de cambio; si falta, la de consulta) y usarla en `CalculadoraPrecio.Calcular` para comparar con los aportes (la frescura sigue con la fecha de consulta). Hacerlo cuando se vuelvan a leer las webs (hoy los datos van fijos en la app).
  evidence: Ejemplo: web 15 € en enero, tres clientes 18 € en febrero, la web releída en marzo sigue en 15 € → hoy ganaría la web; con la decisión siguen mandando los clientes.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-10b-leer-los-aportes-en-tiempo-real.md`
  summary: Las escuchas de `lugares/<id>/aportes` (4.10b) bajan todo el historial (sin filtro de 183 días ni límite) y no tienen margen: al mover el mapa cerca del puesto 30 se paran y arrancan; añadir consultas a `IAlmacen` y un margen antes de parar.
  evidence: Revisión de la 4.10b (coste de lecturas de Firestore y parpadeo del marcador).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-10b-leer-los-aportes-en-tiempo-real.md`
  summary: Comprobar en el móvil si, al cerrar sesión o borrar la cuenta (`OlvidarCopia` → `TerminateAsync`), las escuchas de aportes públicos se quedan mudas con precios viejos; si es así, volver a escuchar al cambiar la sesión.
  evidence: Sin verificar (maybe-false); riesgo señalado por el implementador.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-11-ganar-monedas-xp-y-subir-de-nivel.md`
  summary: 4.11b, pantalla: el agradecimiento pasa a pantalla de recompensa (moneda «+N» que sube y se desvanece, sin animación con «reducir animaciones»; «+N XP», barra del nivel, «¡Pionero!», «¡Subes a nivel N!», «Se sumará al enviarse» sin conexión, «Volver al mapa», TalkBack «Has ganado N monedas y N puntos de experiencia») y anillo de nivel con insignia en el avatar de la cápsula y del perfil (sin cuenta o negocio, sin anillo); maqueta antes (UX-DR11, UX-DR12, UX-DR19).
  evidence: Decisión del usuario del 01/12: la 4.11 se parte en lógica (4.11a) y pantalla (4.11b).

- source_spec: none
  summary: 4.11c, anillo de nivel con insignia en el avatar de la cápsula y del perfil (anillo de XP sin animar con «reducir animaciones»; sin cuenta o con cuenta de negocio, sin anillo); maqueta antes (UX-DR12).
  evidence: Decisión del usuario del 02/12: la 4.11b se parte en pantalla de recompensa (4.11b) y anillo del avatar (4.11c).

- source_spec: `_bmad-output/implementation-artifacts/spec-4-11c-anillo-de-nivel-en-el-avatar.md`
  summary: En la captura de PC las filas del perfil salen vacías (sin textos) y la cápsula sin el texto «Buscar…»; ya pasa antes de la 4.11c (captura `-solo Perfil,Cuenta` de `d57e415`), así que es de la captura o de una historia anterior.
  evidence: Comparación del 02/12: misma captura con los cambios de la 4.11c apartados; las filas siguen en blanco. Por averiguar si también pasa en el móvil o solo al dibujar a textura (cambio de `CapturaPruebas.Capturar` de la 3.6).

- source_spec: `_bmad-output/implementation-artifacts/spec-5-1-comprar-y-equipar-cosmeticos-en-la-tienda.md`
  summary: 5.1b, pantalla de la tienda: entrada «Tienda» en el perfil y botón secundario «Ir a la tienda» en la recompensa; saldo arriba; tarjetas con vista previa dibujada, nombre, precio con moneda y estado (Equipado desactivado, «Equipar», «Comprar · 150», desactivado «Te faltan N monedas»); confirmación «¿Comprar Dorada por 150 monedas?»; toast si se rechaza; negocio o sin cuenta no la ven; TalkBack «Dorada, cosmético de posición, 150 monedas, te faltan 40 monedas, desactivado»; captura `tienda`; maqueta antes (UX-DR12, UX-DR16, `key-perfil-tienda.html`).
  evidence: Decisión del usuario del 02/12: la 5.1 (~2.600 tokens) se parte en lógica y reglas (5.1a) y pantalla (5.1b).

- source_spec: `_bmad-output/implementation-artifacts/spec-5-2-ver-mis-cosmeticos-en-el-mapa.md`
  summary: Añadir `PruebasCosmeticosMapa` (y `PruebasFlechaYSenal|PruebasRutas`) al filtro de pruebas de la épica 5 en CLAUDE.md.
  evidence: Es una clase propia, no parcial de las del filtro; sin ella sus pruebas no corren durante la épica (revisión de la 5.2).

- source_spec: `spec-5-4-mi-reputacion.md`
  summary: Reputación e inflado del contador `aportes`: un cliente con la app modificada puede crear visitas con `lugarId` inventado y aportar a cada una (hasta 20 aportes → «Experta») sin haber ido; ya valía para monedas y XP (4.11). Decidir antes de la 7.x (que pesará avisos con la reputación): aceptarlo como límite del TFG (sin servidor que verifique la visita) o exigir un tiempo mínimo entre visita y aporte.
  evidence: revisión de reglas con Opus (02/12): `visitaValida` solo exige forma y `esCliente()`; los lugares no están en Firestore, así que `exists(/lugares/…)` no sirve; `visitaConsumida` solo pide `creado <= request.time`. Un mínimo de tiempo lo frena poco (se crean todas a la vez y se consumen tras esperar).

- source_spec: `spec-5-4-mi-reputacion.md`
  summary: Pantalla de recompensa al 200 % con 360 dp: «Nivel 4» necesita 38,4 dp de alto y tiene 28,0 (2 fallos de texto cortado en la fila Nivel/XP de la 4.11b); la tarjeta de reputación no falla.
  evidence: la captura `reputacion-recompensa-200` de la 5.4 comprueba 360 dp por primera vez; la fila viene de la 4.11b y no se tocó. Arreglo probable en el USS de esa fila.
- source_spec: `spec-5-5-sonidos-de-recompensa.md`
  summary: Probar en el móvil con y sin silencio los tres sonidos; decidir si la llegada debe sonar con el móvil bloqueado (`AlSegundoPlano`) y si el jingle choca con la voz «Has llegado».
  evidence: Revisión de la 5.5 (02/12), capas edge-case y blind; `PuenteSilencio` (JNI) solo se ejecuta en Android.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-ver-mi-actividad.md`
  summary: Distinguir un fallo de lectura de «Aún no has aportado precios» en «Tu actividad» (hoy `Leido` pasa a true y se ve el vacío).
  evidence: `ServicioActividad.Llegan` marca `Leido` en el error sin guardar el fallo; sin conexión responde la caché, así que solo pasa con un error real de Firestore (raro).
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-ver-mi-actividad.md`
  summary: Devolver el foco de TalkBack al botón de pendientes al cerrar la hoja de pregunta abierta desde «Tu actividad».
  evidence: `PantallaMapaPreguntas.cs:381` no pide foco si `vistaActividad != null` y nada lo devuelve al cerrar la actividad.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-ver-mi-actividad.md`
  summary: Pruebas de reglas para `tipo` nulo o de mapa y para copias privadas antiguas sin `tipo` al actualizarlas; hacer las pruebas de fecha de la actividad independientes de la hora local.
  evidence: `aportes.test.js` solo cubre texto válido, desconocido, numérico, público y tramo; las pruebas de pantalla usan `DateTime.UtcNow` contra el día local.

- source_spec: `_bmad-output/implementation-artifacts/spec-7-1-avisar-de-que-un-precio-esta-mal.md`
  summary: Las copias privadas de avisos (como las de aportes y valoraciones) no se borran con la cuenta: `DocumentosDe` no las lista; hay que escucharlas o listarlas y borrarlas tras `usuarios/<uid>`.
  evidence: Fase 1 de la 7.1 (02/12): `ServicioCuentas.DocumentosDe` solo recibe favoritos y visitas.

- source_spec: `_bmad-output/implementation-artifacts/spec-7-2-precios-en-revision-que-se-confirman-al-llegar.md`
  summary: Una sola persona puede sumar el peso 3 de «en revisión» avisando tres días distintos del mismo concepto (un aviso por usuario, concepto y día, y anónimo). Límite aceptado del TFG; revisar si se cambia a un aviso por usuario y concepto hasta el siguiente aporte.
  evidence: Revisión de la 7.2 (02/12).


- source_spec: `_bmad-output/implementation-artifacts/spec-8-1-reclamar-y-verificar-mi-local.md`
  summary: Historia 8.1b: `ServicioNegocio`/`INegocio`/`NegocioFirestore` y `Propiedad` (Dominio), correo verificado en `UsuarioCuenta` (`EmailVerified`) con «Reenviar enlace» (`SendEmailVerificationBeforeUpdatingEmail`, UX-DR16), hoja de reclamar con sus mensajes (verificada, correo distinto con `c***@dominio`, sin correo público, ya reclamado), «¿Es tu negocio?» en la ficha (cuenta cliente: explica y ofrece cerrar sesión), sin «¿Es tu negocio?» con propiedad verificada, `propiedad` en `ServicioCuentas.DocumentosDe` al borrar la cuenta; maqueta antes; pruebas `PruebasNegocio`.
  evidence: Partida por el usuario el 02/12 al empezar la épica 8: la 8.1a es solo servidor (sembrado y reglas), `UsuarioCuenta` aún no guarda si el correo está verificado.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-1-reclamar-y-verificar-mi-local.md`
  summary: Un `pendiente` ajeno bloquea al dueño real (okupa) y `contactosLugares` se puede leer con cualquier sesión; decidir antes de publicar la app si basta la consola o se limita (p. ej. un pendiente por cuenta) y mencionar los correos de negocios en la privacidad.
  evidence: Revisión de la 8.1a (02/12): lo fija el spec, riesgo aceptado para el TFG.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-1-reclamar-y-verificar-mi-local.md`
  summary: Prueba del sembrado con más de 500 contactos (varios lotes), pasando una ruta de lugares alterna a `sembrar()`.
  evidence: Revisión de la 8.1a (02/12): solo se prueba con 2 contactos.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-1b-servicio-de-propiedad-y-correo-verificado.md`
  summary: Historia 8.1c (pantalla, sustituye a la parte de pantalla de la entrada de la 8.1b): `HojaReclamar` con los mensajes (verificada «¡Listo! Ya puedes gestionar X.», correo distinto con el contacto enmascarado, sin correo público «Revisaremos tu solicitud a mano en unos días», ya reclamado, sin verificar con «Reenviar enlace» y «Ya lo he verificado»), «¿Es tu negocio?»/«Reclamar este local» en la ficha (cuenta cliente: explica y ofrece cerrar sesión; con propiedad verificada no sale), parcial `PantallaMapaNegocio`, textos `negocio.*`; maqueta antes y capturas.
  evidence: Partida por el usuario el 02/12: la 8.1b es solo lógica (`ServicioNegocio`, correo verificado, borrado con la cuenta).

- source_spec: `_bmad-output/implementation-artifacts/spec-8-1b-servicio-de-propiedad-y-correo-verificado.md`
  summary: En la 8.1c, la pantalla debe llamar a `ICuentas.Recargar` antes de `Reclamar`/`Promover` («Ya lo he verificado»), porque el servicio no recarga solo; y una `propiedad` escrita sin espejo `locales` (cliente trucado) quedaría huérfana al borrar la cuenta (valorar exigir el espejo en las reglas de `propiedad`).
  evidence: Revisión de la 8.1b (02/12).

- source_spec: `_bmad-output/implementation-artifacts/spec-8-1c-hoja-de-reclamar-mi-local.md`
  summary: Comprobaciones de solapes al 200 % del paso «Correo» (con error) y del enlace al pie solo viven en la rutina de captura `Negocio`; valorar pasarlas a EditMode.
  evidence: Revisión de la 8.1c (03/12).

- source_spec: `_bmad-output/implementation-artifacts/spec-8-2-dar-de-alta-un-local-nuevo.md`
  summary: Historia 8.2b (pantalla): formulario de alta (nombre, tipo por plantilla, ubicación con buscador 2.3 / «Usar mi posición» / punto libre 2.5, dirección, correo; errores junto a cada campo), entrada «Dar de alta mi local» en el perfil solo para negocio, etiqueta «Pendiente de verificar» en la ficha y marcador con el logo de su tipo; maqueta antes y captura `Alta`.
  evidence: Partida por el usuario el 03/12: la 8.2a es solo lógica (`ReglaAlta`, reglas con tope 1, `ServicioAltas`/`LugaresFirestore`, mezcla en `ServicioLugares`).

- source_spec: `_bmad-output/implementation-artifacts/spec-8-2-dar-de-alta-un-local-nuevo.md`
  summary: En la 8.2b, mostrar un toast cuando `ServicioAltas.Rechazada` salte (alta en cola rechazada) y distinguir `SinPermiso` de «Ya diste de alta un local» (hoy todo SinPermiso sale como `TopeAlcanzado`).
  evidence: Revisión de la 8.2a (03/12): nadie escucha `Rechazada` en pantalla.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-2-dar-de-alta-un-local-nuevo.md`
  summary: Antes de publicar la app: moderación de altas (el lugar se ve a todos desde el primer momento, aunque la propiedad esté pendiente) y decidir si el correo del alta debe coincidir con el verificado de la cuenta.
  evidence: Revisión de la 8.2a (03/12): lo fija el spec; riesgo de abuso aceptado para el TFG.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-2-dar-de-alta-un-local-nuevo.md`
  summary: Ficha, favoritos o vigilancia abiertos de un alta que se quita (rechazo tardío o cierre de sesión) no se cierran; y `Reglas_IgualQueReglaAlta` no compara la regex del correo ni la del id.
  evidence: Revisión de la 8.2a (03/12): casos raros, sin daño demostrado.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-2-dar-de-alta-un-local-nuevo.md`
  summary: Si falla el borrado del local al borrar la cuenta, `Restaurar` no repone `altas`/`altaId` y esa cuenta podría dar otra alta (resquicio de rehacer la cuenta, aceptado como en la 4.1); además, probar que `SincronizarAltas` cuando las altas ya están cargadas antes de crear la capa no duplica marcadores, y que un alta cuyos datos cambian refresca su marcador.
  evidence: Revisión de la 8.2a, ronda 2 (03/12): casos raros, sin daño demostrado.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-2-dar-de-alta-un-local-nuevo.md`
  summary: Un alta en cola rechazada tras cerrar la app no avisa (como 4.9b, `EscucharPendientes`), y al borrar un local quedan favoritos y vigilados de otros apuntando a su id.
  evidence: Revisión de la 8.2a, ronda 2 (03/12): se resuelve con el toast de la 8.2b.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-2b-pantalla-de-alta-de-un-local.md`
  summary: Revisar en TalkBack real la hoja de alta: etiqueta repetida entre el campo de búsqueda y el botón «Buscar dirección», campos de dirección y búsqueda sin pista; y `esperandoPosicionAlta` que sigue activo si se rechaza el permiso de ubicación.
  evidence: Revisión de la 8.2b (03/12): sin daño demostrado, solo comprobable en el móvil.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-2b-pantalla-de-alta-de-un-local.md`
  summary: Pruebas de la 8.2b pendientes: búsqueda de direcciones con fallo y sin resultados, prueba sin espera real de 1 s, y rutina de captura `AltaLocal` que deja un alta creada en el almacén de captura; casos raros: alta abierta con una ruta activa, `centrarAlAbrir`/buscador al volver de «Elegir en el mapa», «¿Es tu negocio?» visible en un alta ajena pendiente.
  evidence: Revisión de la 8.2b (03/12): riesgo bajo.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-declarar-mis-precios-y-variantes.md`
  summary: Probar en el móvil sin conexión que un precio declarado en cola se ve al instante (el sello `actualizado` del servidor llega null mientras está pendiente y el lector lo descarta); y añadir una prueba de `Arranque` que compruebe que `cuentas.Declaraciones` queda creado.
  evidence: Revisión de la 8.3 (03/12): sin evidencia en pruebas; el cableado y el sello pendiente solo se ven en el móvil.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-declarar-mis-precios-y-variantes.md`
  summary: Endurecer las declaraciones: tope de conceptos por local, reglas que prohíban claves que no corresponden al tipo de condición y ids de variante repetidos, y que `conceptoId` sea el slug del nombre; texto localizado para las iniciales de los días y «24:00».
  evidence: Revisión de la 8.3 (03/12): solo escribe el dueño verificado; riesgo bajo.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-4-publicar-ofertas.md`
  summary: Un solo cliente puede quitar una oferta avisando tres días distintos (los avisos públicos no llevan autor).
  evidence: `ReglaOferta.Caducadas` cuenta avisos y la copia privada es una por usuario y día; sin uid público no se distingue. Decidir si se acepta o se pesa por reputación antes de publicar.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-4-publicar-ofertas.md`
  summary: Las ofertas de un local no se borran al borrar la cuenta del dueño o su alta.
  evidence: `DocumentosDe`/`ServicioAltas.Documentos` solo incluyen `lugares/<id>`; `lugares/<id>/ofertas/*` queda público sin dueño verificado que pueda borrarlo (igual que las declaraciones de la 8.3).
- source_spec: `_bmad-output/implementation-artifacts/spec-8-4-publicar-ofertas.md`
  summary: Comprobar en el móvil que el «%» sale en marcadores de altas creadas con la oferta ya cargada.
  evidence: `PonerOfertaMarcador` solo se llama desde `AlCambiarAportes`; los marcadores persisten, así que probablemente no pasa, pero no se ha demostrado.

- source_spec: `spec-8-5-mi-panel-de-negocio.md`
  summary: El panel «Mi negocio» sigue en «Pendiente» si el dueño verifica el correo con el panel abierto, hasta cerrarlo y reabrirlo (recargar el usuario y volver a leer al volver a la app).
  evidence: Hallazgo del Edge Case Hunter (fila 11 del Review Triage Log), real pero de gravedad baja; se arregla solo al reabrir.


## Cambio 6 «Añadir un sitio» (revisión 06/12/2026)
- Premio por sitio confirmado con cuentas desechables (dos «sí» de cuentas Nuevas): decidir antes de publicar (antigüedad mínima o reputación para votar).
- Voto en cola rechazado más tarde: la ficha sigue diciendo «Gracias, ya votaste» (falta un `Rechazada` de votos).
- Sin sesión no se ven los sitios (`ServicioSitios` solo escucha con `uid`): decidir si se lee sin cuenta.
- `dia` del tope lo manda el cliente (reloj desviado o alta en cola tras medianoche UTC): usar hora del servidor.
- Limpieza de la 8.2: `soloNegocio` anulado en el panel, `ReglaAlta` con correo, `alta.seccion`.
- Probar en el móvil con las reglas publicadas (reglas de `lugares`, `votos`, `sitios`, `sitiosDia` sin publicar el 06/12 al cerrar).

- source_spec: `_bmad-output/implementation-artifacts/spec-creditos-del-mapa-tras-una-i.md`
  summary: El texto de créditos del mapa no enlaza a openstreetmap.org/copyright.
  evidence: Las pautas de atribución de OpenStreetMap recomiendan el enlace; ya faltaba antes de recoger el texto tras la «i».
