---
title: 'Historia 5.2: ver mis cosméticos en el mapa'
type: 'feature'
created: '2026-12-02'
status: 'done'
baseline_commit: '29a91b8557c801056639c9c2847ea4b15d4cbd62'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-5-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Lo que el cliente equipa en la tienda (5.1) no se ve en ningún sitio: el premio no se nota (FR50, UX-DR8).

**Approach:** El mapa lee lo equipado de `ServicioProgreso` y lo aplica al momento, sin reiniciar: el cosmético de posición cambia el círculo, el cono (a pie) y la flecha (en coche); el de ruta, la línea de la ruta. Mismos colores y formas que las vistas previas de la tienda.

**Decisiones (usuario, 02/12):** La línea elegida en «Cómo llegar», antes de «Iniciar», ya lleva el cosmético de ruta. La ruta aproximada (sin conexión) sigue con sus colores suaves, con cualquier cosmético. Aspecto: maqueta https://claude.ai/artifact/QmWyes9E6f567M7URXSr16 — posición dorada/neón (a pie círculo y cono; en coche flecha sobre el disco blanco, neón con halo), ruta dorada con borde dorado oscuro y **discontinua opción B: cada trazo con el borde de la clásica** (la vista previa de la tienda pasa a tener borde para coincidir).

## Boundaries & Constraints

**Always:** Se aplica al cambiar `ServicioProgreso.Cambiado` (equipar, otro dispositivo, rechazo) y al cambiar de sesión; sin sesión, negocio o algo no comprado → clásicas. Dorada: `--color-cosmetico-dorado`/`-borde`; neón: `--color-cosmetico-neon` con halo `--color-cosmetico-neon-brillo`; el disco blanco y la sombra siguen. Atenuado sin señal y tema claro/oscuro igual que hoy. La discontinua mantiene el ancho de la ruta (9 m o 6 dp) y trazos proporcionales a él (trazo ≈ 1,17 × ancho, hueco ≈ 0,83 × ancho), recalculados con el zoom como hoy. Alternativas no elegidas: como hoy. `IMapa` crece solo con miembros con cuerpo por defecto.

**Never:** Cambiar la tienda (salvo el borde de la vista previa discontinua), la compra, las reglas ni el catálogo. Animar el cosmético. Tocar la lógica de navegación, seguimiento o rumbo.

## I/O & Edge-Case Matrix

| Escenario | Estado | Resultado |
|-----------|--------|-----------|
| Posición dorada a pie | equipada `posicion/dorada` | Círculo y cono dorados |
| Posición neón en coche | equipada `posicion/neon`, navegando en coche | Flecha neón con halo sobre el disco blanco |
| Ruta dorada | equipada `ruta/dorada`, navegando | Línea dorada con borde dorado oscuro |
| Ruta discontinua | equipada `ruta/discontinua`, navegando | Trazos del color de la ruta, cada uno con su borde |
| Cómo llegar | ruta dorada, eligiendo antes de «Iniciar» | La elegida ya dorada; las alternativas como hoy |
| Aproximada | ruta dorada, sin conexión | Colores suaves de la aproximada |
| Equipar con el mapa delante | cambia lo equipado | Se ve al momento, sin reiniciar |
| Cerrar sesión / negocio | — | Clásicas |
| Sin señal | posición dorada | Atenuado como hoy, sigue dorada |
| Cambio de tema | ruta dorada | Recolorea como hoy |

</frozen-after-approval>

## Code Map

- `UI/MarcadorPosicion.cs` -- hijos `Cono` (Painter2D `DibujarCono` l.190, `resolvedStyle.color`), `Punto`, `Disco`, `Flecha` (`DibujarFlecha` l.208); `Actualizar` l.106-173 (sin señal: a pie 40 %, en coche disco 70 % + `ClaseSinSenal`); `Repintar()` l.183. Añadir `PonerAspecto(string id)` → clase `marcador-posicion--dorada|--neon` en la raíz + `Repintar()`; halo neón como capa propia.
- `UI/PantallaMapa.uss` l.357-428 (colores del marcador) y `UI/Estilos/Tokens.uss` l.52-58, 267-272, 361-362 (tokens de posición y cosméticos).
- `Vectorial/MapaVectorial.cs` -- `MostrarRuta` l.356 → `ConstruirRuta` l.492 (borde + relleno ×0,78 con `Linea` l.823, sin UV); `MaterialesRuta` l.519; `ColorearRuta` l.550 (`PaletaMapa` `ruta/rutaBorde`, aproximada `rutaAproximada*`); `Update` l.618-621 (recolor por tema, rehace al cambiar el ancho > 10 %); `AnchoRutaMetros` l.468. Discontinua: trocear en C# por metros acumulados y llamar a `Linea` solo en los trazos (sin shader nuevo). Internos de prueba: `ObjetoRuta`, `MaterialRuta`, `MaterialBordeRuta`, `ColorearRutaAhora` l.346-361.
- `Vectorial/PaletaMapa.cs` l.12-20 -- añadir dorado de ruta (mismos hex que los tokens: `#E3B23C`/`#A87A12`).
- `Aplicacion/IMapa.cs` l.86-96 -- `PonerAspectoRuta(string id) { }` con cuerpo por defecto (hay ~30 dobles).
- `UI/PantallaMapaPerfil.cs` l.257-280 `SeguirProgresoAvatar` -- patrón para escuchar `cuentas.Progreso.Cambiado` (la instancia puede cambiar; se suelta en l.52). Nuevo parcial `UI/PantallaMapaCosmeticos.cs`: lee `Equipados`, aplica al marcador y a `mapa.PonerAspectoRuta`.
- `UI/PantallaTienda.cs` `VistaPreviaCosmetico` l.459-584 -- referencia de formas; la discontinua (l.553-577, hoy sin borde, `Butt`, trazo 7 / hueco 5 con grosor 6) pasa a llevar borde `--vista-ruta-borde` como en el mapa.
- Pruebas: `PruebasFlechaYSenal.cs` (l.573, 607, 620, 680), `PruebasRutas.cs` (l.2252, 2305), `PruebasRutaAproximada.cs` l.792. Capturas: `CapturaPruebas.NavegacionFlecha` l.1365 / `NavegacionSigue` l.1270 + cuenta con equipados como en `Tienda()` l.3559.

