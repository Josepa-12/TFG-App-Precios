---
title: 'Historia 4.5, parte 3: la regla de precio con TalkBack'
type: 'feature'
created: '2026-11-30'
status: 'done'
baseline_commit: 'c6ebe1354630df40a01f9b28ce51d4c28f6885c6'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** En el paso «¿Cuánto te costó?» (4.5b) la regla solo se maneja arrastrando: con TalkBack no se puede ajustar el precio, el campo para escribir no está en el recorrido (el foco se queda en el número oculto), los avisos no se anuncian y «14,5 euros» se lee raro (UX-DR10, UX-DR17).

**Approach:** La regla pasa a ser un control ajustable de TalkBack que sube o baja 1 € por gesto; el campo entra en el recorrido mientras se escribe y el foco va y vuelve; los avisos se anuncian; el precio se dice en palabras naturales.

## Boundaries & Constraints

**Always:**
- **Ajustable:** `AccesibilidadPantalla` gana `Ajustable(elemento, etiqueta, valor, subir, bajar, visible, enModal, grupo, alEnfocar)`; en `Reconstruir` su nodo lleva `AccessibilityRole.Slider` y `nodo.incremented/decremented` llaman a `subir/bajar`. Tras cada cambio el valor se relee con `RefrescarEtiqueta` sin mover el foco.
- **Regla en TalkBack:** etiqueta «Precio», valor el precio hablado; subir/bajar = `ReglaPrecio.Subir/Bajar`. Con céntimos primero redondean al euro en su sentido (14,50: subir → 15 €, bajar → 14 €; 0,50: subir → 1 €), nunca por debajo de 1 € ni por encima del tope. Desactivada (enviando) no hace nada.
- **Precio hablado** (función de UI junto a `FormatoPrecio`): «14 euros», «1 euro», «14 euros con 50 céntimos», «14 euros con 1 céntimo»; lo usan la regla y el número («Escribir el precio, 14 euros con 50 céntimos»).
- **Recorrido del paso:** Atrás, Más tarde, cabecera, título, nombre, número (botón), aviso/ayuda (texto), regla (ajustable), error si lo hay, «Enviar precio».
- **Campo:** mientras se escribe, número y regla salen del recorrido y entra el campo (etiqueta «Precio», valor lo escrito o «vacío»); al abrirlo el foco va al campo y al terminar vuelve al número.
- **Avisos:** cuando aparece un aviso (o cambia de uno a otro) se anuncia una vez con `AccesibilidadPantalla.Anunciar`; al quitarse no se anuncia nada.
- **Acción solo activa:** el doble toque de TalkBack sobre un botón desactivado de la hoja no hace nada (la guarda ya existe en `PantallaMapaPreguntas`; falta su prueba).

**Decisiones (30/11, usuario):** spec entero (~2.000 tokens), sin partir.

**Never:** cambios visuales, en la lógica (`FlujoPregunta`, `ServicioAportes`, `ReglaImporte`) o en otros pasos de la hoja; pastillas de precios (4.10).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Nodo | TalkBack activo en el paso, 40 € | Nodo de la regla con rol Slider, etiqueta «Precio», valor «40 euros» | N/A |
| Subir | Gesto de subir en la regla | 41 €; valor del nodo «41 euros»; foco sin mover | N/A |
| Bajar en el mínimo | 1 € y gesto de bajar | Sigue en 1 € | N/A |
| Céntimos | 14,50 € y subir / bajar | 15 € / 14 € | N/A |
| Hablado | 14,50 € / 1 € / 14,01 € | «14 euros con 50 céntimos» / «1 euro» / «14 euros con 1 céntimo» | N/A |
| Abrir campo | Doble toque en el número | Campo en el recorrido con foco; número y regla fuera | N/A |
| Cerrar campo | Hecho | Foco de vuelta al número; regla otra vez en el recorrido | N/A |
| Aviso | Escribe «0» | Se anuncia «Escribe un precio mayor que 0» una sola vez | N/A |
| Enviando | Gesto de subir o doble toque en Enviar durante el envío | Nada cambia; ningún segundo envío | N/A |
| Orden | Recorrido del paso | El de la lista de arriba | N/A |

</frozen-after-approval>

## Code Map

- `Assets/Scripts/UI/AccesibilidadPantalla.cs` -- clase `Control` l.22-32 (añadir `subir`, `bajar`); `Boton` l.118 y `Texto` l.132 como modelo del método nuevo; `ControlesEnRecorrido` l.225-234 filtra por `visible`; `Reconstruir` l.351-379 fija `nodo.role` y engancha `invoked` (añadir rol `Slider` e `incremented/decremented`, que existen en Unity 6000.3); `RefrescarEtiqueta` l.338 relee `valor`; `PedirFoco` l.245; `Anunciar` l.455.
- `Assets/Scripts/UI/ReglaPrecio.cs` -- `Subir/Bajar` (hoy ±100 céntimos sin redondear) y `Cambiar` con límites.
- `Assets/Scripts/UI/HojaPregunta.cs` -- `AnuncioNumero` l.29 (pasar al precio hablado), `PrecioCambiado` l.30, `EditarPrecio` l.176, `TerminarEdicion` l.184, `ActualizarPrecio` (aviso, l.~195-203). Exponer si se está escribiendo y un aviso de cambio de edición para la pantalla.
- `Assets/Scripts/UI/PantallaMapaPreguntas.cs` -- `PintarPregunta` l.121-170: declara `Titulo`, `TextosPaso` y `Botones` en ese orden; reordenar para el recorrido del spec, declarar la regla con `Ajustable` y el campo con `visible`; con el cambio de edición, `Reconstruir` + `PedirFoco` (campo o número); con `PrecioCambiado`, `RefrescarEtiqueta` de número, aviso y regla (ya lo hace con los dos primeros, l.145-149).
- `Assets/Scripts/UI/FormatoPrecio.cs` -- añadir el precio hablado; textos en `ClavesTexto` + `PrepararInterfaz` + `Textos_es-ES.asset` (y `Textos Shared Data.asset`).
- Pruebas: `Assets/Tests/EditMode/PruebasPreguntasEnPanel.cs` -- `Otro_TalkBackReleeNumeroYAviso` (l.~354-369) es el modelo con `LectorForzado` y `Accesibilidad.NodoDe`; para el doble toque, el patrón `invoked` de `PruebasCuentas.cs:919-926`; para anuncios, el evento `AccesibilidadPantalla.AnuncioPedido`.

