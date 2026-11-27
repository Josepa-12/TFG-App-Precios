---
title: 'Historia 4.3, parte 2: botón €, lista de pendientes y hoja «Pregunta»'
type: 'feature'
created: '2026-11-26'
status: 'done'
baseline_commit: 'a5f671cbc48338a4c6273b0404dd27bc793b6fd1'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-4-3-la-pregunta-llega-una-hora-despues-o-la-retomo-con-el-boton.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La 4.3a ya sabe qué visitas están pendientes y cuándo abrir su pregunta, pero no se ve nada: falta el botón € para retomarlas y la hoja de la pregunta (FR23, FR29, UX-DR6).

**Approach:** Maqueta elegida, **opción B** (https://claude.ai/artifact/87BEiB2sAbbTFDKrwjNtCR): botón € redondo suelto abajo a la derecha, encima de la cápsula del buscador; con pendientes, amarillo (`reward`) con punto rojo y número; sin ellas, cristal y desactivado. Una pendiente → abre su pregunta; varias → hoja «Preguntas pendientes» para elegir. Hoja «Pregunta» (esqueleto) con el lugar y «Más tarde»; los pasos son la 4.4.

## Boundaries & Constraints

**Always:**
- **Botón €** (56 dp, como la maqueta B): `--color-reward` con borde `reward-edge` y «€» en `reward-ink`; punto `--color-danger` con borde blanco (en oscuro, el del fondo) y el número (más de 9 → «9+»). Sin pendientes: cristal, «€» gris, desactivado. Solo clientes con sesión; si no, no se ve. Se oculta cuando no se ve la cápsula (ficha abierta, ruta, eligiendo ruta) y cuando la hoja del buscador no está plegada. La atribución del mapa sube por encima del botón.
- **TalkBack:** «Preguntas pendientes, N» / «Sin preguntas pendientes, desactivado».
- **Una pendiente:** `ServicioVisitas.AbrirPregunta(id)`. **Varias:** hoja inferior «Preguntas pendientes» con subtítulo «Elige un sitio para contarnos cuánto pagaste.», X para cerrar y una fila por visita (color de su plantilla, nombre del lugar, «Hoy, 17:30» / «Ayer, 20:40» en hora local · tipo) y la nota «Las preguntas caducan 24 horas después de la visita.»; al tocar una fila se cierra la lista y se abre su pregunta. La lista se actualiza si cambian las pendientes (si se queda vacía, se cierra).
- **Hoja «Pregunta»:** se abre cuando `ServicioVisitas.PreguntaAbierta` deja de ser null (por el botón, la lista o la notificación tocada) y se cierra cuando vuelve a null. Lleva «Visita de hoy, 17:30», «¿Qué tal en <lugar>?», «Cuéntanos cuánto pagaste y gana monedas.» y el botón «Más tarde» (`MasTarde()`). Atrás o tocar fuera = «Más tarde».
- **Modales:** las dos hojas son modales para TalkBack (`Exclusivo`), entran en `ModalUbicacionAbierta` y en `Atras()` (por encima del buscador), pliegan el buscador al abrirse y respetan «reducir animaciones».
- Textos en Localization (claves nuevas en `ClavesTexto`).
- **Captura** `Preguntas` (añadir a `-solo`): botón con 1 y con 3 pendientes, lista y hoja, en claro y oscuro, y la lista al 200 %.

**Decisiones (26/11):**
- Opción B de la maqueta (usuario).
- La hoja no lleva el botón «Empezar» desactivado ni el recuadro de la maqueta (agente: serían controles sin función); la 4.4 añade los pasos.

**Never:** sin los pasos de la pregunta (4.4); sin sonido; sin tocar la lógica de `ServicioVisitas` salvo lo imprescindible para la vista.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Ninguna | Cliente sin pendientes | € desactivado, sin punto |
| Una | 1 pendiente, toque en € | Se abre su hoja «Pregunta» |
| Varias | 3 pendientes, toque en € | Lista con 3 filas; tocar una abre su pregunta |
| Más de 9 | 12 pendientes | Punto «9+» |
| Más tarde | Hoja abierta, «Más tarde» o atrás | Se cierra; la visita sigue en el €  |
| Notificación | `PreguntaAbierta` cambia desde la notificación | Se abre la hoja |
| Negocio / sin sesión | — | Sin botón € |
| Ficha o ruta | Ficha abierta o navegando | € oculto |
| TalkBack | Con 2 / sin pendientes | «Preguntas pendientes, 2» / «Sin preguntas pendientes, desactivado» |

</frozen-after-approval>

## Code Map

- `Scripts/Aplicacion/ServicioVisitas.cs` -- `Pendientes` (l.60, `IReadOnlyList<Visita>`, la más reciente primero) + `PendientesCambiadas` (l.62); `PreguntaAbierta` (l.54) + `PreguntaCambiada` (l.56); `AbrirPregunta(id)` l.258, `MasTarde()` l.268. `Visita`: `LugarId`, `Creado` (UTC), `Id`.
- `Scripts/Aplicacion/ServicioLugares.cs` -- `Buscar(id)` l.45 → `Lugar` (`Nombre`, `Tipo`, `Plantilla`). `PantallaMapa` no lo guarda: guardarlo como hace `PantallaMapaFavoritos.cs:10-13`.
- `Scripts/Aplicacion/ServicioCuentas.cs` -- `EsCliente` l.108, `TipoCambiado` l.117, `SesionCambiada` l.175, `Visitas` l.54.
- `Scripts/UI/BotonRedondo.cs` -- 48 dp, `Icono` (l.7) sin Euro, dibujo con `Painter2D` (l.56). El «€» vectorial existe en `MarcadorLugar.DibujarEuro` (l.171): reutilizarlo como `Icono.Euro`. El botón € va en una clase propia (`UI/BotonPendientes.cs`) con el punto y el estado.
- `Assets/UI/PantallaMapa.uxml` (`hueco-buscador` l.53) y `PantallaMapa.uss` -- `.buscador` l.1081, `.atribucion` l.248 colocada por `ColocarAtribucion` (`PantallaMapa.cs:1771`; con ruta `SobreLaHoja` l.3263). `HojaBuscador.ReservaInferior` l.393. Tokens `--color-reward*`, `--color-danger` (`Estilos/Tokens.uss` l.17-24, oscuro l.280-287).
- `Scripts/UI/HojaComoLlegar.cs` (+`TarjetaOpcion` l.238) -- patrón de hoja inferior con lista y X.
- Patrón de modal y parcial: `PantallaMapaFavoritos.cs:33-68` (accesibilidad `enModal`, `Exclusivo`, `ModalNuevo()` l.1757, foco; cierre con `QuitarControles`, `Reconstruir`), `PantallaMapaPerfil.cs:61-94/159` (`PlegarBuscadorPorOtraVentana` l.1750). Nueva parcial `UI/PantallaMapaPreguntas.cs` con `CrearPreguntas()` desde `Inicializar` y `OlvidarPreguntas()` en `OnDestroy`. `Atras()` l.3510-3530, `ModalUbicacionAbierta` l.802.
- `Scripts/Arranque/CapturaPruebas.cs` -- ejemplo `Favoritos()` l.3040-3130 (200 %: l.3108-3114), lista `-solo` l.325-336. La captura no crea `ServicioVisitas` (`Componer` lo crea solo con `preferenciasVisitas`, `Arranque.cs:320`): pasárselo. Visitas falsas con `almacenCaptura.Poner(ServicioVisitas.Coleccion(uid)+"/"+id, {lugarId, estado:"pendiente", creado: DateTime UTC, aporteHecho:false})`.
- Pruebas de panel: `Tests/EditMode/PruebasPerfil.cs:996-1090` (`PruebasPerfilEnPanel`: panel 1080×2400, escala 2,75, `Tocar`).

## Tasks & Acceptance

**Execution:**
- [x] `UI/BotonRedondo.cs` -- `Icono.Euro`.
- [x] `UI/BotonPendientes.cs` -- botón € de 56 dp con punto, número y desactivado.
- [x] `UI/ListaPendientes.cs`, `UI/HojaPregunta.cs` -- las dos hojas.
- [x] `UI/PantallaMapaPreguntas.cs` (+`PantallaMapa.cs`, `.uxml`, `.uss`, `Tokens.uss` si falta algo) -- montaje, visibilidad, atribución, modales, atrás y TalkBack.
- [x] `UI/ClavesTexto.cs`, `Localizacion/*.asset`, `Editor/PrepararInterfaz.cs` -- textos.
- [x] `Arranque/CapturaPruebas.cs` -- rutina `Preguntas`.
- [x] `Tests/EditMode/PruebasPreguntasEnPanel.cs` -- una prueba por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite EditMode filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y no se rompe ninguna de preguntas, visitas, buscador, favoritos, perfil ni pantalla del mapa.
- Dada la captura `-solo Preguntas`, cuando se abre, entonces el botón, la lista y la hoja se ven como en la maqueta B, sin solapes, en claro, oscuro y al 200 %.

## Spec Change Log

## Review Triage Log

| # | Hallazgo (capa) | Veredicto | Evidencia | Ruta |
|---|---|---|---|---|
| 1 | Atribución +72 y zonas ocupadas del botón sin prueba (VG) | medium | Ninguna prueba corre con el botón visible y lee `atribucion.style.bottom` ni `ZonasOcupadas` | patch |
| 2 | Cerrar la lista con Atrás, velo y X sin prueba (VG, BH) | medium | Las pruebas de la lista solo la cierran eligiendo fila, caducando o saliendo | patch |
| 3 | `ColocarBotonPreguntas` escribe estilos y `MarkDirtyRepaint` cada fotograma (VG, BH) | medium | Llamado desde `Update` sin comprobar cambios: repintado continuo en el móvil | patch |
| 4 | `EligiendoRuta` y `Numero` visible con 9+ sin prueba (VG, BH) | low | La condición está en el código pero ninguna prueba la ejercita; añadir es directo | patch |
| 5 | Comentario de `PreguntaNotificacionTitulo` desplazado a `PreguntasTitulo` (BH) | low | Las 12 constantes se insertaron entre el `<summary>` y su constante | patch |
| 6 | 72 dp de la atribución es un número mágico que depende de 56+12+margen (BH) | low | Se cambia por una constante compartida con `ColocarBotonPreguntas` | patch |
| 7 | Tocar una fila caducada (aún sin `Comprobar`) cierra la lista y no abre nada (ECH) | medium | `AbrirPregunta` devuelve false si caducó; la lista se refresca solo cada minuto | patch |
| 8 | Número del punto se sale al 200 % (BH) | medium | `EscalaFuente.Aplicar` escala todo `TextElement`; la caja es fija de 23 px | patch |
| 9 | «·» en el texto de TalkBack de cada fila (BH) | low | Se leería «punto»; corrección directa | patch |
| 10 | Claves `Preguntas*`/`Pregunta*` parecidas (BH) | low | Nombres confusos, sin daño; el arreglo es renombrar | reject |
| 11 | «Ayer» para fechas que no son hoy ni ayer, o futuras (BH, ECH) | low | Las pendientes caducan a las 24 h; solo con reloj desajustado; arreglo añade ramas | reject |
| 12 | Se muestra `LugarId` si el lugar no está cargado (BH) | low | Las visitas solo se crean para lugares del repositorio local; improbable | reject |
| 13 | La pregunta puede abrirse sobre bienvenida/tipo/cuenta (BH) | false | Sin tipo cliente `ServicioVisitas` no está activo; sobre otras modales queda encima, Atrás la atiende primero y restaura `Exclusivo` (prueba `Notificacion_SobrePerfil`) | reject |
| 14 | Foco salta al € al pasar de la lista a la pregunta (BH) | low | El último `PedirFoco` (título) gana; arreglo más que directo | reject |
| 15 | `Exclusivo` restaurado a una vista quitada si otra modal cambia con preguntas abiertas (ECH) | maybe-false | Necesitaría una modal nueva abriéndose bajo la pregunta; no se ha visto camino; sería low | reject |
| 16 | Atrás con `PreguntaVista` y sin `PreguntaAbierta` deja la hoja (ECH) | false | `PintarPregunta` está suscrito a `PreguntaCambiada` y quita la vista al volver a null | reject |
| 17 | Captura: menos de 3 lugares o lista nula, y `clearColor` sin `finally` (ECH, BH) | low | Herramienta de captura con datos fijos de Sanlúcar; improbable | reject |
| 18 | Cambios en `Capturar` afectan a todas las capturas (VG, BH) | maybe-false | Se comprobará con la captura completa al cerrar la épica; sería low | reject |
| 19 | Textos de Localization no visibles en el diff (BH) | false | Las 12 claves están en `Textos Shared Data.asset` | reject |
| 20 | CLAUDE.md sin las clases nuevas (BH) | low | Archivo de contexto de agentes: lo actualiza Claude al cerrar | defer |

## Verification

**Commands:**
- Unity por lotes con el editor cerrado: `-testFilter "PruebasPreguntas|PruebasVisitas|PruebasBuscador|PruebasCuentas|PruebasPerfil|PruebasPantallaMapa"` -- expected: todo en verde.
- `CompilarPcPruebas` y `PriceMap.exe -captura <carpeta> -solo Preguntas` (ver CLAUDE.md, limpieza tras la build de PC) -- expected: capturas sin solapes.
