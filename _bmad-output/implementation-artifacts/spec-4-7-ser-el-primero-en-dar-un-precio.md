---
title: 'Historia 4.7, parte 1: ser el primero en dar un precio (lógica)'
type: 'feature'
created: '2026-11-30'
status: 'done'
baseline_commit: '4a84c4a76ec023b5895ad12c61cfc6e371370675'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** En un sitio sin precio que no es de hostelería (ChemaBarber, una clínica dental, un monumento…), tras «Sí, he ido» la pregunta da las gracias sin pedir nada: nadie puede aportar el primer precio (FR27). Partida (usuario, 30/11): esta parte es la lógica; el paso en la hoja, el toast «¡Pionero!» y las capturas son la 4.7b.

**Approach:** Un catálogo de conceptos sugeridos por tipo (datos de la app con nombre y unidad) alimenta un paso nuevo `Pionero` de `FlujoPregunta`; elegido el concepto, sigue la regla de la 4.5 y el aporte sale con tipo `"pionero"`.

## Boundaries & Constraints

**Always:**
- **Catálogo:** archivo `Assets/Datos/Resources/conceptos-sugeridos.json` (tipo del lugar → lista de `id`, `nombre`, `unidad`), con un grupo por defecto para la plantilla `servicio` («Servicio», unidad «servicio») y otro para `ocio` («Entrada», unidad «persona») cuando el tipo no está. Ids con el patrón de las reglas (`^[a-z0-9-]{1,60}$`). Lo lee un adaptador de `Datos` tras un puerto de Aplicación; si falla la lectura, solo el grupo por defecto. Contenido: el de Design Notes.
- **Flujo:** lugar sin conceptos (`Opciones.Count == 0`) y plantilla distinta de `Hosteleria` → `HasIdo` «Sí» → `Pionero` (lista de sugeridos, aunque haya uno solo) → elegir → `OtroPrecio` con `ImporteInicial` 10 € → enviar → `Gracias`. `Atras` vuelve paso a paso. `FlujoPregunta.EsPionero` y lo elegido (id, nombre, unidad) disponibles para la pantalla. Hostelería y lugares con conceptos: sin cambios.
- **Aporte:** `forma: fijo`, `conceptoId` = id del sugerido, `importeCent` de `EnviarOtro`; `Aporte.Tipo` = `"pionero"` (la 4.11 da +25/+30). Mismo lote, espera de 8 s y errores que `EnviarOtro`. Sin cambios en las reglas.

**Decisiones (30/11, usuario):**
1. Solo conceptos sugeridos: «escribir otro con su unidad» se deja para cuando la 4.10 lea y muestre los aportes (hará falta guardar nombre y unidad aparte).
2. «¡Pionero!» será un toast de 3 s (4.7b); la pantalla de recompensa es de la 4.11.
3. Partir en lógica (esta) y pantalla (4.7b).

**Never:** pantalla (hasta la 4.7b el paso `Pionero` no tiene pintura propia; basta con que la hoja no falle), escribir un concepto propio, monedas/XP, comprobar en el servidor que es el primero («primero» = el sitio no tiene precio en la app), cambios en las reglas, en hostelería o en lugares con conceptos.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Barbería | «Sí» en un lugar `Barbería` sin conceptos | Paso Pionero; sugeridos Corte de pelo, Arreglo de barba, Corte y barba | N/A |
| Tipo sin catálogo | Servicio de un tipo no listado | Un sugerido «Servicio» (unidad servicio) | N/A |
| Ocio sin catálogo | Ocio de un tipo no listado | «Entrada» (unidad persona) | N/A |
| Catálogo roto | El JSON no se puede leer | Solo el grupo por defecto de su plantilla | N/A |
| Elegir | Elige «corte-de-pelo» | `OtroPrecio`, `ImporteInicial` 1000, elegido con nombre y unidad | N/A |
| Elegir mal | Id que no está en la lista | Sigue en Pionero | Error `NoValido` en el servicio |
| Enviar | `EnviarOtro(1400)` | Lote `forma: fijo`, `conceptoId: corte-de-pelo`, `importeCent: 1400`; Gracias; `AporteCreado` tipo pionero | N/A |
| Atrás | En OtroPrecio / en Pionero | Pionero / HasIdo | N/A |
| Hostelería | Bar sin conceptos | Tramo (4.6) | N/A |
| Con conceptos | Clínica Areas | Igual que hoy | N/A |
| Catálogo real | Todos los tipos no hosteleros de `lugares.json` | Cada uno tiene grupo o cae en el de su plantilla; todos los ids cumplen el patrón | N/A |

