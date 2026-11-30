---
title: 'Historia 4.7, parte 2: pantalla del pionero'
type: 'feature'
created: '2026-11-30'
status: 'done'
baseline_commit: 'd63135773a522e82153fca7a342a94e14d23dc66'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Tras la 4.7a, en un sitio sin precio que no es de hostelería (ChemaBarber) la hoja de la pregunta llega al paso `Pionero` y solo muestra el título con Atrás y Más tarde: no se puede elegir concepto ni se felicita al pionero (FR27).

**Approach:** Pintar en `HojaPregunta` el paso `Pionero` (lista de sugeridos con su unidad), adaptar el paso del precio al sugerido elegido, contar los pasos de 3 y cambiar el toast de gracias por «¡Pionero!» cuando el aporte es de pionero.

## Boundaries & Constraints

**Always:**
- **Paso Pionero:** cabecera «PASO 2 DE 3», título «¿Qué pagaste en {lugar}?», texto «Aún no tiene precio: serás el primero en aportarlo.», un botón por sugerido (orden del catálogo, aunque sea uno) con el nombre a la izquierda y «por {unidad}» a la derecha; tocarlo llama a `ServicioAportes.ElegirSugerido(id)`. Atrás y Más tarde como en los demás pasos.
- **Paso del precio de pionero:** «PASO 3 DE 3», explicación «{concepto} · por {unidad}»; la regla parte de 10 € (`ImporteInicial`, ya hecho) y lo demás igual que la 4.5b/4.5c.
- **Paso HasIdo** de un sitio pionero: «PASO 1 DE 3» (como la hostelería muestra «1 DE 2»).
- **Gracias de pionero:** toast de 3 s «¡Pionero! Eres el primero en dar el precio de {lugar}» en lugar de «¡Gracias por tu respuesta!» (con `GraciasNoFui` y aportes normales, sin cambios).
- **TalkBack:** el recorrido genérico de la hoja (título, textos, botones); cada sugerido se anuncia «{concepto}, por {unidad}».
- Textos nuevos en `ClavesTexto` + `PrepararInterfaz` (y la tabla de localización), en español.

**Decisión (30/11, usuario):** maqueta https://claude.ai/artifact/KwdvENTo3buzFVZ4p3aEWd, **opción A**: una fila por sugerido con «por {unidad}» en gris a la derecha (mismo botón que «¿Qué usaste?» con su precio).

**Never:** concepto propio, monedas/XP o pantalla de recompensa (4.11), cambios en `FlujoPregunta`/`ServicioAportes`/reglas salvo que una prueba demuestre que falta algo, cambios en hostelería, en lugares con conceptos o en el aspecto de los demás pasos.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Lista | «Sí» en ChemaBarber (Barbería) | «PASO 2 DE 3», título, texto y 3 botones con «por servicio» | N/A |
| Uno solo | Servicio de tipo sin catálogo | Un botón «Servicio · por servicio» | N/A |
| Elegir | Toca «Corte de pelo» | «PASO 3 DE 3», «Corte de pelo · por servicio», 10,00 € | N/A |
| Atrás | En el precio / en Pionero | Vuelve a la lista / a «¿Has ido?» | N/A |
| Enviar | Envía 14 € | Hoja cerrada; toast «¡Pionero! Eres el primero en dar el precio de ChemaBarber» | Fallo: error en la hoja como en la 4.5b |
| Aporte normal | Confirmar en Clínica Areas | Toast «¡Gracias por tu respuesta!» | N/A |
| 200 % | Fuente al 200 %, 360 dp | Todos los sugeridos y Enviar alcanzables con scroll | N/A |

</frozen-after-approval>

## Code Map

- `Assets/Scripts/UI/HojaPregunta.cs` -- `Pintar` l.107-110: `m` = 3 si `flujo.EsPionero` (hoy 1); `n` en Pionero = 2. Rama `Pionero` l.154-158: hoy solo título con `PreguntaQueUsaste`; reutilizar el patrón de `QueUsaste` l.124-133 (botón con dos `Label`: `pregunta-opcion-nombre` y `pregunta-opcion-precio`; `Boton` guarda el anuncio). Exponer `Sugeridos` (lista de botones) para pruebas, como `Tramos`. `PintarPrecio` l.184: explicación de pionero con unidad.
- `Assets/Scripts/UI/PantallaMapaPreguntas.cs` l.125-129 -- en `Gracias`, si `flujo.EsPionero`, texto del pionero con el nombre del lugar (`lugaresPreguntas?.Buscar(...)`; visita en `visitasPreguntas`/flujo).
- `Assets/Scripts/UI/ClavesTexto.cs` (bloque `Pregunta*`, l.34-68) y `Assets/Editor/PrepararInterfaz.cs` l.417-451 -- claves nuevas: título, texto, «por {0}», toast.
- `Assets/Localizacion/Textos_es-ES.asset` + `Textos Shared Data.asset` -- entradas nuevas (como en la 4.6).
- `Assets/UI/PantallaMapa.uss` -- solo si la maqueta pide estilo nuevo; reutilizar `pregunta-opcion*`.
- `Assets/Scripts/Arranque/CapturaPruebas.cs` rutina `Preguntas` (l.3085-3177) -- lugar «ChemaBarber» (Barbería, `Plantilla` de servicio, sin conceptos) con su visita como `bar`; capturas `pregunta-pionero`, `pregunta-pionero-precio`, `pregunta-pionero-200`(+`-final`), `pregunta-pionero-gracias` en claro y oscuro; limpiar en `finally`.
- Dominio y servicio ya hechos (4.7a): `FlujoPregunta.EsPionero/Sugeridos/SugeridoElegido`, `ConceptoSugerido(Id, Nombre, Unidad)`, `ServicioAportes.ElegirSugerido`.

