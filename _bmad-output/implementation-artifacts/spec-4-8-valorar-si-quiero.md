---
title: 'Historia 4.8, parte 1: valorar si quiero (lógica y reglas)'
type: 'feature'
created: '2026-11-30'
status: 'done'
baseline_commit: '48592bb5b9c52b88a076ead7524239e742613a3b'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** En hostelería y ocio el cliente puede querer opinar del sitio, nunca obligado (FR28); hoy, tras aportar, la pregunta termina sin ofrecerlo.

**Approach:** Tras un aporte correcto en Hostelería u Ocio, el flujo pasa a un paso opcional `Valorar` con tres criterios de 1 a 5; enviar guarda una valoración anónima en lote, saltar no guarda nada. Esta parte es dominio, servicio, adaptador y reglas; la pantalla (estrellas, TalkBack, capturas) es la 4.8b.

## Boundaries & Constraints

**Always:**
- **Criterios** (`CriteriosValoracion.De(Plantilla)`, Dominio): Hostelería → `calidad`, `servicio`, `ambiente`; Ocio → `instalaciones`, `atencion`, `calidad-precio`; ServicioLocal → ninguno (sin paso).
- **Flujo:** tras `Confirmar`/`Enviado` (también tramo y pionero de ocio), si hay criterios → `Valorar`; si no → `Gracias` como hoy. Desde `Valorar`: enviar correcto → `Gracias`; `Saltar` → `Gracias`. `Atras` y `MasTarde` en `Valorar` equivalen a `Saltar`. El aporte ya cuenta desde que se envió (`PreguntaRespondida`, `AporteCreado` y `visitas.Responder` como hoy).
- **Valoración:** solo criterios puntuados, cada uno entero 1..5, al menos uno; id de 20 alfanuméricos aleatorio.
- **Lote (decisión 1):** como los aportes (4.1). `lugares/<id>/valoraciones/<vid>` con exactamente `lugarId`, `criterios` (mapa) y `creado` (hora del servidor), sin autor; copia privada `usuarios/<uid>/valoraciones/<vid>` igual + `visitaId`; visita: `valoracionId = <vid>`. Las reglas cruzan las tres (`getAfter`), como `visitaConsumida`/`cambioVisitaValido`.
- **Reglas:** visita propia con `aporteHecho == true`, sin `valoracionId` antes, `creado` hace < 7 días (**decisión 2**); criterios solo de la lista de su plantilla no se pueden comprobar en reglas → basta con claves `^[a-z-]{1,20}$`, como mucho 3, valores enteros 1..5, al menos uno. Pública: lectura libre, solo crear. Privada: leer/borrar como la copia de aportes.
- **Envío:** misma espera de 8 s y misma forma de error que el aporte; `SinPermiso` → `Gracias` sin guardar (ya no se puede valorar); otro error → sigue en `Valorar` con `Error` (reintentar o saltar). Evento `Valorado(Valoracion)` solo al enviar bien (para la 4.11).

**Decisiones (30/11, usuario):** 1) enlace como los aportes (copia privada); 2) plazo de 7 días, como la pregunta; 3) cerrar la hoja en `Valorar` = Saltar, no se vuelve a ofrecer. Historia partida: pantalla en la 4.8b.

**Never:** pantalla (en la 4.8b; hasta entonces basta con que la hoja no falle en `Valorar`), comentarios de texto, valoración obligatoria, mostrar valoraciones en la ficha, monedas/XP, borrar las copias privadas con la cuenta (pendiente junto con las de aportes en `deferred-work`).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Hostelería | Tramo enviado | `Valorar` con calidad, servicio, ambiente | N/A |
| Ocio | Aporte enviado en ocio (con conceptos o pionero) | `Valorar` con instalaciones, atencion, calidad-precio | N/A |
| Servicio local | Aporte en una clínica | `Gracias`, sin `Valorar` | N/A |
| Saltar / Atrás / Más tarde | En `Valorar` | `Gracias`; nada escrito; sin `Valorado` | N/A |
| Enviar parcial | Solo calidad 4 | Lote con `criterios: {calidad: 4}`; `Gracias`; `Valorado` | N/A |
| Sin puntuar | Ninguno | No envía | `NoValido` |
| Valor fuera | calidad 6 o 0 | No envía | `NoValido` |
| Fallo de red | Lote falla | Sigue en `Valorar` con `Error` | Reintentar o saltar |
| Regla doble | Segunda valoración de la visita | Denegado (emulador) | N/A |
| Regla valor 6 / 4 claves / sin aporte / 8 días / con autor | Lote así | Denegado (emulador) | N/A |
| Regla buena | Visita con aporte, 1 criterio | Permitido (emulador) | N/A |

