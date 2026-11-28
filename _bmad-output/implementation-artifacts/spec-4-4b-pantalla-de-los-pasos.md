---
title: 'Historia 4.4, parte 2: la hoja con los pasos de la pregunta'
type: 'feature'
created: '2026-11-27'
status: 'done'
baseline_commit: '28a145dda53c3d132d867b9b1315279111bf2158'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La hoja «Pregunta» de la 4.3b solo informa y tiene «Más tarde»; la lógica de los pasos (4.4a, `ServicioAportes`) no tiene pantalla. El cliente no puede responder.

**Approach:** La misma hoja (`HojaPregunta`, hueco `hueco-preguntas`) pinta el paso de `cuentas.Aportes.Flujo` y se rehace con `ServicioAportes.Cambiado`. Cada botón llama al método del servicio; la pantalla no decide transiciones.

## Boundaries & Constraints

**Always:**
- Diseño: `docs/diseno/capturas/11-pregunta-tras-espera.png` (paso 1) y `14-que-usaste.png` (pasos 2+), con la maqueta aprobada. Tokens de `Estilos/Tokens.uss`, claro y oscuro, escala de fuente al 200 %.
- **Cabecera** «PASO N DE M»: M = 1 (HasIdo) + 1 si hay más de una opción + 1 si hay alguna opción; N según el paso (`OtroPrecio` cuenta como el paso del precio). Con M = 1 no se muestra. Sin cabecera en Gracias.
- **HasIdo:** título «¿Has ido a {lugar}?», línea con la hora de la visita (la `Fecha` de la 4.3b); botones «Sí, he ido» (principal), «Más tarde» (secundario) y «No he ido» (texto).
- **Pasos 2+:** fila «‹ Atrás» (izquierda) y «Más tarde» (derecha) arriba.
  - `QueUsaste`: «¿Qué usaste en {lugar}?» + «Elige el servicio o la actividad.»; una fila-botón por `Flujo.Opciones`: nombre (con variante: «Concepto · condición», `FilaConcepto.TextoCondicion`) y a la derecha el precio (`FilaConcepto.TextoPrecio`) o «sin precio aún».
  - `TeCosto`: «¿Te costó {X}?» (`FormatoPrecio.Euros`) + nombre de lo elegido; «Sí, {X}» (principal) y «No, fueron…» (secundario). Con `Enviando`: botones desactivados y «Enviando…».
  - `OtroPrecio` (lo rellena la 4.5): título «¿Cuánto te costó?» y el texto «Muy pronto podrás decir el precio que pagaste.», solo con Atrás / Más tarde.
- **Gracias / GraciasNoFui:** la hoja se cierra sola (la pantalla llama a `ServicioAportes.MasTarde()`, que en esos pasos solo limpia) y sale `Toast` 3 s «¡Gracias por tu respuesta!» (no fue: «Gracias por avisar»).
- **Caducidad 7 días:** `ParametrosNegocio.VisitaHorasCaducidad` = 168 y en `firebase/firestore.rules:142` `duration.value(7, 'd')`; pruebas de 24/25 h de `aportes.test.js` (l.79, 83, 125, 292) y de `PruebasPreguntas` pasadas a 7 días; textos y comentarios que dicen «24 horas» → «7 días». No publicar las reglas (lo hace el usuario).
- **Error:** `ServicioAportes.VisitaSinRespuestas` → título «Esta visita ya no admite respuestas», texto «Han pasado más de 7 días desde que llegaste.» y un solo botón «Cerrar» (= `MasTarde`, que limpia). Otro error en `TeCosto` → línea de error «No se ha podido enviar. Inténtalo de nuevo.» encima de los botones, que siguen activos.
- **Atrás de Android** = `ServicioAportes.Atras()` (en el primer paso aplaza; en Gracias cierra). Tocar el velo = Más tarde (como hoy).
- **TalkBack:** el título es el primer foco en cada paso; cabecera, textos y botones declarados con `enModal`/`grupo`; las opciones se anuncian «nombre, precio, botón»; al cambiar de paso, `Reconstruir` y foco al título.
- Textos nuevos en `ClavesTexto` + `Textos_es-ES.asset` (vía `PrepararInterfaz`, como los de la 4.3b).

