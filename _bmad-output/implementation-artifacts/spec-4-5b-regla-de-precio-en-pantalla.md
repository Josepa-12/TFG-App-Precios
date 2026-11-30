---
title: 'Historia 4.5, parte 2: la regla de precio en pantalla'
type: 'feature'
created: '2026-11-30'
status: 'done'
baseline_commit: '8c758360a3a5e206cb04e5aecd662580c1d54cd1'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** El paso `OtroPrecio` de la hoja «Pregunta» solo dice «Muy pronto podrás decir el precio que pagaste»; la lógica (4.5a: `FlujoPregunta.ImporteInicial`, `ReglaImporte`, `ServicioAportes.EnviarOtro`) ya está, pero el cliente no puede usarla (FR25, UX-DR10).

**Approach:** La hoja pinta en ese paso la regla de precio de la maqueta aprobada: número grande que se toca para escribir en el mismo sitio, regla con una marca por euro que se desliza, y «Enviar precio», que llama a `EnviarOtro`. La pantalla no decide nada que ya haga la lógica.

## Boundaries & Constraints

**Always:**
- **Diseño:** maqueta https://claude.ai/artifact/46GfNRSbMYvw66ssgGJJiu, **opción A**. Tokens de `Estilos/Tokens.uss`, claro, oscuro y 200 % (nada cortado; «Enviar precio» alcanzable con desplazamiento).
- **Paso:** «‹ Atrás» / «Más tarde» arriba y cabecera «PASO N DE M» como en la 4.4b; título «¿Cuánto te costó?», nombre de lo elegido (`HojaPregunta.Nombre`), número, ayuda «Toca el número para escribirlo o desliza la regla», regla y «Enviar precio» (principal).
- **Valor:** empieza en `Flujo.ImporteInicial`. La hoja lo guarda mientras siga el mismo paso con la misma opción elegida: un repintado (error, envío) no lo pierde; salir con Atrás y volver a entrar lo reinicia.
- **Número:** importe con `FormatoPrecio.Euros` (14 €, 14,50 €), grande (clase nueva, 44 px Nunito Sans 800, escala con la fuente), subrayado discontinuo. Tocarlo lo cambia por un campo en el mismo sitio (borde del color primario) con teclado decimal (`TouchScreenKeyboardType.DecimalPad`, `TecladoAndroid.PasarToques` como `DialogoNombre`) y el texto actual seleccionado; mientras se escribe la ayuda dice «Escribe el precio con céntimos si hace falta» y la hoja sube por encima del teclado (`TecladoAndroid.Alto`). Cada cambio se lee con `ReglaImporte.Leer`; si es válido, la regla lo sigue. Al salir del campo (Hecho, tocar fuera) vuelve a número con el valor leído, o con el último válido si no lo es.
- **Avisos** (en lugar de la ayuda, color de error, y el borde del campo en rojo): `Cero` o `NoValido` → «Escribe un precio mayor que 0»; `Alto` → «Ese precio es demasiado alto». Con aviso, «Enviar precio» desactivado.
- **Regla:** fondo `surface-2`, marcas cada 1 €, más largas cada 5 € con su número arriba, bordes que se funden con la hoja, indicador fijo en el centro (triángulo y línea del color primario); 24 dp por euro. Arrastrar en horizontal mueve el valor de euro en euro (`ReglaImporte.RedondearEuro` al empezar), sin inercia; dibuja solo las marcas visibles, así que no tiene final; no baja de 1 € ni pasa de `ParametrosNegocio.AporteMaximoCent`. El arrastre no mueve la hoja (puntero capturado).
- **Envío:** «Enviar precio» → `EnviarOtro(valor)`. Con `Enviando`: «Enviando…» y regla, número y botones desactivados. Otro error → línea «No se ha podido enviar. Inténtalo de nuevo.» encima del botón, como en `TeCosto`. Caducada, gracias y toast: lo que ya hace la 4.4b.
- **TalkBack (lo mínimo, el resto en la 4.5c):** título, nombre y avisos como textos; el número como botón «Escribir el precio, 14 euros» (abre el campo) y «Enviar precio» como botón, declarados como los demás del paso; foco inicial en el título.
- Textos nuevos en `ClavesTexto` + `PrepararInterfaz` + `Textos_es-ES.asset`; borrar `PreguntaPronto`.

**Decisiones (30/11, usuario):**
1. Maqueta aprobada, opción A (campo en el mismo sitio).
2. Se parte: la regla como control ajustable de TalkBack (subir/bajar 1 € por gesto) es la 4.5c.
3. (Revisión, 30/11) Las marcas siguen al dedo, como en la maqueta: arrastrar a la izquierda trae los números mayores al centro y sube el precio.

