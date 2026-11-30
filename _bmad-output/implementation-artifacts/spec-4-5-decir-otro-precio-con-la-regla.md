---
title: 'Historia 4.5, parte 1: decir otro precio (lógica)'
type: 'feature'
created: '2026-11-30'
status: 'done'
baseline_commit: 'f2bd4a4f15f1143b8daae54c62defef588a3810f'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** En la pregunta de llegada, «No, fueron…» (y lo elegido sin precio fijo) lleva al paso `OtroPrecio`, que no tiene salida: el cliente no puede decir lo que pagó (FR25). Partida (usuario, 30/11): esta parte es la lógica sin pantalla; la regla de precio en la hoja es la 4.5b.

**Approach:** `FlujoPregunta` da el valor inicial de la regla y sabe terminar desde `OtroPrecio`; una regla pura convierte lo escrito («14,5») en céntimos; `ServicioAportes.EnviarOtro(importeCent)` manda el aporte con el mismo lote, espera y errores que `Confirmar`.

## Boundaries & Constraints

**Always:**
- **Valor inicial** (`FlujoPregunta.ImporteInicial`): X de lo elegido (fijo o «desde»); si no hay, el mínimo de su rango; si tampoco, `ParametrosNegocio.PrecioInicialCent` = 1000 (10 €).
- **Texto → céntimos** (regla pura): acepta «14», «14,5», «14,50», «14.5», con espacios y «€» alrededor; más de 2 decimales, texto, vacío → `NoValido`; 0 o negativo → `Cero`; más de `ParametrosNegocio.AporteMaximoCent` (100.000 €, el límite de las reglas de la 4.1) → `Alto`. Más un redondeo de céntimos al euro más cercano (lo usará la regla al arrastrar), nunca por debajo de 1 €.
- **Envío:** `EnviarOtro(importeCent)` solo en `OtroPrecio`; importe no válido → `Error = NoValido` sin enviar. Mismo comportamiento que `Confirmar` (8 s → Gracias, SinPermiso → `VisitaSinRespuestas` y visita descartada, otro error → se queda en el paso con el error, fallo tardío → `ServicioVisitas.Restaurar`, eventos `PreguntaRespondida`/`AporteCreado`), sacando a un método común el código compartido sin cambiar lo que hace `Confirmar`.
- **Tipo del aporte:** `Aporte.Tipo` pasa a ser `"confirmacion"` o `"distinto"` (la 4.11 da +15/+20 con «distinto»); `EnviarOtro` con importe igual a X → `"confirmacion"`. El tipo no se guarda en Firestore (forma fija de la 4.1).

**Decisiones (30/11, usuario):**
1. Las pastillas con precios ya aportados por otros se dejan para la 4.10 (la que lee los aportes públicos).
2. Partir en lógica (esta) y pantalla (4.5b: regla, teclado decimal, TalkBack ajustable, capturas).

**Never:** sin pantalla (el paso sigue con el texto «Muy pronto…» hasta la 4.5b), sin pastillas de aportados, tramos (4.6), pionero (4.7), valoración (4.8), monedas (4.11) ni cambios en las reglas de Firestore.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Desde TeCosto | «No, fueron…» con X = 40 € | `ImporteInicial` 4000 | N/A |
| Sin número | Elegido con rango 15–25 € | `ImporteInicial` 1500 | N/A |
| Sin nada | Elegido sin precio o «Consultar» | `ImporteInicial` 1000 | N/A |
| Leer | «14,5» / «14.50 €» / « 7 » | 1450 / 1450 / 700 | N/A |
| Leer mal | «14,555», «abc», «» | `NoValido` | N/A |
| Cero | «0», «-3» | `Cero` | N/A |
| Alto | «200000» | `Alto` | N/A |
| Redondeo | 1450 / 1449 / 30 | 1500 / 1400 / 100 | N/A |
| Enviar distinto | `EnviarOtro(1450)` con X = 40 € | Lote con `importeCent: 1450`; Gracias; `AporteCreado` tipo distinto | N/A |
| Enviar igual | `EnviarOtro(4000)` con X = 40 € | Aporte tipo confirmación | N/A |
| Enviar no válido | `EnviarOtro(0)` | Sigue en OtroPrecio | `Error = NoValido`, sin lote |
| Fuera de paso | `EnviarOtro` en TeCosto | Nada | N/A |
| Sin conexión | Lote sin respuesta 8 s | Gracias | Sigue en la cola |
| Caducada | SinPermiso | `VisitaSinRespuestas` | Visita descartada |
| Otro error | Fallo de red | Sigue en OtroPrecio | `Error` con el código |
| Atrás | En OtroPrecio | Paso anterior (TeCosto o QueUsaste) | N/A |