**Never:** sin regla de precio (4.5), tramos (4.6), pionero ni «+25 monedas» (4.7), valoración (4.8), recompensa (4.11) ni cambios en `FlujoPregunta`/`ServicioAportes` salvo un arreglo que la pantalla necesite y se anote. Sin animaciones nuevas.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Abrir | Pregunta abierta, lugar con 3 opciones | Hoja en HasIdo, «PASO 1 DE 3», foco en el título |
| Sí | «Sí, he ido» | QueUsaste, «PASO 2 DE 3», Atrás/Más tarde arriba |
| Elegir | Toca una opción con precio | TeCosto «¿Te costó 40 €?», «PASO 3 DE 3» |
| Una opción | Lugar con 1 concepto | «PASO 2 DE 2» en TeCosto |
| Sin conceptos | «Sí, he ido» | Gracias directamente; «PASO» no sale en HasIdo |
| Confirmar | «Sí, 40 €» | «Enviando…» desactivado → hoja cerrada y toast «¡Gracias por tu respuesta!» |
| No fui | «No he ido» | Hoja cerrada y toast «Gracias por avisar» |
| 6 días | Visita de hace 6 días | Sigue en pendientes; el emulador acepta el lote |
| 8 días | Visita de hace 8 días | Fuera de pendientes; el emulador rechaza el lote |
| Atrás | Android o «‹ Atrás» en TeCosto | QueUsaste |
| Atrás primer paso | Android en HasIdo | Hoja cerrada, sigue pendiente |
| Más tarde | Cualquier paso | Hoja cerrada, sigue pendiente |
| Caducada | Error `VisitaSinRespuestas` | Mensaje y «Cerrar» |
| Error red | Otro error en TeCosto | Línea de error, botones activos |

**Decisiones (27/11, usuario):**
1. Al terminar, opción B: se cierra sola con un toast de 3 s (la 4.11 pondrá la recompensa).
2. Las preguntas caducan a los **7 días**, no a las 24 h (app y reglas; el usuario las publicará).
3. Spec entero (~2.500 tokens).
4. Maqueta aprobada: https://claude.ai/artifact/Dd1N25rAiomUk8jHPAQa5n.

</frozen-after-approval>

## Code Map

- `Assets/Scripts/UI/HojaPregunta.cs` -- hoy: `Fecha`, `Titulo`, `Explicacion`, `MasTarde`, `Texto(...)`, `Hora(visita)`. Pasa a pintar un paso: método `Pintar(FlujoPregunta, error, enviando)` que vacía y rehace el contenido; exponer los elementos (cabecera, título, botones, filas de opción) para pruebas y TalkBack.
- `Assets/Scripts/UI/PantallaMapaPreguntas.cs` -- `PintarPregunta` (l.99) crea la hoja con `visitasPreguntas.MasTarde`; pasar a usar `cuentas.Aportes` (puede crearse después que la pantalla: `Arranque.cs:326`; engancharse a `Cambiado` cuando exista y soltarse en `OlvidarPreguntas`). Declarar TalkBack en cada repintado (`QuitarControles` + `Texto`/`Boton`, `Exclusivo`, `PedirFoco(Titulo)`). Ojo: en Gracias `PreguntaAbierta` ya es null pero el `Flujo` sigue: la hoja debe seguir abierta hasta `Limpiar` (Flujo null).
- `Assets/Scripts/UI/PantallaMapa.cs:3513` -- `Atras()`: con la hoja, `Aportes.Atras()` (si no hay servicio, `MasTarde` como hoy).
- `Assets/Scripts/Aplicacion/ServicioAportes.cs` -- API: `Flujo`, `Error`, `Enviando`, `Cambiado`, `HasIdo(bool)`, `Elegir(id)`, `OtroPrecio()`, `Atras()`, `MasTarde()`, `Confirmar()` (async). No cambiar su lógica.
- `Assets/Scripts/Dominio/FlujoPregunta.cs` -- `Paso`, `Opciones` (`ConceptoId`, `NombreConcepto`, `Condicion`, `Precio`, `ImporteCent`), `Elegida`.
- `Assets/Scripts/UI/FilaConcepto.cs:128,149` -- `TextoPrecio`, `TextoCondicion`; `FormatoPrecio.Euros`.
- `Assets/UI/PantallaMapa.uss` -- clases `preguntas-*` de la 4.3b; añadir las nuevas ahí.
- `Assets/Scripts/UI/ClavesTexto.cs` (l.23-38) + `Assets/Editor/PrepararInterfaz.cs` -- textos nuevos.
- `Assets/Scripts/Arranque/CapturaPruebas.cs:3040` -- `Preguntas()`: los lugares reales no tienen conceptos; para los pasos 2-3 hace falta un lugar sintético con conceptos y una variante (como `Variantes()` l.1745) que `ServicioAportes` encuentre (su `buscar` viene de `lugares.Buscar`).
- Caducidad: `Dominio/ParametrosNegocio.cs:18-19`, `Dominio/ReglaPreguntas.cs:12,17`, `Aplicacion/ServicioVisitas.cs:13,58` (comentarios), `Editor/PrepararInterfaz.cs:408` (`PreguntasCaducan`), `firebase/firestore.rules:142`, `firebase/pruebas/aportes.test.js:79,83,125,292`, `Tests/EditMode/PruebasPreguntas.cs`.
- Toast: `UI/Toast.cs` (`Mostrar(texto)`), ya usado por `PantallaMapa`.
- Pruebas: `Assets/Tests/EditMode/PruebasPreguntasEnPanel.cs` (modelo de panel) y `PruebasAportes.cs` (servicio con almacén en memoria).