**Never:** control ajustable de TalkBack (4.5c), pastillas de precios de otros (4.10), tramos (4.6), pionero (4.7), valoración (4.8), recompensa (4.11). Sin cambios en `FlujoPregunta`, `ServicioAportes` ni `ReglaImporte` salvo un arreglo que la pantalla necesite y se anote. Sin animación de inercia.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Entrar | «No, fueron…» con X = 40 € | Número «40 €», regla en 40, foco en el título | N/A |
| Sin precio | Elegido sin precio | «10 €» | N/A |
| Deslizar | Arrastre de 3 marcas a la derecha desde 40 (las marcas siguen al dedo) | «37 €»; la hoja no se mueve | N/A |
| Con céntimos | Valor 14,50 y empieza a arrastrar | Salta a 15 y sigue de euro en euro | N/A |
| Mínimo | Arrastre largo a la derecha desde 3 € | Se queda en «1 €» | N/A |
| Escribir | Toca el número, escribe «14,5», Hecho | «14,50 €», regla en 14,5 | N/A |
| Cero | Escribe «0» | Aviso «Escribe un precio mayor que 0»; Enviar desactivado | Al salir, número con el último válido |
| Alto | Escribe «200000» | Aviso «Ese precio es demasiado alto»; Enviar desactivado | Igual |
| Enviar | «Enviar precio» con 37 € | `EnviarOtro(3700)`; «Enviando…» → hoja cerrada y toast | N/A |
| Error de red | Lote con otro error | Línea de error; valor 37 € conservado; botones activos | Reintentar |
| Atrás | En OtroPrecio | Paso anterior; al volver, valor inicial otra vez | N/A |

</frozen-after-approval>

## Code Map

- `Assets/Scripts/UI/HojaPregunta.cs` -- `Pintar(flujo, error, enviando)` l.45-115; rama `else` l.109-113 (`PreguntaCuanto` + `PreguntaPronto`) → el paso nuevo. Reutilizar `Linea`, `Boton` (la lista `Botones` es la que declara TalkBack), `Nombre(o)` l.44, la línea de error de `TeCosto` l.101-105 y `SetEnabled(!enviando)` l.114. Exponer `Numero`, `Campo`, `Aviso`, `Regla`, `Enviar` y el valor para las pruebas.
- UI nueva `Assets/Scripts/UI/ReglaPrecio.cs` (VisualElement) -- `Valor` (céntimos), evento al cambiar, dibujo con `generateVisualContent` (`Painter2D`, como `BotonRedondo.cs:45`) y colores de tokens (clases o `customStyle`); arrastre con captura de puntero (modelo `EscuchaGesto.cs:20-44`). Dejar `Subir()/Bajar()` públicos de ±1 € para la 4.5c.
- `Assets/Scripts/UI/PantallaMapaPreguntas.cs` -- `PintarPregunta` l.121-167 declara TalkBack tras cada `Pintar` (`accesibilidad.Texto/Boton`, `enModal`, `grupo: vista`, `ScrollTo`); los textos y botones nuevos entran solos si van en `TextosPaso`/`Botones`. Ojo: cada `Cambiado` del servicio llama a `Pintar`, que vacía la hoja (por eso el valor vive en la hoja, no en la regla).
- `Assets/Scripts/UI/DialogoNombre.cs:20-50` -- `TextField` con `PasarToques` en foco y `TecladoAndroid.Alto` para subir; `FormularioCuenta.cs:104` -- `keyboardType`.
- `Assets/Scripts/Dominio/ReglaImporte.cs` -- `Leer` → `LecturaImporte` (`Ok`, `ImporteCent`, `Motivo`), `RedondearEuro`. `UI/FormatoPrecio.Euros`.
- `Assets/UI/PantallaMapa.uss` -- clases `pregunta-*`; `Estilos/Tokens.uss` (`.t-price` l.361; `--color-accent`, `--color-surface-2`, `--color-border`, `--color-muted`, `--color-error-texto`).
- `Assets/Scripts/UI/ClavesTexto.cs` (l.44-47) + `Assets/Editor/PrepararInterfaz.cs` + `Assets/Localizacion/Textos_es-ES.asset` -- textos.
- `Assets/Scripts/Arranque/CapturaPruebas.cs` -- `Preguntas()` (lugar sintético con conceptos de la 4.4b): capturas nuevas.
- Pruebas: `Assets/Tests/EditMode/PruebasPreguntasEnPanel.cs` (panel del tamaño del móvil; gestos con eventos sin destino como en `PruebasGestosEnPanel`).