</frozen-after-approval>

## Code Map

- `Assets/Scripts/Dominio/FlujoPregunta.cs` -- añadir `ImporteInicial` (de `Elegida.ImporteCent` l.26 o `Elegida.Precio.Valor` con `FormaPrecio.Rango` → `MinCent`) y `Enviado()` (Exigir `OtroPrecio` → Gracias), como `Confirmar()` l.57. `Atras` l.59 ya sirve.
- `Assets/Scripts/Dominio/Aporte.cs` -- `Tipo` fijo l.12 → parámetro opcional del constructor (por defecto `"confirmacion"`), validado entre los dos valores.
- Dominio nuevo `ReglaImporte.cs` -- `Leer(string)` → céntimos o motivo (`NoValido`, `Cero`, `Alto`) y `RedondearEuro(int)`. Cultura invariante; sin textos de pantalla.
- `Assets/Scripts/Dominio/ParametrosNegocio.cs` -- `PrecioInicialCent = 1000` junto a `AporteMaximoCent` l.9.
- `Assets/Scripts/Aplicacion/ServicioAportes.cs` -- `Confirmar()` l.114-146: extraer el envío (crear aporte, `Enviando`, `WhenAny` con 8 s, sesión/turno, `Responder`/`RechazarAporte`, `Seguir`, `Observar`) a un método privado que reciban `Confirmar` y `EnviarOtro`; la transición final del flujo (`Confirmar()` o `Enviado()`) como parámetro. `Puede()` l.64 igual.
- `Assets/Scripts/Adaptadores/Firebase/AportesFirestore.cs` -- sin cambios (no guarda el tipo).
- Pruebas: `Tests/EditMode/PruebasFlujoPregunta.cs` (flujo y lugares de prueba), `PruebasAportes.cs` (servicio con `AlmacenEnMemoria` y `ResponderLote`); regla de importe en `PruebasFlujoPregunta.cs` o un archivo nuevo `PruebasReglaImporte.cs`.

## Tasks & Acceptance

**Execution:**
- [x] `Dominio/ReglaImporte.cs`, `FlujoPregunta.cs`, `Aporte.cs`, `ParametrosNegocio.cs` -- lectura del texto, redondeo, valor inicial, `Enviado`, tipo.
- [x] `Aplicacion/ServicioAportes.cs` -- `EnviarOtro` sobre el envío común.
- [x] `Tests/EditMode/PruebasFlujoPregunta.cs`, `PruebasAportes.cs` y `PruebasReglaImporte.cs` -- una prueba por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y no se rompe nada de preguntas, aportes, visitas ni cuentas (las pruebas de `Confirmar` siguen igual).

## Implementation Notes