## Tasks & Acceptance

**Execution:**
- [x] `UI/HojaPregunta.cs` -- pintar cada paso, error y envío.
- [x] `UI/PantallaMapaPreguntas.cs`, `UI/PantallaMapa.cs` -- enganche con `ServicioAportes`, Atrás, TalkBack por paso.
- [x] `UI/PantallaMapa.uss`, `UI/ClavesTexto.cs`, `Editor/PrepararInterfaz.cs`, `Localizacion/Textos_es-ES.asset` -- estilos y textos.
- [x] Caducidad (lista del Code Map) -- 7 días en la app, las reglas y sus pruebas.
- [x] `Arranque/CapturaPruebas.cs` -- en `Preguntas`, capturas `pregunta-has-ido`, `pregunta-que-usaste`, `pregunta-te-costo`, `pregunta-gracias` (toast), `pregunta-caducada` (claro y oscuro) y `pregunta-que-usaste-200` (alcanzable el final).
- [x] `Tests/EditMode/PruebasPreguntasEnPanel.cs` -- una prueba por fila de la matriz y TalkBack (primer foco, anuncio de opción).

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y no se rompe nada de preguntas, aportes, visitas ni cuentas.
- Dada la captura `-solo Preguntas`, cuando termina, entonces las imágenes coinciden con la maqueta, sin solapes, en claro, oscuro y 200 %.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPreguntas|PruebasPreguntasEnPanel|PruebasFlujoPregunta|PruebasAportes|PruebasVisitas|PruebasCuentas|PruebasTextos"` -- expected: todo en verde.
- En PowerShell: `cd firebase/pruebas; npm ci; npm test` -- expected: todas las reglas en verde.
- Build de PC (`PriceMap.EditorTools.ConfigurarAndroid.CompilarPcPruebas`, `-buildTarget Win64`) y `PriceMap.exe -captura <carpeta> -solo Preguntas` -- expected: sin errores en el registro.

## Implementation result (27/11/2026)

