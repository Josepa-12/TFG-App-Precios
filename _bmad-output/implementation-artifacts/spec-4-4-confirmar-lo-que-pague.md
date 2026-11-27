---
title: 'Historia 4.4, parte 1: confirmar lo que pagué (lógica)'
type: 'feature'
created: '2026-11-27'
status: 'done'
baseline_commit: 'f3d9d74aa2f222bfb412dd87ab612f98f373af42'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La pregunta de llegada (4.3) no deja responder. El cliente debe poder decir en pocos toques si fue y si el precio era el de la app (FR24, FR30, FR60). Partida (usuario, 27/11): esta parte es la lógica sin pantalla; la hoja con los pasos es la 4.4b.

**Approach:** Máquina de pasos pura (`FlujoPregunta`, Dominio) que maneja un servicio de Aplicación para la pregunta abierta de `ServicioVisitas`. «Sí» en «¿Te costó X €?» crea la confirmación en un lote atómico vía `ServicioAportes` y el puerto `IAportes`, con escritura en lote nueva en `IAlmacen`.

## Boundaries & Constraints

**Always:**
- **Pasos** (`PasoPregunta`): `HasIdo`, `QueUsaste`, `TeCosto`, `OtroPrecio`, `Gracias` (+ `GraciasNoFui`). Las ramas de 4.5–4.8 serán pasos nuevos de la misma máquina.
  - `HasIdo`: Sí / No. «No» descarta la visita (`descartada`) → `GraciasNoFui`. «Sí» sin conceptos → `Gracias` y visita `respondida`, sin aporte.
  - `QueUsaste`: opciones = conceptos y, los que tienen variantes, sus variantes («Sesión · con bono»), cada una con su precio mostrado. Una sola opción → se salta. Elegir una avanza.
  - `TeCosto`: X = precio mostrado de lo elegido (fijo → importe; «desde» → mínimo). Rango, «Consultar» o sin precio → se salta a `OtroPrecio`. «Sí» confirma; «No, fueron…» → `OtroPrecio` (lo rellena la 4.5).
- **Confirmación = aporte** `forma: fijo`, `importeCent = X`, `conceptoId` (variante tras `@`), en un lote: `lugares/<id>/aportes/<aid>` (sin autor), `usuarios/<uid>/aportes/<aid>` (+ `visitaId`) y en la visita `aporteHecho: true`, `aporteId`, `estado: respondida`. `aid` = 20 alfanuméricos; `creado` = hora del servidor. Reglas 4.1.
- **Atrás** vuelve al paso anterior; en el primero = Más tarde. **Más tarde** (desde cualquier paso) = `ServicioVisitas.MasTarde()`: la visita sigue pendiente.
- **Eventos:** `PreguntaRespondida`, `PreguntaAplazada`, `AporteCreado(tipo: confirmacion)` (para 4.11 y 6.2).
- **Errores:** lote rechazado por permisos (visita caducada) → error «visita sin respuestas» y visita descartada. Sin respuesta del servidor en 8 s → `Gracias` igualmente (queda en la cola de Firestore; el aviso es de la 4.9). Otros errores → se queda en `TeCosto` con el error.

**Decisiones (27/11, usuario):**
1. «No, fueron…» lleva ya a `OtroPrecio`; la 4.5 se hace justo después, sin APK entre medias.
2. Las reglas aceptan variante: `conceptoId` = `^[a-z0-9-]{1,60}(@[a-z0-9-]{1,60})?$`; cambiar `aportes.test.js:257` y volver a publicar las reglas.
3. Rango, «Consultar» o sin precio → se salta `TeCosto` y se va a `OtroPrecio`.
4. Lugar sin conceptos (hoy todos los reales) → `Gracias` sin aporte; la 4.7 pondrá ahí su paso.
5. Partir en lógica (esta) y pantalla (4.4b).

**Never:** sin pantalla (4.4b), regla de precio (4.5), tramos (4.6), pionero (4.7), valoración (4.8) ni monedas (4.11). Sin aportes de cuentas de negocio.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Un concepto | Lugar con 1 concepto sin variantes | HasIdo → TeCosto |
| Varios conceptos | Clínica Areas | HasIdo → QueUsaste → TeCosto |
| Variantes | Concepto con «con bono» | Concepto y variante como opciones en QueUsaste |
| Sin número | Elegido con rango o «Consultar» | QueUsaste → OtroPrecio |
| Sin conceptos | «Sí» en HasIdo | Gracias; visita respondida; sin lote |
| No fui | «No» en HasIdo | Visita descartada; GraciasNoFui |
| Confirmar | «Sí» en TeCosto («desde 40 €», variante) | Lote con `importeCent: 4000`, `conceptoId: c@v`; Gracias; AporteCreado |
| Atrás | En TeCosto tras QueUsaste | QueUsaste |
| Atrás primer paso | En HasIdo | Pendiente; PreguntaAplazada |
| Más tarde | Cualquier paso | Pendiente; PreguntaAbierta null |
| Visita caducada | Lote rechazado (SinPermiso) | Error y visita descartada |
| Sin conexión | Lote sin respuesta 8 s | Gracias; lote sigue en cola |

