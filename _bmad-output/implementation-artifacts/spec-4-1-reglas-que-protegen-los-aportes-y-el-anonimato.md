---
title: 'Historia 4.1: reglas que protegen los aportes y el anonimato'
type: 'feature'
created: '2026-11-18'
status: 'done'
baseline_commit: 'bcde83daa402ae430dfecbf144908dd0695f6ac8'
route: 'dispatch'
review_loop_iteration: 1
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Antes de dejar aportar, el servidor debe garantizar que solo aporta quien visitó el sitio, una vez, sin rastro del autor en lo público y sin poder modificar nada después (AD-4, AD-6, AD-17, FR30, FR39).

**Approach:** Ampliar `firebase/firestore.rules` con visitas, aportes públicos y copia privada, y probar cada caso con el emulador. Solo reglas y pruebas; la app las usa desde la 4.2.

## Boundaries & Constraints

**Always:**
- **Visita** `usuarios/{uid}/visitas/{visitaId}`:
  - `visitaId` = `<lugarId>_<AAAAMMDD>` (validado con regex y con el `lugarId` del documento).
  - Campos exactos: `lugarId`, `creado` (= `request.time`), `aporteHecho` (false al crear), `estado` ('nueva'|'pendiente'|'respondida'|'descartada') y, solo al gastarla, `aporteId` (decisión 3).
  - Solo la crea un cliente (`esCliente()`, 3.4). Solo se actualizan `aporteHecho` (false → true, únicamente en el lote del aporte, junto con `aporteId`) y `estado`.
- **Aporte público** `lugares/{lugarId}/aportes/{aporteId}`:
  - Campos exactos: `lugarId`, `conceptoId`, `forma` ('fijo'|'rango'|'desde'), `importeCent` (int > 0) o `minCent` (int > 0) y `maxCent` (int > `minCent`, o null solo en el tramo abierto), `creado` (= `request.time`). Cualquier otro campo se rechaza; ningún dato del autor.
  - Solo en un lote con la copia privada del mismo `aporteId`: la regla usa `request.auth.uid` sin guardarlo y comprueba con `getAfter` que existe `usuarios/{uid}/aportes/{aporteId}` con los mismos `lugarId`, `conceptoId` y valores (pregunta 1).
- **Copia privada** `usuarios/{uid}/aportes/{aporteId}`: mismos campos + `visitaId`; solo el dueño; solo crear. Su regla lee `visitaId` y comprueba con `get`/`getAfter` que la visita es del mismo usuario y lugar, tiene < 24 h, tenía `aporteHecho == false` antes del lote y pasa a `true` en el mismo lote.
- **Inmutables:** update y delete denegados en aportes públicos y privados (AD-4).
- **Lectura:** públicos, cualquiera (incluso sin sesión); privados, solo el dueño.
- **Pruebas** en `firebase/pruebas/aportes.test.js`, una por fila de la matriz.

**Decisiones (26/11):**
- Pregunta 1 → A: el aporte público y la copia privada llevan el mismo `aporteId` aleatorio (20 alfanuméricos); lo público no guarda nada del autor.
- Pregunta 2 → A: el dueño puede borrar sus visitas y copias privadas **solo si `usuarios/<uid>` ya no existe** (dentro de «Borrar cuenta»); es la única excepción a «Inmutables». Los aportes públicos no se borran nunca y se quedan anónimos. Filas extra en la matriz: borrar visita o copia privada con el documento del usuario → denegado; sin él → permitido.
- Revisión, pregunta 1 → decisión 3: al gastar la visita se le pone `aporteId` (el id del aporte); la copia privada solo vale si `getAfter(visita).aporteId` es su propio id, y la visita solo pasa a `aporteHecho: true` con un `aporteId` cuya copia privada existe tras el lote. Así de un lote solo sale un aporte por visita.
- Revisión, pregunta 2 → decisión 4: se acepta y documenta en el «resquicio conocido» de `LEEME.md` que borrar `usuarios/<uid>` y la visita y rehacerlos permite volver a aportar (pierde monedas y XP; con un cliente trucado ya se puede fingir la visita; lo frenan la 4.10 y la reputación).

