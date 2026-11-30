---
title: 'Historia 4.6: tramos de gasto en hostelería'
type: 'feature'
created: '2026-11-30'
status: 'done'
baseline_commit: '1673f45dfca24e1228030c157c97c44bd4f129ac'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** En un bar o restaurante la pregunta de llegada no pide nada tras «¿Has ido?» (los lugares de hostelería no tienen conceptos y el flujo da las gracias sin aporte). El cliente debe poder decir cuánto gastó por persona eligiendo un tramo, sin que la app le proponga un número (FR26, AD-10, AD-17).

**Approach:** En los lugares con plantilla `Hosteleria`, tras «Sí, he ido» sale un paso nuevo con cinco tramos; tocar uno manda un aporte `forma: tramo` con `minCent`/`maxCent` en el mismo lote que la confirmación. Las reglas de Firestore pasan a aceptar solo esos cinco tramos.

## Boundaries & Constraints

**Always:**
- **Tramos** (Dominio, una sola lista, en céntimos): «Menos de 10 €» [0, 1000], «10–20 €» [1000, 2000], «20–30 €» [2000, 3000], «30–50 €» [3000, 5000], «Más de 50 €» [5000, null].
- **Flujo:** plantilla `Hosteleria` → `HasIdo` «Sí» → paso nuevo `Tramo` (aunque el lugar tenga conceptos: el gasto por persona es su precio). `Atras` vuelve a `HasIdo`. Elegir un tramo y enviarlo → `Gracias`. Las demás plantillas no cambian.
- **Aporte:** `conceptoId: "gasto-persona"`, `forma: "tramo"`, `minCent`, `maxCent` (null en «Más de 50 €»), sin `importeCent`; misma copia privada con `visitaId` y mismo cambio de la visita. `Aporte.Tipo` = `"tramo"` (lo usará la 4.11). Envío con lo mismo que `EnviarPrecio` (8 s, SinPermiso, otro error, fallo tardío, eventos).
- **Reglas:** `valoresValidos` acepta `fijo` (como hoy) o `tramo` con `minCent`/`maxCent` igual a uno de los cinco pares exactos; `rango` y `desde` dejan de aceptarse (nadie los escribe). Pruebas del emulador: los cinco tramos aceptados; otros pares, `minCent` negativo, `importeCent` de más o `maxCent` ausente, denegados. No publicar (lo hace el usuario).
- **Pantalla** (diseño `docs/diseno/capturas/17-hosteleria-gasto.png`, sin la frase de pionero): cabecera «PASO 2 DE 2», «‹ Atrás»/«Más tarde» arriba, título «¿Cuánto gastaste por persona en {lugar}?», texto «Aproximado, con bebida incluida.» y cinco botones grandes (estilo de las opciones de `QueUsaste`) con el texto del tramo. Un toque envía. Con `Enviando`: el tramo tocado con el borde del color primario, todos desactivados y el texto «Enviando…» debajo. Otro error → línea de error encima de los tramos, que siguen activos. Claro, oscuro y 200 %.
- **TalkBack:** título, texto y tramos como en los demás pasos (declaración genérica); los tramos se anuncian con su texto («Menos de 10 €», botón).
- Textos nuevos en `ClavesTexto` + `PrepararInterfaz` + `Localizacion/*.asset`.

**Decisiones (30/11, usuario):**
1. Forma `tramo` nueva, como la arquitectura: las reglas solo aceptan los cinco tramos exactos (con mínimo 0 en «Menos de 10 €»); el usuario publicará las reglas.
2. Spec entero (~2.400 tokens), sin partir.
3. Maqueta: https://claude.ai/artifact/KD4vKUX5uxbY36uP2UMAFU (aprobada con el spec, 30/11).