## Tasks & Acceptance

**Execution:**
- [x] `UI/MarcadorPosicion.cs` + `PantallaMapa.uss` -- aspecto por cosmético (círculo, cono, flecha, halo neón).
- [x] `Aplicacion/IMapa.cs` + `Vectorial/MapaVectorial.cs` + `PaletaMapa.cs` -- `PonerAspectoRuta`: dorada (colores) y discontinua (trazos).
- [x] `UI/PantallaMapaCosmeticos.cs` (+ enganches en `PantallaMapa`) -- escucha el progreso y la sesión y aplica.
- [x] `UI/PantallaTienda.cs` -- borde en la vista previa discontinua.
- [x] `Tests/EditMode/PruebasCosmeticosMapa.cs` -- una prueba por fila de la matriz.
- [x] `Arranque/CapturaPruebas.cs` -- rutina `Cosmeticos`: `cosmetico-pie(-oscuro)`, `cosmetico-coche(-oscuro)`, `cosmetico-ruta-dorada`, `cosmetico-ruta-discontinua(-oscuro)`.

**Acceptance Criteria:**
- Given un cliente navegando con la ruta clásica, when equipa la discontinua desde otro dispositivo, then la línea pasa a trazos sin quitar ni recalcular la ruta.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasCosmeticosMapa|PruebasFlechaYSenal|PruebasRutas|PruebasRutaAproximada|PruebasComoLlegar|PruebasTienda|PruebasCuentas|PruebasArranque"` -- expected: todo en verde.
- Build de PC y `PriceMap.exe -captura <carpeta> -solo Cosmeticos` -- expected: capturas claro y oscuro, sin errores.

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
|---|------|----------|-----------|------|-----------|
| 1 | blind | Navegando, los trazos se desplazan con el usuario (el patrón se cuenta desde el primer punto, que es la posición proyectada) y el final de la ruta pierde el borde | high | patch | `PantallaMapa` l.2400/2980 redibuja con `PuntosRestantes` en cada avance; se ancla el patrón al destino (fijo), con el último trazo entero. |
| 2 | (al verificar) | Con la discontinua, la ruta aproximada sale a trazos | medium | patch | La decisión del usuario era que la aproximada «se sigue viendo como hoy»; `ConstruirRuta` no miraba `rutaAproximada`. |
| 3 | blind | Sin señal en coche, el halo neón no se atenúa con el disco | low | patch | «Atenuado sin señal igual que hoy»; misma opacidad que el disco. |
| 4 | verification | Ninguna prueba vuelve de discontinua a continua con la ruta dibujada | medium | patch | Las pruebas del mapa real solo pasan a discontinua; `MapaFalso` no ejerce la malla. |
| 5 | verification | La vista previa discontinua de la tienda sin prueba de dibujo | low | rechazado | Solo se ve dibujando a textura; la cubre la captura `Tienda`. |
| 6 | blind | Flecha neón/dorada sin señal con poco contraste | false | rechazado | Decisión del spec: sin señal sigue con su color (matriz «Sin señal»). |
| 7 | blind | El halo a pie va encima de la base del cono | low | rechazado | Halo al 25 %, igual que la maqueta aprobada. |
| 8 | blind | La vista previa de la tienda cambia también largo de trazo y ancho | low | rechazado | Es para que coincida con el mapa, que es lo que pide la decisión; constantes copiadas comentadas. |
| 9 | blind | Escucha de cosméticos dentro del ciclo del avatar; `OlvidarPerfil` no vuelve a la clásica | low | rechazado | `OlvidarPerfil` es al destruir la pantalla; mismo ciclo que el anillo del avatar. |
| 10 | blind | `PruebasCosmeticosMapa` no está en el filtro de la épica de CLAUDE.md | low | defer | Se corrige al actualizar CLAUDE.md al cerrar la historia (archivo de contexto del agente). |
| 11 | blind | La prueba del relleno usa constantes copiadas | low | rechazado | Solo afecta a la prueba; cambio poco probable. |
| 12 | blind | Casos sin prueba (neón oscuro, negocio en vivo, rechazo, `PuntosRestantes`) | low | rechazado | El de `PuntosRestantes` entra con el 1; los demás los cubren las pruebas de color y sesión existentes. |
| 13 | blind + edge | Captura: fecha no fija, faltan tomas, la cámara no se restaura tras `yield break`, no restaura la sesión previa | low | rechazado | Herramienta de captura; poco probable y no afecta a la app. |
| 14 | blind | CLAUDE.md y memoria sin actualizar | false | rechazado | Se hace al cerrar la historia. |
| 15 | edge | Muchos trazos en rutas largas al acercar | maybe-false | rechazado | Una ruta de 5 km a 9 m de ancho da unos 280 trazos; sería low. |
| 16 | edge | Último tramo de menos de 1e-8 m² deja un extremo redondo | low | rechazado | Prácticamente imposible (0,1 mm). |
| 17 | edge | `ServicioProgreso.Dispose` sin aviso deja el cosmético | low | rechazado | Solo al cerrar la app. |