</frozen-after-approval>

## Code Map

- `firebase/firestore.rules` -- `aporteValido` l.119-128 (`identificadorValido(conceptoId)` → patrón con variante), `valoresValidos` l.110-118, copia privada l.165-174 (`parejaIgual` l.131), `visitaConsumida` l.136-144, `cambioVisitaValido` l.147-158 (la visita cambia `estado`, `aporteHecho`, `aporteId` en el lote). `firebase/pruebas/aportes.test.js` (l.257 espera hoy rechazar `consulta@variante`).
- `Scripts/Aplicacion/IAlmacen.cs` -- `Escribir(ruta, campos)` es merge; `HoraServidor.Ahora`; `ErroresServidor`. No hay lote: añadir `EscribirLote(lista de (ruta, campos))` (miembro por defecto que falle) e implementarlo en `Adaptadores/Firebase/IAccesoFirestore.cs`/`AccesoFirestore.cs` (`WriteBatch`, set con merge), `AlmacenFirestore.cs` (mismos errores que `Escribir` l.36-46), `AlmacenEnMemoria.cs` (todo o nada, con un modo de respuesta controlable para las pruebas, como `ResponderBorrar` l.81) y falsos `IAlmacen` de las pruebas que no compilen.
- `Scripts/Aplicacion/ServicioVisitas.cs` -- `PreguntaAbierta` l.54 + `PreguntaCambiada`, `MasTarde()` l.268, `Descartar(id)` l.285, `CambiarEstado` l.385, `Coleccion(uid)` l.50. Añadir solo lo necesario para cerrar la pregunta como respondida sin volver a escribir la visita (el lote ya la cambia).
- `Scripts/Dominio/Visita.cs` -- `Id = lugarId_AAAAMMDD`, `EstadoVisita`; leer `aporteId`.
- `Scripts/Dominio/` -- `Lugar.Conceptos`, `Concepto.Variantes` (ids ya `concepto@variante`, ver `CapturaPruebas.cs:1755`), `CalculadoraPrecio.Calcular(fuentes, ahora)` → `PrecioMostrado` (`Valor`: `Forma`, `ImporteCent`, `MinCent`; `EsConsultar`). `ParametrosNegocio`: añadir tope 10.000.000 céntimos y los 8 s.
- `Scripts/Arranque/Arranque.cs` -- componer el servicio nuevo junto a `ServicioVisitas` (también en la captura).
- Pruebas: `PruebasPreguntas.cs` (`Crear`, `Poner`, `Clinica()` l.87, `PuertoControlado`) como modelo.

## Tasks & Acceptance

**Execution:**
- [x] `Dominio/PasoPregunta.cs`, `FlujoPregunta.cs`, `Aporte.cs` -- máquina pura (lugar + ahora → opciones, X, transiciones, Atrás) y aporte con id de 20 y validación.
- [x] `Aplicacion/IAlmacen.cs` (+ adaptadores y falsos) -- `EscribirLote`.
- [x] `Aplicacion/IAportes.cs`, `ServicioAportes.cs`, `Adaptadores/Firebase/AportesFirestore.cs` -- lote, errores, 8 s, eventos; el flujo de la pregunta abierta con métodos para cada respuesta (los usará la 4.4b).
- [x] `ServicioVisitas.cs`, `Visita.cs`, `ParametrosNegocio.cs`, `Arranque.cs` -- enganche mínimo.
- [x] `firebase/firestore.rules` + `aportes.test.js` -- decisión 2 y una prueba con exactamente los campos del adaptador.
- [x] `Tests/EditMode/PruebasFlujoPregunta.cs`, `PruebasAportes.cs` -- una prueba por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite EditMode filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y no se rompe nada de preguntas, visitas, cuentas ni Firebase.
- Dado el emulador, cuando se manda el lote con los campos del adaptador (con y sin variante), entonces se acepta; con la visita caducada, se rechaza.

## Design Notes

