---
title: 'Historia 4.9, parte 2: aportes en cola tras reiniciar'
type: 'feature'
created: '2026-12-01'
status: 'done'
baseline_commit: 'adb66c8f60332263c05ffe93b768a2d8ed121df3'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La 4.9a avisa del aporte pendiente solo mientras la app sigue abierta: si se cierra con el lote en la cola de Firestore, al volver nadie dice si se publicó o se rechazó.

**Approach:** Con sesión de cliente, `ServicioAportes` escucha `usuarios/<uid>/aportes` con los metadatos de Firestore; los documentos con escrituras pendientes se vigilan y, al resolverse, salen los mismos avisos y eventos de la 4.9a.

## Boundaries & Constraints

**Decisiones (01/12, usuario):** al abrir la app no se avisa de lo que hay en cola; solo cuando se resuelve.

**Always:**
- **Pendiente** = el documento tiene `HasPendingWrites` (no basta `IsFromCache`: sin conexión toda la lectura viene de la copia). Hace falta distinguirlo en `Documento` sin cambiar `DelMovil` ni a quien ya lo usa.
- **Se publica:** el documento sigue y deja de estar pendiente → `AportePublicado` y toast «Tu precio ya está publicado».
- **Rechazado:** el documento pendiente desaparece sin confirmarse (Firestore deshace el lote, y la visita vuelve sola) → `AporteRechazado(aporte, ErroresServidor.Desconocido)` y toast «No se pudo enviar tu precio. Puedes repetirlo desde €». No se toca la visita.
- **Sin duplicar con la 4.9a:** un aporte que ya vigila `Observar` en esta sesión (mismo id en `Pendientes`) no se avisa dos veces; un aviso por aporte.
- El `Aporte` del evento se rehace con la copia privada (id, `lugarId`, `conceptoId`, `forma`, importe o tramo); el `Tipo` no se guarda y queda vacío (la 4.11 lo tendrá en cuenta).
- Al cambiar de cuenta, cerrar sesión, dejar de ser cliente o borrar la cuenta: se deja de escuchar, se vacía y no hay avisos. Un fallo de la escucha no rompe nada (sin avisos).
- Solo los documentos pendientes entran: los ya confirmados nunca generan aviso.

**Never:** cola o reintentos propios (AD-8); aviso al abrir; tocar reglas; escuchar aportes de otros (4.10); avisos de valoraciones.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Abrir con cola | Copia privada pendiente al empezar a escuchar | Sin toast; aporte en `Pendientes` | N/A |
| Se publica | El documento deja de estar pendiente | Toast publicado, `AportePublicado` una vez, fuera de `Pendientes` | N/A |
| Se rechaza | El documento pendiente desaparece | Toast «No se pudo enviar…», `AporteRechazado` | N/A |
| Ya confirmados | Documentos sin escrituras pendientes | Ningún aviso | N/A |
| Sin conexión al abrir | Todo `IsFromCache`, ninguno pendiente | Ningún aviso | N/A |
| Misma sesión | Aporte de la 4.9a también visto por la escucha | Un solo aviso | N/A |
| Tramo | Copia privada con `forma: tramo` | El evento lleva el tramo | N/A |
| Cambio de cuenta | Otra cuenta con un pendiente de la anterior | Escucha parada, sin avisos | N/A |
| Fallo de escucha | La escucha falla | Sin avisos, nada se rompe | N/A |

</frozen-after-approval>

## Code Map

- `Scripts/Aplicacion/IAlmacen.cs` -- `Documento` (l.61-78): nueva propiedad de escrituras pendientes (parámetro opcional del constructor); `EscucharColeccion` (l.19): variante u opción con metadatos (por defecto como hoy, para no cambiar favoritos ni visitas).
- `Scripts/Adaptadores/Firebase/IAccesoFirestore.cs` (l.12) + `AccesoFirestore.cs` (`EscucharColeccion` l.59-75 usa `MetadataChanges.Exclude`; `Leido` l.111-114 junta `IsFromCache || HasPendingWrites`) + `AlmacenFirestore.cs` (l.106-130): pasar la opción y rellenar la nueva propiedad con `HasPendingWrites`. Revisar los falsos de `IAccesoFirestore` en `Tests/EditMode/PruebasFirebase*.cs`.
- `Scripts/Adaptadores/Firebase/AlmacenEnMemoria.cs` -- simular un documento pendiente, su confirmación y su desaparición (p. ej. `PonerPendiente(ruta, campos)`, `Confirmar(ruta)`, `Poner(ruta, null)` ya borra) avisando a las escuchas.
- `Scripts/Aplicacion/IAportes.cs` + `Adaptadores/Firebase/AportesFirestore.cs` -- `EscucharPendientes(uid, alCambiar)` con miembro por defecto (los falsos siguen compilando); ruta `ServicioCuentas.RutaUsuario(uid) + "/aportes"`.
- `Scripts/Aplicacion/ServicioAportes.cs` -- `Sesion()` (l.43-48) arranca/para la escucha; reutilizar `Pendientes`, `AportePublicado`, `AporteRechazado` de la 4.9a; `Dispose` la para. Rehacer el `Aporte` (modelo: `Aporte`, `Aporte.DeTramo`, `TramoGasto.Todos`).
- `Scripts/UI/PantallaMapaPreguntas.cs` -- ya muestra los toasts de los dos eventos (4.9a): sin cambios previstos.
- Pruebas: nuevo `Tests/EditMode/PruebasAportesReinicio.cs` (parcial de `PruebasAportes`, como `PruebasAportesSinConexion.cs`), y lo mínimo de `PruebasFirebase` para el adaptador (metadatos y `HasPendingWrites` con el acceso falso).

## Tasks & Acceptance

**Execution:**
- [x] `IAlmacen`/`IAccesoFirestore`/`AccesoFirestore`/`AlmacenFirestore`/`AlmacenEnMemoria` -- escucha con escrituras pendientes.
- [x] `IAportes`/`AportesFirestore` -- `EscucharPendientes`.
- [x] `ServicioAportes` -- vigilar tras reiniciar, sin duplicar, cambio de cuenta.
- [x] Pruebas -- una por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y nada de favoritos, visitas, aportes ni cuentas se rompe.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPreguntas|PruebasPreguntasEnPanel|PruebasAportes|PruebasVisitas|PruebasCuentas|PruebasArranque|PruebasFirebase"` -- expected: todo en verde.

**Manual checks (móvil):**
- Modo avión, aportar, cerrar la app, abrirla (sin aviso), quitar el modo avión → «Tu precio ya está publicado».
