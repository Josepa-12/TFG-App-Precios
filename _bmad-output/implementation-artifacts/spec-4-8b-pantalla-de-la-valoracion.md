---
title: 'Historia 4.8, parte 2: pantalla de la valoración'
type: 'feature'
created: '2026-12-01'
status: 'done'
baseline_commit: '9a20e75280adcb8293290738c49292b42118adf1'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La 4.8a dejó el paso `Valorar` con una vista provisional (textos en código, criterios como ids); el cliente no puede puntuar.

**Approach:** Pintar el paso en `HojaPregunta` como en la maqueta https://claude.ai/artifact/C5C3sDhcNQsiCX1xcSZtRx: título «¿Quieres valorar {lugar}?», «Opcional. Puntúa solo lo que quieras.», una fila de cinco estrellas vectoriales por criterio, «Enviar valoración» y «Saltar»; TalkBack ajustable por criterio y capturas.

## Boundaries & Constraints

**Always:**
- **Estrellas:** dibujadas con `Painter2D` (llena/vacía, colores del tema en USS: ámbar claro/oscuro con contraste ≥ 3:1 sobre la superficie), cada una zona táctil ≥ 48 dp. Tocar la estrella *k* pone el criterio a *k*; tocar la que ya es el valor lo quita (sin puntuar).
- **Nombres:** `calidad`→«Calidad», `servicio`→«Servicio», `ambiente`→«Ambiente», `instalaciones`→«Instalaciones», `atencion`→«Atención», `calidad-precio`→«Calidad-precio»; todos los textos nuevos con clave en `ClavesTexto` + `TextosEs` + tabla de Localization.
- **Enviar:** «Enviar valoración» apagado sin ningún criterio puntuado; al tocar → `ServicioAportes.Valorar(solo los puntuados)`. Mientras se envía, estrellas y botones apagados y «Enviando…». Con error, línea de error arriba (como los tramos) y todo activo para reintentar o saltar. Las puntuaciones elegidas sobreviven al repintado (`Cambiado`) mientras el paso siga en `Valorar`.
- **Saltar/Atrás:** «Saltar» → `Saltar()`; atrás de Android = `Aportes.Atras` (ya salta). Tras `Gracias`, el toast de siempre (pionero si lo fue).
- **Pasos:** «PASO n DE m» cuenta `Valorar` cuando hay criterios: hostelería «3 DE 3», pionero de ocio «4 DE 4», ocio con un concepto «3 DE 3».
- **TalkBack:** orden título, explicación, cada criterio como nodo `Ajustable` («Calidad», valor «3 de 5 estrellas» o «Sin puntuar»; subir/bajar de 1 en 1 entre sin puntuar y 5; no ajusta mientras se envía), error, «Enviar valoración», «Saltar». Al subir/bajar relee sin mover el foco (como la regla, 4.5c).
- Capturas `pregunta-valorar` (sin puntuar), `-puntuada` (4 y 5), `-oscuro`, `-200` y `-200-final` (último botón visible), en la rutina `Preguntas`.

**Decisiones (01/12, usuario):** 1) «Saltar» es un botón de texto debajo de «Enviar valoración» (opción A de la maqueta; sin fila «‹ Atrás / Más tarde» en este paso); 2) tras valorar o saltar, el mismo toast de siempre («¡Gracias por tu respuesta!» o el de pionero); 3) spec entero (~2.300 tokens), TalkBack incluido.

**Never:** cambiar la lógica, las reglas o el lote de la 4.8a; comentarios de texto; mostrar valoraciones en la ficha; medias estrellas; monedas/XP (4.11).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Entrar | Bar tras el tramo | «PASO 3 DE 3», 3 filas sin estrellas, Enviar apagado | N/A |
| Puntuar | Toque 4.ª de Calidad | Calidad 4; Enviar activo | N/A |
| Quitar | Toque otra vez la 4.ª | Calidad sin puntuar; Enviar apagado si no queda ninguno | N/A |
| Enviar parcial | Calidad 4, Servicio 5 | `Valorar({calidad:4, servicio:5})`; toast de gracias | N/A |
| Enviando | Lote pendiente | Estrellas y botones apagados, «Enviando…» | N/A |
| Error | Lote falla | Error arriba, puntuaciones conservadas | Reintentar o saltar |
| Saltar / Atrás | En `Valorar` | Toast de gracias, nada escrito | N/A |
| Ocio | Parque tras confirmar | Instalaciones, Atención, Calidad-precio | N/A |
| TalkBack | Subir en Calidad sin puntuar | Valor «1 de 5 estrellas», foco quieto | N/A |
| 200 % | Fuente al doble, 360 dp | Todo alcanzable con scroll, nada recortado | N/A |