</frozen-after-approval>

## Code Map

- `Dominio/PasoPregunta.cs` -- `Valorar` al final del enum.
- `Dominio/FlujoPregunta.cs` (l.38-96) -- guardar los criterios de la plantilla en el constructor; `Enviado()` (l.87-90) y `Confirmar()` (l.92) van a `Valorar` si hay criterios; `Saltar()`; `Criterios`; `Atras()` (l.94) en `Valorar` no retrocede (lo trata el servicio).
- Nuevos `Dominio/CriteriosValoracion.cs` y `Dominio/Valoracion.cs` (id como `Aporte`; validación 1..5, ≥ 1).
- `Aplicacion/ServicioAportes.cs` -- `Seguir` (l.48-65): con `PreguntaAbierta == null` no limpiar el flujo en `Valorar` (como en `Gracias`); `Terminada()` (l.123) sin `Valorar`; `Atras`/`MasTarde` en `Valorar` → `Saltar`; nuevos `Valorar(IReadOnlyDictionary<string,int>)` y `Saltar()`, que no usan `Puede()` (la visita ya está respondida) sino flujo en `Valorar` + misma sesión; reutilizar la espera de `EnviarPrecio` (l.149-180) sin `visitas.Responder`. Evento `Valorado`.
- `Aplicacion/IAportes.cs` + `Adaptadores/Firebase/AportesFirestore.cs` -- `Valorar(uid, visita, valoracion)` con `EscribirLote` de tres rutas (modelo: `Crear`, l.11-26).
- `firebase/firestore.rules` -- `cambioVisitaValido` (l.155-166): rama nueva solo `valoracionId`; `match` de `usuarios/{uid}/valoraciones/{id}` y `lugares/{lugarId}/valoraciones/{id}` (modelo l.173-190). `visitaValida` (l.93-101) no cambia. Pruebas nuevas en `firebase/pruebas/valoraciones.test.js` (modelo `aportes.test.js`).
- `UI/HojaPregunta.cs` -- solo lo mínimo para que `Valorar` no rompa la hoja (título y «Saltar»).
- Pruebas: `PruebasFlujoPregunta.cs`, `PruebasAportes.cs` (lote con `AlmacenEnMemoria`), y comprobar que `PruebasPreguntasEnPanel` sigue en verde tras cambiar el fin de hostelería/ocio.

## Tasks & Acceptance

**Execution:**
- [x] `Dominio/*` -- criterios, valoración, paso y flujo.
- [x] `Aplicacion/ServicioAportes.cs`, `IAportes.cs`, `AportesFirestore.cs` -- valorar/saltar y lote.
- [x] `firebase/firestore.rules` + `firebase/pruebas/valoraciones.test.js` -- reglas.
- [x] `UI/HojaPregunta.cs` (mínimo) y pruebas EditMode -- una por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite filtrada y la de reglas, cuando se ejecutan, entonces cada fila de la matriz pasa y nada de preguntas, aportes, visitas ni cuentas se rompe.

## Implementation Notes

