---
title: 'Historia 4.2: la visita queda verificada al acercarme'
type: 'feature'
created: '2026-11-18'
status: 'done'
baseline_commit: '35971b3b8df5afcfa220968555ad456f1551be04'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
  - '{project-root}/firebase/LEEME.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La navegación no deja constancia de que el cliente fue a un lugar, y sin visita no se puede aportar (FR22, AD-9).

**Approach:** `ServicioVisitas` (Aplicación), único que crea visitas, escucha `RutaIniciada`, `TiempoRestanteCambiado` y `RutaTerminada` de `ServicioNavegacion`. Ruta a un lugar con plantilla de precio y ≤ 5 min restantes → visita verificada en `usuarios/<uid>/visitas/<lugarId>_<AAAAMMDD>` por el puerto `IVisitas`. Máx. una por ruta.

## Boundaries & Constraints

**Always:**
- **`ReglaVisita`** (Dominio, pura): crea si el destino es lugar con `Plantilla` de precio (no centro sanitario público, ni punto libre ni dirección), cliente con sesión, restante ≤ 300 s (`ParametrosNegocio`) y aún no creada en esta ruta.
- **Persistencia:** escritura en la cola de Firestore (si la app se cierra justo después, se envía al volver). Además, `ServicioVisitas` guarda en `IPreferencias` la visita pendiente por si el proceso muere antes de que Firestore la guarde en disco, y la reintenta al arrancar.
- **Fecha del id:** día local de "ahora" (AD-12). Si ya existe la del día (otra ruta), no se crea otra y no es error.
- Creada, ni terminar la ruta ni cerrar la app la deshace. Terminar antes de 5 min restantes no crea nada.
- **Negocio o sin cuenta:** sin visita y sin aviso.
- **Evento de salida:** `VisitaCreada(visita)` para la 4.3 y la 6.2 (`visita_verificada`).
- `ServicioNavegacion` no conoce `ServicioVisitas`; los conecta el Arranque (AD-9).

**Decisiones (26/11):**
- Pregunta 1 → A: la fecha del id es la **fecha UTC** del momento (sustituye a «día local» de arriba), porque las reglas publicadas en la 4.1 solo aceptan esa (o la de ayer antes de las 03:00 UTC).
- Pregunta 2 → partir: «Borrar cuenta» borra las visitas en la **4.2b** (`deferred-work`). Las dos partes se revisan juntas al terminar ambas.

**Never:** sin notificación ni pregunta (4.3); ninguna otra clase crea o descarta visitas.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Acercarse | Ruta a Clínica Areas, restante 301 → 299 s | Visita `clinica-areas_20261118` creada una vez |
| Sigue bajando | 299 → 120 s | No crea otra |
| Terminar antes con visita | Termina a 200 s | La visita sigue |
| Terminar sin visita | Termina a 400 s | Sin visita |
| Punto libre | Ruta a una dirección | Sin visita |
| Público | Centro de salud | Sin visita |
| Negocio | Cuenta de negocio | Sin visita |
| Sin cuenta | Sin sesión | Sin visita |
| Ya existe | Segunda ruta el mismo día | No se crea; sin error |
| Proceso muere | Visita en preferencias sin confirmar | Se reintenta al arrancar |
| Ruta empezada a < 5 min | Restante inicial 180 s | Visita creada al empezar |

</frozen-after-approval>

## Code Map

- `Aplicacion/ServicioNavegacion.cs` -- eventos `RutaIniciada(string)` l.132, `TiempoRestanteCambiado(double s)` l.135 (solo al cambiar el minuto; **no** al empezar), `RutaTerminada(MotivoFinRuta)` l.138; `Empezar(Ruta, Coordenada, string nombre, ModoViaje)` l.144 no sabe qué lugar es; constructor con `Func<DateTime> reloj`. Añadir parámetro opcional `Lugar lugar = null` a `Empezar`, propiedad `LugarDestino` (null en punto libre o dirección) y una forma de leer el restante actual (caso «empezada a < 5 min»).
- `UI/PantallaMapa.cs` -- `lugarRuta` (l.79, null en punto libre) y `navegacion.Empezar` (l.2565): pasarle `lugarRuta`. Único cambio en la UI.
- `Dominio/Lugar.cs` -- `Plantilla` no anulable, `bool Publico` (sanidad pública, sin precios). «Lugar con plantilla de precio» = `Lugar` no nulo y `!Publico` (incluye lugares aún sin conceptos: la 4.7 deja ser el primero).
- `Dominio/ParametrosNegocio.cs` -- sección Visitas: `VisitaSegundosRestantes = 300`.
- `Aplicacion/IAlmacen.cs` -- `Leer`; `Escribir` hace **merge** y crea si no existe, la tarea acaba cuando confirma el servidor (sin conexión queda en la cola); errores como `Resultado.Error` (`ErroresServidor`); `HoraServidor.Ahora`.
- `Aplicacion/ServicioFavoritos.cs` -- patrón de escritura con `creado = HoraServidor.Ahora` (l.105-115) y de enganche por sesión (l.29-50).
- `Aplicacion/ServicioCuentas.cs` -- `Usuario?.Uid`, `EsCliente`, `TipoCambiado`, `SesionCambiada`, `Borrando`. No se toca `DocumentosDe` (4.2b).
- `Aplicacion/IPreferencias.cs` -- `Leer/Guardar/Borrar(clave)`.
- `Arranque/Arranque.cs` -- `ServicioNavegacion` l.92-94; servicios enganchados en `Componer` l.285-294 (`PantallaEncendida`, `ServicioFavoritos`). Crear `ServicioVisitas` ahí.
- Pruebas: `Assets/Tests/EditMode/PruebasFavoritos.cs` (parcial de `PruebasCuentas`: `PrepararFavoritos`, `ConAlmacen`, `AlmacenEnMemoria.Poner/Escrituras`, `AlmacenPendiente` para confirmar a mano); hora fija `Ahora` = 24/11/2026 12:00 UTC.