## Tasks & Acceptance

**Execution:**
- [x] `ClavesTexto.cs`, `PrepararInterfaz.cs`, tabla de localización -- textos nuevos.
- [x] `HojaPregunta.cs` (y `PantallaMapa.uss` si hace falta) -- paso Pionero, precio de pionero, cuenta de pasos.
- [x] `PantallaMapaPreguntas.cs` -- toast del pionero.
- [x] `Tests/EditMode/PruebasPreguntasEnPanel.cs` -- una prueba por fila de la matriz (la del 200 % basta en la captura).
- [x] `CapturaPruebas.cs` -- capturas `pregunta-pionero*`.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces todo pasa y no cambia nada de los demás pasos.
- Dada la captura con `-solo Preguntas`, cuando termina, entonces salen las `pregunta-pionero*` en claro y oscuro sin errores en el log.

## Implementation Notes

- Implementada por Codex (gpt-5.6-luna) en tres rondas. En la captura salieron dos fallos que no detectaban las pruebas: el toast iba sin el nombre (al llegar a `Gracias` ya no hay `PreguntaAbierta`; ahora `HojaPregunta.Lugar`) y el texto largo se cortaba en una línea (`.toast__texto` con `min-width: 0` y `flex-shrink: 1`).
- «Aporte normal» ya lo cubría una prueba existente que comprueba «¡Gracias por tu respuesta!».

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Toast del pionero con el id del lugar (o vacío) si la hoja no tiene lugar | low | Respaldo `PreguntaAbierta?.LugarId`, que en `Gracias` ya es null; arreglo directo | patch |
| 2 | La captura del pionero lanza si no hay hoja o sugeridos y corta la rutina | low | `pioneroVista?.Sugeridos.Count == 0` es false con null; `Flujo.Sugeridos[0]` sin guarda | patch |
| 3 | La lista de sugeridos al 200 % no se captura ni se comprueba | medium | Fila «200 %» de la matriz; solo se medía Enviar | patch |
| 4 | Aserción que compara el anuncio consigo mismo | low | `First(b => b.anuncio == X).anuncio == X` | patch |
| 5 | Ninguna prueba toca un botón de sugerido | medium | Todas llamaban a `ElegirSugerido`; el callback quedaba sin cubrir | patch |
| 6 | Título y texto del paso Pionero sin comprobar | medium | Solo `NotNull(Titulo)` | patch |
| 7 | «PASO 3 DE 3» de pionero sin comprobar | medium | Solo en lugares con conceptos | patch |
| 8 | «¡Pionero!» puede salir con el envío sin confirmar (8 s) o con otro aporte a la vez | low | Mismo diseño que «¡Gracias!» (4.4a); «primero» = sin precio en la app, ya en `deferred-work` (4.7a, hallazgo 5) | rechazado |
| 9 | Error de `ElegirSugerido` no se pinta en Pionero | false | Los botones solo pasan ids de la lista; `NoValido` no se alcanza desde la pantalla | rechazado |
| 10 | Unidad vacía deja «por» colgando | low | Todas las unidades del catálogo y de los grupos por defecto existen; necesitaría guarda nueva | rechazado |
| 11 | « · por » suelto si no hay elegido | false | En `OtroPrecio` siempre hay `Elegida` o `SugeridoElegido` | rechazado |
| 12 | El estilo nuevo de `.toast__texto` toca todos los toasts | false | Captura `favoritos-quitado` (pastilla con Deshacer) igual que antes | rechazado |
| 13 | Tablas de localización sin las claves | false | 4 claves en `Textos Shared Data.asset` y sus textos en `Textos_es-ES.asset`; `PruebasTextos` en verde | rechazado |
| 14 | Memoria, sprint y CLAUDE.md sin actualizar | false | Se hace en el cierre (paso 5) | rechazado |
| 15 | «·» leído por TalkBack en la explicación | low | Mismo separador que «concepto · condición» desde la 4.4b | rechazado |
| 16 | `GraciasNoFui` de pionero sin prueba | low | La condición exige `Paso == Gracias`; prueba existente de «Gracias por avisar» | rechazado |

Parches 1–7 aplicados por Codex y revisados. Verificación: 244/244 con el filtro del spec; build de PC y captura `-solo Preguntas,Favoritos` sin errores (14 `pregunta-pionero*`).

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPreguntas|PruebasPreguntasEnPanel|PruebasFlujoPregunta|PruebasAportes|PruebasTextos|PruebasArranque"` -- expected: todo en verde.
- `PriceMap.exe -captura <carpeta> -solo Preguntas` (tras `CompilarPcPruebas`) -- expected: capturas `pregunta-pionero*` sin `LogError`.