**Never:** sin campos de autor en lo público, sin Cloud Functions.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Crear visita | Cliente, id `clinica-areas_20261118` | Permitido |
| Visita id mal | `clinica-areas_2026` | Denegado |
| Segunda visita | Mismo lugar y día | Denegado (ya existe) |
| Negocio crea visita | `tipo: negocio` | Denegado |
| Aporte en lote | Visita < 24 h, `aporteHecho` false→true, copia privada | Permitido |
| Aporte sin visita | Lote sin visita | Denegado |
| Visita vieja | Visita de hace 25 h | Denegado |
| Segundo aporte | Visita con `aporteHecho` true | Denegado |
| Campo extra | Aporte con `uid` | Denegado |
| Importe 0 | `importeCent: 0` | Denegado |
| Modificar aporte | Update | Denegado |
| Borrar aporte | Delete | Denegado |
| Leer público | Sin sesión | Permitido |
| Dos parejas, una visita | Un lote con dos aportes que citan la misma visita | Denegado |
| Visita sin aporte | `aporteHecho: true` con `aporteId` sin copia privada | Denegado |
| Visita ajena | Otro cliente crea o actualiza la visita de A | Denegado |

</frozen-after-approval>

## Code Map

- `firebase/firestore.rules` -- hoy: `esDueno`, `esCliente()` (lee `usuarios/<uid>.tipo`), `usuarios/{uid}`, `usuarios/{uid}/favoritos/{id}` y el comodín `usuarios/{uid}/{coleccion}/{resto=**}` (todo al dueño salvo favoritos). Los `allow` se suman: el comodín **se quita** (deferred-work, 3.2) y quedan solo subcolecciones con nombre (`favoritos`, `visitas`, `aportes`). `lugares` no está abierto aún. No tocar `usuarios/{uid}` ni `favoritos`.
- `firebase/pruebas/reglas.test.js` -- 56 pruebas actuales (`node:test` + `@firebase/rules-unit-testing`, `initializeTestEnvironment`, ayudante `todoDenegado`). Las que contaban con el comodín (otra subcolección cualquiera del dueño permitida) se cambian a denegadas. Reusar su arranque del emulador.
- `firebase/pruebas/package.json` -- script `test`; añadir `aportes.test.js` si no lo coge un patrón.
- `firebase/LEEME.md` -- describir las nuevas colecciones y que el comodín ya no existe.
- `ServicioCuentas.DocumentosDe` (Unity) -- hoy borra favoritos y al final `usuarios/<uid>`. No se toca aquí (ver Design Notes).

## Tasks & Acceptance

**Execution:**
- [x] `firebase/firestore.rules` -- quitar el comodín (dejando en el comentario el porqué: los `allow` se suman y visitas/aportes deben ser inmutables, AD-6); añadir `visitas`, `aportes` privados y `lugares/{lugarId}/aportes` con funciones de validación (`visitaValida`, `aporteValido`, `valoresValidos`) y la decisión 3 -- AD-4/6/17, FR30, FR39.
- [x] `firebase/pruebas/aportes.test.js` -- una prueba por fila de la matriz, más: copia privada sin público y público sin copia (denegados), forma `rango` con `maxCent` null denegada y tramo abierto `desde` permitido, `maxCent <= minCent` denegado, importe por encima del tope denegado, update de `estado` permitido, `aporteHecho` true→false denegado, leer copia privada ajena denegado, subcolección desconocida denegada, `lugarId` del aporte distinto del de la ruta denegado, visita de otro lugar **sembrada de verdad** y sin gastar (denegado por el lugar, no por no existir), visita de ayer fuera de la madrugada denegada. Sembrar un segundo cliente `C` para las pruebas de visita ajena. Fijar la fecha una vez por prueba (no recalcular `Date.now()` en cada ayudante).
- [x] `firebase/pruebas/reglas.test.js` -- ajustar las pruebas del comodín; seguir comprobando que `set` en `lugares/x/aportes/<id>` con datos basura se deniega (con y sin sesión) y que las subcolecciones anidadas (`favoritos/x/notas`, `visitas/x/notas`, `aportes/x/notas`) quedan denegadas.
- [x] `firebase/LEEME.md` -- documentar las colecciones, la decisión 3 y el resquicio de la decisión 4. **Escribirlo en UTF-8 y sin pasar el texto por PowerShell** (un `$` sin escapar pegó el archivo entero dentro de la regex; los acentos salieron como «?»).