- El aporte es lo que pagó una persona: siempre `fijo`; rango y «desde» son agregados de la 4.10.
- Opciones de `QueUsaste`: un concepto con variantes aporta el concepto base y cada variante como filas propias (`Concepto · condición`).

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasFlujoPregunta|PruebasAportes|PruebasPreguntas|PruebasVisitas|PruebasCuentas|PruebasFirebase"` -- expected: todo en verde.
- En PowerShell: `cd firebase/pruebas; npm ci; npm test` -- expected: todas las reglas en verde.

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Fallo tardío (tras 8 s) distinto de SinPermiso deja la visita «respondida» en local sin aporte | medium | `Confirmar` ya llamó a `Responder(v, aid)`; `Observar` solo pone `Error`; en `AlmacenEnMemoria` nada lo corrige | patch |
| 2 | `AporteCreado` sale antes de que el servidor confirme | low | El spec pide Gracias a los 8 s; el lote en cola casi siempre llega; las monedas (4.11) se darán en servidor | defer |
| 3 | Error encima de «Gracias» tras rechazo tardío | low | El spec pide el error «visita sin respuestas»; qué mostrar lo decide la 4.4b | rechazado |
| 4 | `MasTarde` durante `Enviando` aplaza y luego responde la misma visita | medium | `MasTarde` no mira `Enviando` | patch |
| 5 | En Gracias/GraciasNoFui: `Atras` no hace nada y `MasTarde` lanza `PreguntaAplazada` falsa | medium | `Puede()` exige pregunta abierta, que ya está cerrada; `MasTarde` no comprueba el paso | patch |
| 6 | Lugar no encontrado: `Flujo` null y la pregunta no se puede aplazar | medium | `MasTarde` sale con `Flujo == null` | patch |
| 7 | «No» con `Descartar` en false enseña GraciasNoFui y deja la visita abierta | low | `Descartar` devuelve false si pasó la ventana de 24 h; arreglo directo | patch |
| 8 | `Responder` sin efecto si `!Activo()` | false | `Puede()` exige `PreguntaAbierta`, que solo existe con `Activo()` | rechazado |
| 9 | Cambio de sesión durante envío caducado no aplica SinPermiso | low | La visita es de la sesión anterior; el servicio de visitas ya es de otro usuario | rechazado |
| 10 | `esperar` fallido cuenta como éxito | low | Solo `Task.Delay` o los falsos de prueba; no falla | rechazado |
| 11 | `Elegir` con id desconocido lanza `ArgumentException` a la pantalla | low | `FlujoPregunta.Elegir` lanza; arreglo directo | patch |
| 12 | Resincroniza solo si hay otra pregunta abierta, no si es null | false | Con éxito el flujo queda en Gracias y `Seguir` sale ahí | rechazado |
| 13 | `Responder` público, mete visitas desconocidas en `conocidas` | low | Solo lo debe usar `ServicioAportes`; pasar a `internal` es directo | patch |
| 14 | `visita.Id` mal formado → lote rechazado y visita descartada | low | Los ids salen de documentos del servidor con el formato de la 4.1 | rechazado |
| 15 | `Dias` null en condición de días → NRE | maybe-false | Depende de si `CondicionVariante` admite días vacíos; desaparece con el 17 | rechazado |
| 16 | `FlujoPregunta.Atras` desde Gracias permite confirmar dos veces | low | La máquina pura vuelve a TeCosto; arreglo directo | patch |
| 17 | El dominio monta textos en español (`Nombre`, días es-ES) saltándose Localization | medium | Textos de pantalla en Dominio; los formatea la 4.4b con `Textos` | patch (quitar `Nombre`/`TextoCondicion`) |
| 18 | «Desde» se confirma como pagado fijo | false | Decisión del spec (TeCosto con el mínimo; aporte siempre fijo) | rechazado |
| 19 | `Aporte.Tipo`/`Forma` sin usar; «fijo» a mano | low | Cosmético; `Tipo` lo leerán 4.11 y 6.2 en el evento | rechazado |
| 20 | `ServicioAportes` sin liberar en `Arranque`; `catch` vacío | low | Vive lo que la app, como `ServicioVisitas` | rechazado |
| 21 | `EscribirLote` se salta `Impedimento` | false | `Impedimento` = servidor listo + `EsDeDocumento`, lo mismo que el lote | rechazado |
| 22 | Cabecera de `PruebasAportes` de la 4.3a y andamiaje sin usar | low | Texto equivocado y miembros muertos; borrar es directo | patch |
| 23 | `AlmacenFirestore.EscribirLote` sin prueba (NoDisponible, NoValido, PermissionDenied → SinPermiso) | medium | Hueco de verificación prefiltrado | patch |
| 24 | Sin prueba del fallo tardío no de permisos | medium | Hueco de verificación; va con el 1 | patch (con 1) |
| 25 | Ninguna prueba comprueba que `Arranque` crea `cuentas.Aportes` | medium | Hueco de verificación | patch |
| 26 | `OtroPrecio` sin salida | false | Lo rellena la 4.5 (decisión 1) | rechazado |