**Never:** valoración (4.8), «serás el primero» y monedas de pionero (4.7), recompensa (4.11), variantes del gasto («fin de semana», épica de negocio), cambios en el paso de otro precio.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Hostelería | «Sí, he ido» en Bar Cachón | Paso Tramo, «PASO 2 DE 2», cinco tramos | N/A |
| Otra plantilla | «Sí, he ido» en una clínica | Igual que hoy (QueUsaste/TeCosto/Gracias) | N/A |
| Elegir | Toca «20–30 €» | Lote con `forma: tramo`, `minCent: 2000`, `maxCent: 3000`, `conceptoId: gasto-persona`; hoja cerrada y toast | N/A |
| Abierto | Toca «Más de 50 €» | `minCent: 5000`, `maxCent: null` | N/A |
| Menos de 10 | Toca «Menos de 10 €» | `minCent: 0`, `maxCent: 1000`; el emulador lo acepta | N/A |
| Enviando | Durante el envío | Tramo tocado marcado; todo desactivado; «Enviando…» | N/A |
| Error | Lote con otro error | Línea de error; tramos activos | Reintentar |
| Caducada | SinPermiso | «Esta visita ya no admite respuestas» | Visita descartada |
| Atrás | En Tramo | HasIdo | N/A |
| Regla mala | Lote con tramo [1500, 2500] o forma `rango` | El emulador lo deniega | N/A |

</frozen-after-approval>

## Code Map

- `Assets/Scripts/Dominio/PasoPregunta.cs` -- añadir `Tramo`. `FlujoPregunta.cs` -- constructor recibe el lugar (ya tiene `Plantilla`); `HasIdo(true)` con hostelería → `Tramo`; método para elegir el tramo y `Enviado()` desde `Tramo` (hoy exige `OtroPrecio`, l.~60); `Atras` sirve.
- Dominio nuevo `TramoGasto.cs` -- los cinco tramos (`MinCent`, `MaxCent?`) y su lista; sin textos.
- `Assets/Scripts/Dominio/Aporte.cs` -- hoy solo fijo (`ImporteCent`, `Forma => Fijo`, `Tipo` `confirmacion`/`distinto`): añadir el caso tramo (constructor o fábrica) con `MinCent`/`MaxCent` y tipo `tramo`, validado contra la lista.
- `Assets/Scripts/Aplicacion/ServicioAportes.cs` -- `EnviarPrecio(importe, tipo, terminar)` l.~124: generalizar para recibir el `Aporte` ya hecho; añadir `ElegirTramo(int indice)` solo en `Tramo`.
- `Assets/Scripts/Adaptadores/Firebase/AportesFirestore.cs` l.15-16 -- `forma`, `importeCent` fijos: escribir `minCent`/`maxCent` (null) y `forma: tramo` cuando toque.
- `firebase/firestore.rules` l.107-118 (`centimosValidos`, `valoresValidos`) y `firebase/pruebas/aportes.test.js` l.163-180 (ayudante `tramo` y casos `rango`/`desde`) -- pasar a `tramo` con los cinco pares.
- `Assets/Scripts/UI/HojaPregunta.cs` -- `Pintar` l.~45-140: cabecera `m` (contar el paso Tramo en hostelería), rama nueva para `Tramo` como la de `QueUsaste` (botones `pregunta-opcion`), error como en `TeCosto`; exponer los botones de tramo para las pruebas.
- `Assets/UI/PantallaMapa.uss` -- clase para el tramo marcado al enviar.
- `Assets/Scripts/UI/ClavesTexto.cs`, `Assets/Editor/PrepararInterfaz.cs`, `Assets/Localizacion/*.asset` -- textos (título, explicación, cinco tramos).
- `Assets/Scripts/Arranque/CapturaPruebas.cs` -- `Preguntas()`: un lugar de hostelería (puede ser uno real, p. ej. `bar-cachon`) con su visita; capturas `pregunta-tramos(-oscuro)`, `pregunta-tramos-enviando`, `pregunta-tramos-200`.
- Pruebas: `PruebasFlujoPregunta.cs`, `PruebasAportes.cs` (lote en `AlmacenEnMemoria`), `PruebasPreguntasEnPanel.cs` (panel), y el emulador.

## Tasks & Acceptance

**Execution:**
- [x] `Dominio/PasoPregunta.cs`, `TramoGasto.cs`, `FlujoPregunta.cs`, `Aporte.cs` -- paso, tramos, aporte de tramo.
- [x] `Aplicacion/ServicioAportes.cs`, `Adaptadores/Firebase/AportesFirestore.cs` -- envío del tramo.
- [x] `firebase/firestore.rules`, `firebase/pruebas/aportes.test.js` -- forma tramo con los cinco pares.
- [x] `UI/HojaPregunta.cs`, `UI/PantallaMapa.uss`, textos -- paso Tramo.
- [x] `Arranque/CapturaPruebas.cs` -- capturas.
- [x] `Tests/EditMode/PruebasFlujoPregunta.cs`, `PruebasAportes.cs`, `PruebasPreguntasEnPanel.cs` -- una prueba por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite filtrada y el emulador, cuando se ejecutan, entonces cada fila de la matriz pasa y no se rompe nada de preguntas, aportes, visitas, cuentas, textos ni reglas.
- Dada la captura `-solo Preguntas`, cuando termina, entonces el paso coincide con el diseño en claro, oscuro y 200 %, sin solapes.