**Acceptance Criteria:**
- Dada la suite de reglas con el emulador, cuando se ejecuta `npm test`, entonces pasan todas (las 56 anteriores ajustadas y las nuevas).
- Dado un lote de aporte válido, cuando se lee el aporte público, entonces no contiene ningún campo con el uid ni otro dato del autor.

## Implementation Notes

- Iteración 1 (Codex): reglas, comodín quitado, pruebas anteriores ajustadas y LEEME; 98 pruebas en verde (56 + 42). Codex avisó de que varias parejas en un lote pueden gastar la misma visita. Node 26.13.1: npm avisa de que superstatic declara Node 20/22/24; 19 vulnerabilidades en dependencias bloqueadas, sin cambios. Código revertido tras la revisión (copia en el scratchpad de la sesión).

## Spec Change Log

- **Revisión 1 (26/11), intent_gap.** Hallazgos: (1) un lote con N parejas gasta una visita y crea N aportes; (2) borrar `usuarios/<uid>`, borrar la visita y rehacer ambos permite aportar sin límite. Ambos tocan los campos exactos de la visita (bloque congelado). Código revertido; vuelta al paso 2.
  - KEEP: estructura de las reglas (`identificadorValido`, `dosDigitos`, `fechaUTC`, `visitaValida`, `valoresValidos`, `aporteValido(d, id, privado)`, `parejaIgual` con `diff().affectedKeys().hasOnly(['visitaId'])`, `visitaConsumida` con `get`/`getAfter`); `!exists` del otro lado antes del lote; ayudantes `preparar`/`lote` de `aportes.test.js`; ids de 20 caracteres exactos.
  - Enmendado: decisiones 3 y 4 en el bloque congelado (con el usuario); Design Notes (visita de ayer solo de madrugada, tope de importes, un aporte por visita); tareas de pruebas (hallazgos 8–11) y comentario del comodín (14).
  - Evitar: escribir `LEEME.md` con `$` sin escapar en PowerShell (pegó el archivo dentro de la regex) y sin UTF-8 (acentos en «?»).

## Review Triage Log