## Tasks & Acceptance

**Execution:**
- [x] `UI/AccesibilidadPantalla.cs` -- método `Ajustable` y rol `Slider` con subir/bajar.
- [x] `UI/ReglaPrecio.cs`, `UI/FormatoPrecio.cs` -- redondeo de `Subir/Bajar` y precio hablado.
- [x] `UI/HojaPregunta.cs`, `UI/PantallaMapaPreguntas.cs` -- recorrido, campo, foco, anuncios.
- [x] `UI/ClavesTexto.cs`, `Editor/PrepararInterfaz.cs`, `Localizacion/*.asset` -- textos hablados.
- [x] `Tests/EditMode/PruebasPreguntasEnPanel.cs` -- una prueba por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y no se rompe nada de preguntas, aportes, cuentas ni textos.

## Implementation Notes

- 30/11: Codex se quedó sin uso al lanzarlo (vuelve a las 17:24); el usuario eligió un subagente de Claude. El código ya estaba casi entero en el árbol (Codex lo escribió antes de cortarse); el subagente lo revisó contra el spec y lo verificó (558/558 con el filtro).
- `DeclararPrecio` en `PantallaMapaPreguntas` fija el orden del paso del precio; los demás pasos siguen con la declaración genérica. El campo se declara como botón (Unity 6000.3 no tiene rol de campo de texto).
- El último aviso anunciado no se olvida al repintar: un aviso que sigue tras un error de envío no se repite.

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | `EdicionCambiada` reconstruye y pide foco aunque la hoja ya se haya quitado (cerrar con el campo abierto) | medium | El manejador no mira `PreguntaVista`/`panel`; `QuitarHojaPreguntas` quita la hoja antes de dar de baja sus controles (lo vieron las tres capas) | patch |
| 2 | «0 euros con 50 céntimos» por debajo de 1 € | low | `Hablado` siempre dice los euros; 0,50 se puede escribir; arreglo directo | patch |
| 3 | La prueba de «Enviando» no comprueba su final ni que los botones estén desactivados | low | Espera sin `Assert`; arreglo directo | patch |
| 4 | Con `PedirFoco` sin lector, `Enfocado` apunta a la hoja | low | `PedirFoco` está pensado para funcionar sin lector (pruebas); con la guarda del 1 no queda en una hoja quitada | rechazado |
| 5 | La ayuda dice «desliza la regla» también a TalkBack | low | Texto visible compartido; con TalkBack la regla se anuncia como ajustable y el gesto lo explica el propio TalkBack | rechazado |
| 6 | `DeclararPrecio` enumera a mano y usa `Botones[0]` como Atrás | low | El paso es fijo; un botón nuevo saldría en las pruebas de orden | rechazado |
| 7 | El campo con rol de botón; el doble toque solo hace `Focus()` | low | No hay rol de campo en Unity 6000.3; `PasarToques` va en `FocusInEvent`, así que `Focus()` lo activa | rechazado |
| 8 | Valor de la regla refrescado dos veces por gesto | maybe-false | Se escribe el mismo valor dos veces; habría que oírlo en el móvil | rechazado (si fuera cierto, low) |
| 9 | Anunciar sin mirar el lector; `ultimoAviso` sin reiniciar | false | `Anunciar` solo llega al lector si está activo (evento `Anunciado`); al volver a entrar el valor y el aviso se reinician | rechazado |
| 10 | Claves `precio.Precio*` y su orden en `Todas`; UTF-8 sin escapar en el asset | low | Solo estilo; Unity lo reescribe igual | rechazado |
| 11 | `Hablado` con negativos | false | El valor nunca baja de 1 céntimo (`ReglaImporte`, `ReglaPrecio`) | rechazado |
| 12 | El ayudante `Gesto` de las pruebas usa reflexión sobre campos de Unity | low | Solo pruebas; un cambio de Unity daría un fallo visible | rechazado |
| 13 | Faltan pruebas de céntimos cerca del tope, gesto con el campo abierto y Enviar desactivado por aviso | low | Los límites ya se prueban; con el campo abierto el nodo no está en el recorrido | rechazado |
| 14 | Spec, sprint, CLAUDE.md, memoria y `deferred-work` sin poner al día | false | Se hace en el cierre | rechazado |

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPreguntas|PruebasPreguntasEnPanel|PruebasFlujoPregunta|PruebasAportes|PruebasReglaImporte|PruebasCuentas|PruebasTextos"` -- expected: todo en verde.

**Manual checks (if no CLI):**
- En un móvil con TalkBack (lista de pruebas en el móvil): subir/bajar con deslizar arriba/abajo sobre la regla y escuchar el precio.

Parches 1–3 aplicados por el subagente de Claude (30/11) y revisados. Verificación tras los parches: 561/561 con el filtro del spec. Sin cambios visuales: no hace falta captura.