## Implementation Notes

- `Aporte.DeTramo(lugarId, TramoGasto)` (fábrica): `Tipo = "tramo"`, `ImporteCent = 0`, `MinCent`/`MaxCent`, `Forma = FormaPrecio.Rango`. `FlujoPregunta.EsHosteleria`/`TramoElegido`/`ElegirTramo(i)` (no cambia de paso; `Enviado()` sí). `ServicioAportes.EnviarPrecio(Func<Aporte>, terminar)`.
- El tramo se ve alineado a la izquierda como en el diseño 17; el marcado conserva opacidad 1 aunque esté desactivado.
- Verificado: filtro de la spec 627/627 (tras corregir una prueba), reglas 127/127, captura `-solo Preguntas` con `pregunta-tramos(-oscuro)`, `-enviando(-oscuro)`, `-200(-oscuro)`, `-200-final(-oscuro)` sin errores.

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Ninguna prueba de precio fijo comprueba `forma: "fijo"` (el adaptador ahora lo elige) | medium | Hueco de verificación: si saliera «tramo», las reglas rechazarían todas las confirmaciones sin que fallara ninguna prueba | patch |
| 2 | Las reglas aceptan `forma: tramo` con cualquier `conceptoId` | medium | `aporteValido` solo mira el formato del concepto; un tramo en una clínica pasaría | patch |
| 3 | Las reglas aceptan tramos con decimales de valor entero (1000.0) | low | `tramoValido` compara con `==`; antes `centimosValidos` exigía `is int`; arreglo directo | patch |
| 4 | `Aporte.Forma` devuelve `Rango` en un tramo, distinto de lo guardado | low | Nadie construye la forma guardada desde `Forma` (el adaptador usa `EsTramo`); `FormaPrecio` es de pantalla | rechazado |
| 5 | Textos de los tramos en una lista aparte de `TramoGasto.Todos` | low | Cinco tramos fijos, atados también a las reglas | rechazado |
| 6 | La prueba de panel espera «Sitio 1» y no el nombre del bar | low | Solo la prueba; el título se forma igual que en los otros pasos | rechazado |
| 7 | `TramoElegido` no se limpia tras Atrás o error | low | La pantalla solo lo usa mientras se envía | rechazado |
| 8 | TalkBack no oye nada mientras se envía | low | Igual que el envío de `TeCosto` y `OtroPrecio` (patrón ya existente) | rechazado |
| 9 | Índice de tramo fuera de rango da error genérico | false | La pantalla solo manda 0–4 | rechazado |
| 10 | Spec, sprint, memoria, CLAUDE.md y `deferred-work` sin poner al día | false | Se hace en el cierre | rechazado |
| 11 | El spec de la 4.1 sigue describiendo `rango`/`desde` | low | Spec cerrado (histórico); la arquitectura ya decía `tramo` y ahora coincide | rechazado |
| 12 | Sin captura del error en el paso de tramos | low | El error usa la misma línea que `TeCosto`, ya capturada en la 4.4b | rechazado |
| 13 | La captura sigue tras un `PreguntaVista` nulo y lanzaría una excepción | low | Solo la herramienta de captura; el error queda en el registro | rechazado |

Parches 1–3 aplicados por el subagente de Claude (30/11, Codex sin uso) y revisados. Verificación tras los parches: 627/627 con el filtro del spec y reglas 129/129 en el emulador; la captura `-solo Preguntas` (hecha antes de los parches, que no tocan la pantalla) sin errores. **Reglas sin publicar.**

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPreguntas|PruebasPreguntasEnPanel|PruebasFlujoPregunta|PruebasAportes|PruebasReglaImporte|PruebasVisitas|PruebasCuentas|PruebasTextos"` -- expected: todo en verde.
- En PowerShell: `cd firebase/pruebas; npm ci; npm test` -- expected: todas las reglas en verde.
- Build de PC (`-buildTarget Win64`) y `PriceMap.exe -captura <carpeta> -solo Preguntas` -- expected: sin errores; después borrar `link.xml` (+`.meta`) y deshacer `addressables_content_state.bin`.