| # | Hallazgo | Veredicto | Ruta |
|---|----------|-----------|------|
| 1 | Varias parejas en un lote gastan la misma visita (casos límite, Codex) | high: `visitaConsumida` solo mira antes/después de la visita, y todas las parejas ven false→true | intent_gap |
| 2 | Borrar `usuarios/<uid>` + visita y rehacerlos da aportes sin límite (ciego, casos límite) | medium: reglas de borrado + creación de `usuarios/<uid>` de la 3.4 lo permiten | intent_gap |
| 3 | `LEEME.md` duplicado dentro de la regex y acentos en «?» (los tres) | high: comprobado en disco | patch |
| 4 | Visita de hoy y de ayer a la vez: dos aportes al día (ciego) | medium: la regla acepta ambos ids siempre | bad_spec (Design Notes) |
| 5 | Importes sin tope, inmutables (ciego, casos límite) | medium | bad_spec (Design Notes) |
| 6 | Lectura en lista de `lugares/*/aportes` sin límite gasta la cuota Spark (ciego) | medium; depende de cómo lea la 4.9 | defer |
| 7 | `update` de visita sin `esCliente()` (casos límite) | low: `esDueno` basta, un negocio no tiene visitas | rechazado |
| 8 | Ninguna prueba con un segundo cliente contra visitas ajenas (huecos) | medium: quitar `esDueno` no rompe ninguna prueba | patch |
| 9 | Fecha recalculada en cada llamada: falla cerca de medianoche UTC (los tres) | low, arreglo directo | patch |
| 10 | «visita de otro lugar» pasa porque la visita no existe (ciego, casos límite) | medium: no prueba la comprobación de lugar | patch |
| 11 | `reglas.test.js` ya no comprueba `set` denegado en `lugares/x/aportes` ni subcolecciones anidadas de favoritos/visitas/aportes (ciego) | low, arreglo directo | patch |
| 12 | Borrado de cuenta en Unity con el orden viejo (ciego) | false para esta historia: no hay visitas hasta la 4.2; ya en deferred-work | rechazado |
| 13 | Falta `docs/memoria-tfg.md` y CLAUDE.md (ciego) | false: se actualizan al cerrar la historia | rechazado |
| 14 | Se perdió el porqué del cambio del comodín en el comentario (ciego) | low, arreglo directo | patch |
| R2-1 | `cambioVisitaValido` no exige que la copia privada apunte a la visita que se gasta (los tres) | medium: V1 se marca con el aporte de V2 | patch (hecho) |
| R2-2 | `visitaId` de la copia privada sin formato, va a una ruta (ciego, casos límite) | low, arreglo directo | patch (hecho) |
| R2-3 | `!exists` del usuario mira antes del lote: no se puede borrar todo en un lote (casos límite) | low, arreglo directo (`existsAfter`) | patch (hecho) |
| R2-4 | `Restaurar` a medio borrado deja visitas imposibles de borrar (ciego, casos límite) | medium, en Unity (4.2) | defer |
| R2-5 | Rama de madrugada solo se prueba en su franja; aserción cambia con la hora (los tres) | low; el emulador no fija `request.time` | defer |
| R2-6 | Sin prueba del borde de 24 h ni de `rango`/`desde` con campos de más o sin `maxCent` (ciego) | low, pruebas directas | patch (hecho) |
| R2-7 | Pruebas duplicadas (ciego) | low, inofensivo | rechazado |
| R2-8 | Estados de la visita en cualquier orden y updates sin `usuarios/<uid>` (ciego) | low: el flujo de estados es de la 4.3; solo afecta al dueño | rechazado |
| R2-9 | Lectura en lista sin límite (ciego) | carried: ya diferido en la revisión 1 | defer |
| R2-10 | Funciones nuevas sin comentarios de las comprobaciones cruzadas (ciego) | low, arreglo directo | patch (hecho) |

## Design Notes

- **Fecha del id:** `AAAAMMDD` es la fecha **UTC**; la regla acepta la del día de `request.time` y, **solo si `request.time.hours() < 3`**, también la del día anterior (una visita creada sin conexión puede sincronizar pasada la medianoche; fuera de esa franja no hay dos visitas al día). Construir la cadena con `request.time.year()/month()/day()` con ceros a la izquierda.
- **Tope de importes:** `importeCent`, `minCent` y `maxCent` ≤ 10.000.000 (100.000 €): los aportes no se pueden corregir.
- **`lugarId`/`conceptoId`:** los lugares viven en el JSON de la app, no en Firestore; solo se valida formato (`^[a-z0-9-]{1,60}$`).
- **`forma`:** `fijo` → solo `importeCent`; `rango` → `minCent` y `maxCent` no nulo; `desde` → `minCent` y `maxCent` null (tramo abierto «Más de 50 €», 4.6).
- **Un aporte por visita (decisión 3):** el lote es: aporte público + copia privada (`visitaId`) + `update` de la visita `{aporteHecho: true, aporteId}`. Regla de la visita: `aporteId` solo aparece en el paso false→true, cumple `^[A-Za-z0-9]{20}$` y `existsAfter(usuarios/<uid>/aportes/<aporteId>)`; después ni `aporteHecho` ni `aporteId` cambian. Copia privada: además de lo anterior, `getAfter(visita).data.aporteId == aporteId`. Las pruebas de 4.2 en adelante deben crear la visita sin `aporteId`.
- **Sin conexión (4.9):** si el lote sincroniza pasadas 24 h de la visita, se rechaza; lo resuelve la 4.9.
- **Borrar la cuenta:** decisión 2. La 4.2 debe añadir visitas y copias privadas a `DocumentosDe` y borrar `usuarios/<uid>` **antes** que ellas (hoy va el último); se anota en deferred-work.
- **Monedas y XP:** siguen bloqueados al actualizar; los abre la 4.11.

## Verification

**Commands:**
- `cd firebase/pruebas && npm ci && npm test` (en PowerShell; puerto 8080 libre) -- expected: todas en verde.