## Tasks & Acceptance

**Execution:**
- [x] `UI/ReglaPrecio.cs` -- dibujo, arrastre, límites, `Subir/Bajar`.
- [x] `UI/HojaPregunta.cs`, `UI/PantallaMapaPreguntas.cs` -- paso con número, campo, avisos, regla, envío, valor guardado y TalkBack mínimo.
- [x] `UI/PantallaMapa.uss`, `UI/ClavesTexto.cs`, `Editor/PrepararInterfaz.cs`, `Localizacion/Textos_es-ES.asset` -- estilos y textos.
- [x] `Arranque/CapturaPruebas.cs` -- `pregunta-otro-precio(-oscuro)`, `pregunta-otro-precio-teclado` (campo con «14,5»), `pregunta-otro-precio-aviso` (con «0»), `pregunta-otro-precio-200`.
- [x] `Tests/EditMode/PruebasPreguntasEnPanel.cs` -- una prueba por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y no se rompe nada de preguntas, aportes, visitas, cuentas ni textos.
- Dada la captura `-solo Preguntas`, cuando termina, entonces el paso coincide con la maqueta (opción A) en claro, oscuro y 200 %, sin solapes y con «Enviar precio» alcanzable.

## Implementation Notes

- Implementado el 30/11/2026. El valor y el último aviso viven en la hoja; cambiar de paso u opción reinicia el importe. No se ha modificado `FlujoPregunta`, `ServicioAportes` ni `ReglaImporte`.
- La regla reutiliza las etiquetas visibles, captura y libera el puntero y no tiene inercia. El arrastre hacia la izquierda resta euros, según la matriz. `Subir/Bajar` suman/restan 100 céntimos y respetan los límites; no se ha añadido el control ajustable de TalkBack de la 4.5c.
- Campo decimal en el mismo sitio, selección del texto, cierre por Intro/Hecho, pérdida de foco y toque fuera; elevación con `TecladoAndroid.Alto`. El número y el aviso refrescan sus etiquetas accesibles.
- Actualizado también `Textos Shared Data.asset`, necesario para registrar las claves de Localization y retirar `PreguntaPronto`.
- Arreglos propios durante la implementación: Intro consumido por el campo (escucha en `TrickleDown`, con prueba); recorte redondeado de la regla que salía en blanco en la captura (queda el rectangular con fundido lateral); línea central separada de las cifras para que no se solapen al 200 %.
- Tras la revisión: las marcas siguen al dedo (decisión 3; la nota anterior de «izquierda resta» queda sustituida) y el redondeo de céntimos ocurre al primer movimiento, no al tocar.

## Spec Change Log