- Hoja conectada a ServicioAportes, enganche tardío, pasos y errores, navegación, toast de 3 s, textos localizados y accesibilidad por paso. No se modifica FlujoPregunta ni ServicioAportes. Se espera al evento Cambiado del servicio para no interrumpir sus notificaciones de respuesta.
- Caducidad de 168 h en la aplicación y de 7 días en las reglas locales. Las fechas anteriores a ayer muestran el día real de la visita.
- 505/505 pruebas EditMode con el filtro de Verification; 124/124 pruebas del emulador tras npm ci y npm test. Build Win64 correcta; captura -solo Preguntas terminada sin errores de aplicación. Revisadas las capturas de los pasos en claro, oscuro y 200 %, con final alcanzable.
- Galería local: `docs/diseno/4-4b/index.html`. Registros y XML: `Logs/implementacion-4-4b/4-4b/` (ignorados por git).
- Pendiente externo: comprobación de TalkBack en Android real; publicación de las reglas por el usuario. Sin commit, push ni publicación.

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Atrás de Android no hace nada en «Esta visita ya no admite respuestas» | medium | Tras `RechazarAporte`, `PreguntaAbierta` es null y `ServicioAportes.Atras` sale en `!Puede()`; no hay prueba | patch |
| 2 | Lugar desconocido: hoja con «Sí/No he ido» muertos y Atrás sin efecto | medium | `Flujo` null + `NoEncontrado`; `Pintar` lo trata como HasIdo; `HasIdo`/`Atras` salen en `!Puede()` | patch (con 1) |
| 3 | Si se abre otra pregunta con la hoja abierta, título y fecha siguen siendo de la visita anterior | medium | `PintarPregunta` reutiliza `PreguntaVista`, que guarda `visita`/`lugar` del constructor; `Confirmar` llama a `Seguir` con otra pregunta abierta | patch |
| 4 | La captura de la 4.3b (lista de pendientes, 200 % y comprobación del final) se borró | medium | `CapturaPruebas.Preguntas` ya no captura `preguntas-una/tres/lista*` | patch |
| 5 | TalkBack no anuncia el error de envío: el foco vuelve al título en cada repintado | medium | `PedirFoco(vista.Titulo)` siempre; la línea de error queda detrás | patch |
| 6 | Fecha de visitas de más de un día con formato que depende de la cultura y sin prueba | low | `ToString("dd/MM/yyyy, HH:mm")` sin cultura; `Horas_UsanElDiaLocal` solo prueba hoy/ayer; arreglo directo | patch |
| 7 | Captura: `indice.Add` lanza si el id ya está; sin comprobar servicios nulos | low | Arreglo directo (`indice[id] =` y salida con error) | patch |
| 8 | Captura con reflexión sobre campos privados | low | Solo la captura de PC; un renombre da NRE claro en el registro | rechazado |
| 9 | La captura deja los aportes del `Confirmar` en `almacenCaptura` | low | Ninguna rutina posterior lee `lugares/*/aportes` | rechazado |
| 10 | «Cerrar» en caducada lanza `PreguntaAplazada` de una visita descartada | low | Nadie escucha el evento todavía; arreglarlo añade una rama | rechazado |
| 11 | Error de `Elegir`/`HasIdo` no se muestra fuera de TeCosto | false | `Elegir` solo falla con ids que la pantalla no envía; `HasIdo(false)` fallido da `VisitaSinRespuestas`, que sí se pinta | rechazado |
| 12 | Velo o Atrás durante el envío cierran la hoja | false | `ServicioAportes.MasTarde/Atras` salen con `Enviando` | rechazado |
| 13 | Gracias cierra con `MasTarde` y podría dejar la visita pendiente | false | En Gracias `MasTarde` solo llama a `Limpiar`; la visita ya está respondida | rechazado |
| 14 | Servicio liberado con la hoja abierta deja botones muertos | false | `ServicioAportes` vive lo que la app; solo se libera al cerrarla | rechazado |
| 15 | Sin prueba justo en el límite de 168 h | low | Cliente y regla usan `<`; 6/8 días cubren el sentido | rechazado |
| 16 | «7 días» escrito a mano en textos | low | Textos traducibles; cambiar la constante es raro | rechazado |
| 17 | FR29 (24 h) en PRD/épicas y CLAUDE.md sin actualizar | low | Documentos de planificación y de contexto del agente | defer (se anota en el cierre) |
| 18 | Claves nuevas en PascalCase frente a kebab-case | low | Solo estilo; renombrar obliga a regenerar el asset | rechazado |
| 19 | «PASO 3 DE 3» se repite de TeCosto a OtroPrecio | false | Decisión del spec: OtroPrecio cuenta como el paso del precio | rechazado |
| 20 | `docs/diseno/4-4b` (galería, PNG y VERIFICACION.md) dentro del repositorio | low | Las capturas van en una página Artifact; se sacan del repositorio en el cierre | patch (Claude, sin código) |
| 21 | Comentario de «sin transición» borrado; listas públicas mutables | low | Cosmético | rechazado |

Parches 1–7 aplicados por Codex (28/11) y revisados; el 20 lo hizo Claude (galería fuera del repositorio). Verificación tras los parches: 509/509 con el filtro del spec, build Win64 correcta, captura `-solo Preguntas` sin errores (4.3b y 4.4b, claro, oscuro y 200 %). `npm test` no se repitió: los parches no tocan `firebase/` (124/124 antes).