</frozen-after-approval>

## Code Map

- `Assets/Scripts/Dominio/PasoPregunta.cs` -- añadir `Pionero`.
- `Assets/Scripts/Dominio/FlujoPregunta.cs` -- constructor (`lugar`, `ahora`) recibe además la lista de sugeridos (por defecto vacía para no romper llamadas); `HasIdo(true)`: tras hostelería, `Opciones.Count == 0` y hay sugeridos → `Pionero` (hoy `Gracias`); `ElegirSugerido(id)` → `OtroPrecio` con `ImporteCent` null (`ImporteInicial` ya da 10 € sin precio); `Enviado()` ya admite `OtroPrecio`; propiedades `EsPionero`, `Sugeridos`, `SugeridoElegido`.
- Dominio nuevo `ConceptoSugerido.cs` (`Id`, `Nombre`, `Unidad`), sin lectura.
- Aplicación: puerto nuevo (p. ej. `ICatalogoConceptos.Sugeridos(string tipo, Plantilla plantilla)`). `ServicioAportes` (constructor l.29, `Seguir` l.~57-59 crea el `FlujoPregunta`): recibir el catálogo (opcional, para no romper pruebas) y pasarlo; `ElegirSugerido(id)` solo en `Pionero` (id desconocido → `Error = NoValido`); `EnviarOtro` con tipo `"pionero"` si `Flujo.EsPionero`.
- `Assets/Scripts/Dominio/Aporte.cs` -- `Tipo` admite `"pionero"` (hoy `confirmacion`/`distinto`; `tramo` por `DeTramo`).
- Adaptador nuevo `Assets/Scripts/Adaptadores/Datos/CatalogoConceptosJson.cs` (modelo `RepositorioLugaresJson.cs`: `Resources.Load` + `JsonUtility`) y el JSON en `Assets/Datos/Resources/`.
- `Assets/Scripts/Arranque/Arranque.cs:327` y `CapturaPruebas.cs` (donde se crea `ServicioAportes`) -- pasar el catálogo.
- `Assets/Scripts/UI/HojaPregunta.cs` -- solo lo mínimo para que el paso `Pionero` no rompa la hoja (p. ej. tratarlo como paso sin contenido con Atrás/Más tarde); la pintura es de la 4.7b.
- Pruebas: `PruebasFlujoPregunta.cs`, `PruebasAportes.cs` (lote con `AlmacenEnMemoria`), y una del adaptador con el JSON real contra los tipos de `lugares.json`.

## Tasks & Acceptance

**Execution:**
- [x] `Datos/Resources/conceptos-sugeridos.json`, `Adaptadores/Datos/CatalogoConceptosJson.cs`, puerto en `Aplicacion` -- catálogo.
- [x] `Dominio/PasoPregunta.cs`, `ConceptoSugerido.cs`, `FlujoPregunta.cs`, `Aporte.cs` -- paso y tipo pionero.
- [x] `Aplicacion/ServicioAportes.cs`, `Arranque/Arranque.cs`, `Arranque/CapturaPruebas.cs`, `UI/HojaPregunta.cs` (mínimo) -- enganche.
- [x] `Tests/EditMode/*` -- una prueba por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y no se rompe nada de preguntas, aportes, visitas, cuentas, lugares ni arranque.

## Design Notes

Catálogo (unidad entre paréntesis; ids en minúsculas con guiones, p. ej. `corte-de-pelo`):
- Barbería: Corte de pelo, Arreglo de barba, Corte y barba (servicio). Peluquería: Corte de pelo, Lavar y peinar, Tinte (servicio). Centro de belleza: Manicura, Limpieza facial, Depilación de piernas (servicio).
- Clínica dental: Revisión, Limpieza dental, Empaste (servicio). Clínica médica y Clínica privada: Consulta (consulta). Fisioterapia: Sesión de fisioterapia (sesión). Veterinario: Consulta, Vacuna (servicio).
- Lavandería: Lavado, Secado (lavadora). Taller: Cambio de aceite, Revisión (servicio), Mano de obra (hora).
- Visita turística y Monumento: Entrada general, Entrada reducida (persona). Aparcamiento: Una hora (hora), Día completo (día). Cine: Entrada (persona). Piscina: Entrada (persona). Club de golf: Green fee (persona). Club náutico: Amarre (día), Curso de vela (curso).
- Pista de pádel, Recinto deportivo, Centro deportivo y Campo de fútbol: Alquiler de pista (hora), Entrada (persona).
- Por defecto: servicio → Servicio (servicio); ocio → Entrada (persona).