- Implementado el 30/11/2026. `ReglaImporte.Leer` devuelve `LecturaImporte` con `ImporteCent` o `MotivoImporte`; análisis con cultura invariante y sin separadores de miles.
- `EnviarPrecio` comparte el envío y recibe la transición final. Se conserva el constructor anterior de `Aporte`, añadiendo `tipo` opcional después de `id`.
- Sin cambios en pantalla, adaptador de aportes ni reglas de Firestore.

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | `RedondearEuro` desborda cerca de int.MaxValue y no limita al tope | low | `((long)cent+50)/100*100` con cast a int sin tope; arreglo directo con `Math.Min` | patch |
| 2 | `Leer` rechaza «14,» y «,5» a medio escribir | low | La regex exige dígitos a ambos lados; con el teclado decimal es habitual confirmar «14,» | patch |
| 3 | `EnviarOtro` sin prueba por el camino sin X (QueUsaste → rango) | medium | Todas las `Otro_*` van por TeCosto con `ImporteCent` puesto (hueco de verificación) | patch |
| 4 | La fila «Sin nada» incluye «Consultar» y la prueba solo usa una fuente vacía | low | Caso 4 de `Otro_ImporteInicialYSalida` = `new FuentesPrecio(default)` | patch |
| 5 | El tope de 100.000 € contradice «sin tope» de FR25 en `epics.md` | low | El tope viene de la 4.1 (aprobado); los documentos de planificación no lo dicen | defer |
| 6 | Valor inicial no enviable si el precio es 0 o pasa del tope | low | Ningún precio de `lugares.json` es 0; añadir el límite es una guarda nueva | rechazado |
| 7 | Menos Unicode (U+2212) da NoValido en vez de Cero | low | El teclado decimal de Android no lo escribe | rechazado |
| 8 | Atrás desde OtroPrecio con una sola opción sin precio vuelve a HasIdo | false | Es el paso anterior; la matriz lista los casos más comunes entre paréntesis | rechazado |
| 9 | Sin precio previo, todo envío es «distinto» y la 4.7 podría premiar doble | false | Decisión del spec (distinto salvo igual a X); el pionero tendrá su propio tipo en la 4.7 | rechazado |
| 10 | Falta prueba de «desde» igual a X → confirmación | low | Misma comparación con `ImporteCent` que el fijo, ya probado | rechazado |
| 11 | Entrada pendiente con 3 pastillas y no 4 | low | El borrador nunca se aprobó; el número lo fijará la 4.10 | rechazado |
| 12 | `Otro_ImporteInicialYSalida` prueba demasiado a la vez | low | Solo estilo | rechazado |
| 13 | `Leer` acepta «+14» y «€€14€€» | low | Inofensivo; el resultado es correcto | rechazado |
| 14 | `default(LecturaImporte)` sin `Ok` ni motivo | low | Solo se construye con `Leer` | rechazado |
| 15 | `EnviarOtro` pierde el motivo Cero/Alto | false | El spec pide `NoValido` en el servicio; la pantalla valida antes con `ReglaImporte` | rechazado |
| 16 | `EnviarPrecio` lee `Flujo` sin copia local | false | `Flujo.Elegida` y `Flujo.Confirmar/Enviado` se leen antes del primer `await`; `Puede()` bloquea cambios mientras `Enviando` | rechazado |
| 17 | `sprint-status` dice «en curso» y el spec dice revisión | false | Se actualiza al cerrar (paso 5) | rechazado |
| 18 | Huecos de redacción del spec | low | Arreglarlo es editar el spec | rechazado |
| 19 | Párrafo de avance de la memoria en mal sitio | low | Partía la explicación de §4.5 | patch (Claude, sin código) |
| 20 | `.meta` nuevos sin salto de línea final | low | Unity los acepta así | rechazado |

Parches 1–4 aplicados por Codex (30/11) y revisados; el 19 lo hizo Claude. Verificación tras los parches: 563/563 con el filtro del spec.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasFlujoPregunta|PruebasAportes|PruebasReglaImporte|PruebasPreguntas|PruebasVisitas|PruebasCuentas"` -- expected: todo en verde.

**Resultado (30/11/2026):** 555/555 pruebas EditMode correctas, 0 fallos. XML: `Logs/spec-4-5.xml`; registro: `Logs/spec-4-5.log`. `git diff --check` correcto. Pruebas existentes de `Confirmar` conservadas; añadidas comprobaciones de errores tardíos, sesión, reintento y forma del lote para `EnviarOtro`. Sin commit ni publicación.