- 30/11, revisión: la fila «Deslizar» de la matriz contradecía la maqueta aprobada (marcas que siguen al dedo). El usuario eligió la maqueta; se corrigieron las filas «Deslizar» y «Mínimo» y se añadió la decisión 3. Como el arreglo era invertir un signo, se aplicó como parche sin rehacer la historia. KEEP: el resto del paso (campo en el mismo sitio, valor guardado en la hoja, avisos, envío) quedó como estaba.

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Al salir del campo con «0»/«abc»/«200000», el aviso y Enviar desactivado se quedan | medium | `TerminarEdicion` no limpiaba `aviso`; la prueba no lo comprobaba (lo vieron las tres capas) | patch |
| 2 | Las marcas se mueven al revés que el dedo | medium | Signo de `PointerMove`; la matriz contradecía la maqueta; el usuario decidió (decisión 3) | patch (intención resuelta por el usuario) |
| 3 | Un toque sin mover redondea 14,50 € a 15 € | low | Redondeo y `Cambiar` en `PointerDown`; mover el redondeo al primer movimiento es directo | patch |
| 4 | Campo vacío al borrar muestra ya el aviso rojo | low | `Leer("")` → `NoValido`; ocurre al corregir un precio, a diario | patch |
| 5 | El teclado con `Status.LostFocus` no termina la edición | low | Condición solo con Done/Canceled; una condición más | patch |
| 6 | El reintento tras error no pasa por el botón | low | `Otro_ErrorConservaYPermiteReintentar` llamaba al servicio | patch |
| 7 | Nada comprueba `TecladoAndroid.Pasados` con el campo | medium | Hueco de verificación (sin él la app deja de dibujar con el teclado) | patch |
| 8 | Nada comprueba que TalkBack relee número y aviso | medium | Hueco de verificación; `Recorrido()` relee siempre y no mira el nodo | patch |
| 9 | Con TalkBack, el campo no está declarado y el foco queda en el número oculto; «14,5 euros» se lee raro | medium | El spec deja fuera de esta parte todo TalkBack salvo lo mínimo (decisión 2) | defer (a la 4.5c) |
| 10 | La acción de TalkBack «solo si está activo» no tiene prueba | low | Disposición del revisor; mismo montaje de pruebas que la 4.5c | defer (a la 4.5c) |
| 11 | `Focus()` en el mismo fotograma en que el campo pasa a visible podría no abrir el teclado | maybe-false | En EditMode funciona; hay que verlo en el móvil | defer (prueba en el móvil) |
| 12 | Un repintado a cada minuto cierra el campo mientras se escribe | false | `ServicioVisitas` solo lanza `PreguntaCambiada` al abrir o cerrar una pregunta (l.333, 340), no en `Comprobar` | rechazado |
| 13 | Un deslizamiento vertical que empieza en la regla no desplaza la hoja | low | Solo al 200 % y empezando justo en la regla; pasar el gesto al `ScrollView` añade un umbral | rechazado |
| 14 | Etiquetas de la regla de 70 px recortadas cerca de 100.000 € al 200 % | low | Caso extremo; nadie pone 99.995 € con la regla | rechazado |
| 15 | «24 dp» son unidades del panel | false | Toda la app usa unidades del panel como dp (`Tokens.uss` en px) | rechazado |
| 16 | El temporizador del teclado corre siempre y pisa `padding-bottom` | low | `.preguntas-velo` no tiene `padding-bottom` en el USS (l.3916): no pisa nada | rechazado |
| 17 | Sin prueba de la subida sobre el teclado | low | `TecladoAndroid.Alto` no se puede simular sin tocar su código; va a la prueba en el móvil | rechazado |
| 18 | Estado distinto en spec, sprint y memoria | false | Se ponen al día en el cierre | rechazado |
| 19 | CLAUDE.md sin actualizar | false | Se actualiza en el cierre | rechazado |
| 20 | Valor inicial 0 o por encima del tope | low | Ningún precio de `lugares.json` es 0 (ya rechazado en la 4.5a) | rechazado |
| 21 | `CerrarTeclado` pone `PasarToques(false)` aunque otro campo tenga el teclado | low | La hoja de preguntas es modal; no hay otro campo con teclado a la vez | rechazado |
| 22 | Arrastre diagonal con la hoja desplazable podría mover la hoja | maybe-false | La regla captura el puntero y para la propagación; la prueba de arrastre pasa | rechazado (si fuera cierto, sería low) |
| 23 | `Subir` desde 0,50 € da 1,50 € | low | `Subir/Bajar` son para la 4.5c; se anota allí | rechazado (anotado en la 4.5c) |

Parches 1–8 aplicados por Codex (30/11) y revisados. Verificación tras los parches: 541/541 con el filtro del spec, build de PC correcta y captura `-solo Preguntas` sin errores (claro, oscuro, aviso, teclado y 200 %).

## Verification

- 580/580 pruebas EditMode correctas: filtro indicado más `PruebasVisitas`. XML y registro en `Logs/4-5b-tests.xml` y `Logs/4-5b-tests.log`. Incluye cada fila de la matriz, máximo, entrada no numérica, `Subir/Bajar` y botón alcanzable al 200 %.
- Build Win64 y capturas de `Preguntas`; registros en `Logs/4-5b-build.log` y `Logs/4-5b-captura.log`. Galería local: `Logs/4-5b-capturas/index.html`.
- Pendiente de comprobación física: teclado decimal Android, elevación con teclado real y TalkBack. Las capturas de PC muestran el campo en edición, no un teclado Android simulado.
- Limitación de revisión visual: la URL de la maqueta responde HTTP 403 en este entorno. Se han contrastado las capturas con los requisitos explícitos del spec; no se puede certificar la comparación directa con el Artifact.
- Sin commit ni publicación.

**Commands:**
- Unity por lotes: `-testFilter "PruebasPreguntas|PruebasPreguntasEnPanel|PruebasFlujoPregunta|PruebasAportes|PruebasReglaImporte|PruebasCuentas|PruebasTextos"` -- expected: todo en verde.
- Build de PC (`PriceMap.EditorTools.ConfigurarAndroid.CompilarPcPruebas`, `-buildTarget Win64`) y `PriceMap.exe -captura <carpeta> -solo Preguntas` -- expected: sin errores; después borrar `Assets/AddressableAssetsData/link.xml` (+`.meta`) y deshacer `addressables_content_state.bin`.