</frozen-after-approval>

## Code Map

- `Scripts/UI/HojaPregunta.cs` -- `Pintar` (l.82) vacía listas al inicio (l.84-89): añadir `Estrellas`/`Criterios`; sustituir el bloque provisional de `Valorar` (l.103-112); cuenta de pasos (l.119-122: `m` + 1 si `flujo.Criterios.Count > 0`, `n = m` en `Valorar`). Ayudantes `Linea` (l.72), `Boton` (l.74); modelo de paso: `Tramo` (l.147-165, `pregunta-tramo-marcado`, `TextoEnviando`). Guardar las puntuaciones en la hoja (no en el dominio) y vaciarlas al salir de `Valorar`.
- Nuevo `Scripts/UI/EstrellaValoracion.cs` (o `FilaEstrellas`) -- modelo `BotonRedondo.cs` l.45-56 (`generateVisualContent`, `MarkDirtyRepaint`, `resolvedStyle.color`) y la ruta en `Icono.Corazon` (l.70-77, `Fill`/`Stroke`).
- `Scripts/UI/PantallaMapaPreguntas.cs` -- despacho l.169 (`DeclararPrecio`): añadir `DeclararValorar(vista)` con `AccesibilidadPantalla.Ajustable` (l.127) como `DeclararPrecio` l.184-212 (`enModal: true, grupo: vista, alEnfocar` con `ScrollTo`); toasts l.125-131 sin cambios.
- `Scripts/UI/ClavesTexto.cs` (l.77 modelo) + `Editor/PrepararInterfaz.cs` (`TextosEs`, l.460; `AsegurarTextos` l.474-511) + `Localizacion/Textos Shared Data.asset` y `Textos_es-ES.asset` (regenerar con `AsegurarTextos`, no a mano).
- `UI/PantallaMapa.uss` (l.3918-3958: `.pregunta-boton` 48 px, `.pregunta-principal`, `.pregunta-textual`, `:disabled`) -- clases `pregunta-criterio`, `pregunta-estrella` (+ `-llena`), colores de estrella en `Estilos/Tokens.uss` (claro y oscuro).
- `Scripts/Arranque/CapturaPruebas.cs` -- rutina `Preguntas` (l.3040; claro/oscuro l.3107-3110; modelo tramos l.3191-3210 con `-200`, `-200-final` y `RestaurarAnchoYFuente` l.760).
- Pruebas: `Tests/EditMode/PruebasPreguntasEnPanel.cs` (`AbrirBar` l.193, `Pulsar` l.170, `Tocar` l.144; TalkBack: `AbrirOtroConLector` l.534, `Gesto` l.539, modelos l.548-617). `Tramos_ToqueEnvia_CierraConToast` (l.~300) hoy pulsa «Saltar»: ajustarla al botón final.

## Tasks & Acceptance

**Execution:**
- [x] `Scripts/UI/EstrellaValoracion.cs` + `HojaPregunta.cs` -- paso `Valorar` completo y cuenta de pasos.
- [x] `UI/PantallaMapa.uss` + `Estilos/Tokens.uss` -- estilos y colores de estrella.
- [x] `ClavesTexto.cs` + `PrepararInterfaz.cs` + assets de Localization -- textos.
- [x] `PantallaMapaPreguntas.cs` -- TalkBack ajustable.
- [x] `PruebasPreguntasEnPanel.cs` -- una prueba por fila de la matriz.
- [x] `CapturaPruebas.cs` -- capturas `pregunta-valorar*`.

**Acceptance Criteria:**
- Dada la build de PC, cuando se lanza `-captura <carpeta> -solo Preguntas`, entonces salen las cinco capturas `pregunta-valorar*` sin errores y las de tramos, pionero y otro precio siguen bien.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPreguntas|PruebasPreguntasEnPanel|PruebasFlujoPregunta|PruebasAportes|PruebasTextos|PruebasContraste"` -- expected: todo en verde.
- `PriceMap.EditorTools.ConfigurarAndroid.CompilarPcPruebas` y `PriceMap.exe -captura <carpeta> -solo Preguntas` -- expected: capturas sin errores. Después, limpiar `link.xml` y `addressables_content_state.bin`.