## Implementation Notes

- JSON: `porDefecto` (por `plantilla`: `servicio`/`ocio`) y `tipos` (por `tipo` exacto de `lugares.json`); JsonUtility no lee diccionarios. Los grupos por defecto también están en `CatalogoConceptosJson` por si el fichero falla (cualquier fallo, incluido un id fuera del patrón, descarta el fichero entero y avisa con `LogWarning`, no `LogError`, para no tumbar pruebas). Se lee una vez, de forma perezosa.
- `PasoPregunta.Pionero` va al final del enum. `FlujoPregunta.EsPionero` = hay sugeridos (solo sin conceptos y fuera de hostelería); sin catálogo (`null`) un sitio sin conceptos sigue dando las gracias como antes.
- `CapturaPruebas` no crea `ServicioAportes` (usa el de `Arranque`): sin cambios ahí.
- `HojaPregunta`: en `Pionero` solo título («¿Qué usaste en …?»), Atrás y Más tarde; en `OtroPrecio` de pionero la explicación es el nombre del sugerido y la regla parte de 10 €.

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Si `Arranque` dejara de pasar el catálogo, ninguna prueba fallaría | medium | Parámetro opcional; `PruebasArranque` solo mira que exista `cuentas.Aportes`; las pruebas de pionero crean su propio servicio | patch |
| 2 | La prueba del catálogo real no puede fallar | medium | Solo comprueba «no vacío» y el grupo por defecto nunca lo está; un tipo mal escrito caería en «Servicio» sin aviso | patch |
| 3 | Plantilla repetida en `porDefecto` se sobrescribe; la carga del recurso queda fuera del `try` | low | Incoherente con los tipos repetidos; contrato «nunca lanza»; arreglo directo | patch |
| 4 | Hasta la 4.7b, en el paso Pionero no hay botones y la pregunta no se puede responder | false | Lo acepta el spec («Never: pantalla… basta con que la hoja no falle»); la 4.7b va justo después, sin APK entre medias | rechazado |
| 5 | Todos los clientes de un sitio sin precio salen como «pionero»; los ids del catálogo son un contrato | medium | Decisión del spec («primero» = sin precio en la app); la 4.10/4.11 deben revisarlo | defer |
| 6 | Un concepto futuro del negocio podría repetir un id de sugerido | low | Va con el 5 (misma nota) | defer (con 5) |
| 7 | `SugeridoElegido` no se limpia al volver atrás | low | La pantalla (4.7b) solo lo usa en el paso del precio | rechazado |
| 8 | El Code Map nombra `CapturaPruebas.cs` y no hizo falta | low | Arreglarlo es editar el spec; la nota de implementación lo explica | rechazado |
| 9 | `catch` sin registro en `ServicioAportes.Sugeridos` | low | El puerto promete no lanzar; el adaptador real avisa en sus propios fallos | rechazado |
| 10 | `opcionPrecio` pasa a `object` | low | Solo estilo; funciona por referencia | rechazado |
| 11 | Sin cabecera de pasos ni TalkBack en Pionero, sin error visible al elegir mal | low | Pantalla de la 4.7b (anotada allí) | rechazado |
| 12 | Datos de prueba con id «clinica-areas» y nombre «ChemaBarber» | low | Solo pruebas | rechazado |
| 13 | CLAUDE.md y la memoria fuera del diff revisado | false | Se excluyeron a propósito (cambios de la 4.6 y de la publicación); se ponen al día en el cierre | rechazado |
| 14 | Lectura concurrente del catálogo | false | Se lee en el hilo principal | rechazado |
| 15 | Tipo con otras mayúsculas o tildes descompuestas cae en el grupo por defecto | low | Los datos los escribimos juntos; la prueba del 2 detecta cualquier tipo sin grupo | rechazado |

Parches 1–3 aplicados por el subagente de Claude (30/11) y revisados. Verificación tras los parches: 651/651 con el filtro del spec. Sin cambios visuales (la pantalla es la 4.7b).


**Commands:**
- Unity por lotes: `-testFilter "PruebasPreguntas|PruebasPreguntasEnPanel|PruebasFlujoPregunta|PruebasAportes|PruebasVisitas|PruebasCuentas|PruebasLugares|PruebasArranque"` -- expected: todo en verde.