- Las reglas aceptan solo las seis claves conocidas (`calidad`, `servicio`, `ambiente`, `instalaciones`, `atencion`, `calidad-precio`), más estricto que `^[a-z-]{1,20}$`; el servicio rechaza antes (`NoValido`) las claves que no son de la plantilla, así que nada válido en la app lo deniega el servidor.
- Implementación encontrada ya hecha en el árbol al retomar (1/12); la única corrección previa a la revisión fue una prueba (`Valoracion_CriteriosPorPlantilla_YOpcional`: con un concepto, «Sí» salta a `TeCosto`).

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Copia privada de la valoración borrable siempre (`firestore.rules:218`, `request.resource == null`) | medium | En un borrado `request.resource` es null: la condición `!existsAfter(usuarios/uid)` nunca se aplica; aportes separa read y delete (l.179/186). | patch |
| 2 | `Valorar` sin try/catch: una excepción deja `Enviando` para siempre | medium | `EnviarPrecio` usa `Enviar` con catch → `Desconocido` (l.207-211); `Valorar` llama directo (l.160). `AlmacenFirestore` hoy captura, pero el puerto no lo garantiza. | patch |
| 3 | Con otra pregunta pendiente se pierde `Valorar` | medium | `EnviarPrecio` l.203 llama a `Seguir`, que en la rama `visita?.Id != abierta.Id` crea otro flujo y tira el paso `Valorar`. | patch |
| 4 | Claves fuera de los criterios del lugar → `SinPermiso` → «Gracias» en silencio | medium | `Valoracion` solo mira el patrón; las reglas solo aceptan seis claves; `SinPermiso` salta sin aviso. | patch |
| 5 | `Valorar` no mira `Borrando` ni vuelve a mirar `EsCliente` tras esperar | low | `Saltar`/`Puede()` sí miran `Borrando`; `EnviarPrecio` l.185 vuelve a mirar `EsCliente`. Arreglo directo. | patch |
| 6 | Atrás/Más tarde no cierran `Valorar` si `Saltar` sale antes (`Borrando`) | low | `Saltar` l.172 sale con `Borrando`; saltar no escribe nada, así que no necesita esas guardas. Arreglo directo. | patch |
| 7 | Fallo tardío (> 8 s) con `Valorado` ya lanzado | medium (sin verificar el daño hasta la 4.11) | Mismo patrón que `AporteCreado` + `Observar`; deshacer un evento ya lanzado exige superficie nueva para la 4.11. | defer |
| 8 | Reglas permiten mezclar criterios de las dos plantillas | low | Cierto, pero con el n.º 4 la app nunca lo envía y el daño es una valoración rara de un cliente malicioso; el arreglo añade complejidad a las reglas. | reject |
| 9 | `Valorar` en medio del enum, no al final | false | Nada usa el valor numérico de `PasoPregunta` (grep de `(int)…Paso`/`(PasoPregunta)` vacío). | reject |
| 10 | Prueba de panel de tramos ahora síncrona, posible inestabilidad | false | Corrió y pasó: el `SetResult` del `TaskCompletionSource` ejecuta la continuación en línea. | reject |
| 11 | `ServicioLocal_NoPideValoracion` no espera `Confirmar` | low | `Confirmar` es `async Task`; funciona porque el almacén falso responde en el acto. Arreglo directo (`await`). | patch |
| 12 | Textos de la hoja en código y criterios como ids | low | El spec pide solo lo mínimo hasta la 4.8b, que rehace la vista. | reject |
| 13 | Memoria del TFG, CLAUDE.md y aviso de reglas sin publicar | false | Se hacen en el cierre (paso 5), no en el diff. | reject |
| 14 | Estilo de `valoraciones.test.js` (líneas apretadas, prueba «con autor» duplica `lote`) | low | Cosmético, sin daño. | reject |
| 15 | Prueba del lote no mira las rutas privada y de visita | medium (gap) | `ValoracionParcial_LoteExacto_GraciasYEvento` solo mira `publico.ruta`. | patch |
| 16 | Sin prueba de la espera de 8 s en `Valorar` | medium (gap) | Ninguna prueba de valoración usa `esperar` controlado. | patch |
| 17 | Reglas sin pruebas de: otro lugar, `negocio`, otro usuario, lote incompleto, `valoracionId` repetido, valor 4,5, clave fuera, borrado de la copia privada | medium (gap) | `valoraciones.test.js` solo usa el lote completo de A en `bar`. | patch |
| 18 | Pionero de ocio → `Valorar` sin prueba de servicio | low (gap) | Solo se mira `ocio.Criterios` en el dominio. | patch |

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPreguntas|PruebasPreguntasEnPanel|PruebasFlujoPregunta|PruebasAportes|PruebasVisitas|PruebasCuentas|PruebasArranque"` -- expected: todo en verde.
- `cd firebase/pruebas && npm ci && npm test` (PowerShell; emulador, proyecto ficticio; no publicar) -- expected: todo en verde.