## Tasks & Acceptance

**Execution:**
- [x] `Dominio/Visita.cs`, `Dominio/ReglaVisita.cs` -- visita (`LugarId`, fecha UTC AAAAMMDD, `Id`) y regla pura.
- [x] `Dominio/ParametrosNegocio.cs` -- `VisitaSegundosRestantes = 300`.
- [x] `Aplicacion/IVisitas.cs` + `Adaptadores/Firebase/VisitasAlmacen.cs` (o donde encaje con su asmdef) -- `Crear(uid, Visita)` sobre `IAlmacen`: ruta `usuarios/<uid>/visitas/<id>`, campos exactos de la 4.1 (`lugarId`, `creado = HoraServidor.Ahora`, `aporteHecho: false`, `estado: 'nueva'`). Antes, `Leer`: si ya existe no escribe (el merge pisaría `aporteHecho`/`estado` en la copia local hasta que el servidor lo rechazara).
- [x] `Aplicacion/ServicioVisitas.cs` -- evalúa al empezar y en cada `TiempoRestanteCambiado`; una vez por ruta; pendiente en `IPreferencias` (`visitas.pendiente`: uid, lugar, fecha) hasta que el servidor confirme o la rechace (permiso denegado o ya existe); reintento al arrancar con sesión del mismo uid; `VisitaCreada`; nada mientras `cuentas.Borrando`.
- [x] `Aplicacion/ServicioNavegacion.cs`, `UI/PantallaMapa.cs` -- `Lugar` del destino.
- [x] `Arranque/Arranque.cs` -- crear y conectar.
- [x] `Assets/Tests/EditMode/PruebasVisitas.cs` -- una prueba por fila de la matriz con navegación simulada (reloj inyectado) y almacén en memoria; más: el recálculo no crea otra, el pendiente se borra al confirmar, fecha UTC a las 23:30 UTC (día UTC, no el local).

**Acceptance Criteria:**
- Dada la suite EditMode filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y no se rompe ninguna prueba de navegación, llegada, cuentas ni arranque.

## Spec Change Log

## Review Triage Log

Ver la tabla conjunta en `spec-4-2b-borrar-la-cuenta-borra-las-visitas.md`.

## Design Notes

- **Una por ruta:** la marca se pone al decidir crearla; un recálculo no es otra ruta (si pasara por `RutaIniciada`, la existencia del documento lo frena).
- **Reintento:** el pendiente solo se borra con una respuesta definitiva del servidor (confirmada o rechazada); `SinConexion` lo deja para el siguiente arranque.

## Verification

**Commands:**
- Unity por lotes con el editor cerrado: `-runTests -testPlatform EditMode -testFilter "PruebasVisitas|PruebasNavegacion|PruebasLlegada|PruebasCuentas|PruebasArranque"` -- expected: todo en verde.

**Manual checks:**
- Ruta real a un lugar con precio: aparece la visita en la consola de Firebase.

## Resultado de implementación (26/11/2026)

- Implementación completada; bloque congelado intacto. También se escucha HaLlegado porque un salto del GPS hasta el destino no emite TiempoRestanteCambiado.
- Verification ejecutada con Unity 6000.3.28f1 por lotes y editor cerrado, únicamente con el filtro indicado: **493/493 pasadas**, sin omitidas. Resultados: Logs/visitas-resultados.xml; log: Logs/visitas-unity.log.
- Pendiente la comprobación manual con ruta real y consola de Firebase. Borrado de visitas y revisión conjunta: 4.2b, según la decisión congelada.
