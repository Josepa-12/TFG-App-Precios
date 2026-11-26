---
title: 'Historia 4.3, parte 1: la pregunta llega una hora después (lógica)'
type: 'feature'
created: '2026-11-18'
status: 'done'
baseline_commit: 'd561d2bc3842e3e6ee55e3a03cdc1371f1f5fcec'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-4-2-la-visita-queda-verificada-al-acercarme.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La visita existe pero nadie pregunta por ella (FR23, FR29).

**Approach:** `ServicioVisitas` programa una notificación local a +1 h de la visita (paquete Mobile Notifications) con su id; al tocarla, aunque la app estuviera cerrada, pide abrir la pregunta de esa visita, o la deja en pendientes si hay ruta u otra pregunta. Las visitas no contestadas pasan a `pendiente` y caducan a las 24 h. Esta parte es solo lógica y adaptador: el botón €, la lista y la hoja son la 4.3b.

## Boundaries & Constraints

**Always:**
- **Paquete** `com.unity.mobile.notifications` (versión compatible con Unity 6000.3, fijada en `Packages/manifest.json`). Canal «Preguntas», importancia por defecto, sin sonido propio.
- **Puerto** `INotificaciones` (3.1) se amplía con miembros por defecto (no rompen los falsos actuales): `Programar(id, titulo, texto, cuando, datos)`, `Cancelar(id)`, `string TomarAbierta()` (datos de la notificación tocada, consumidos; también la que arrancó la app).
- **Texto:** «¿Qué tal en <lugar>?» / «Cuéntanos cuánto pagaste y gana monedas.» (claves de Localization).
- **Programar** al decidir crear la visita (en el móvil, sin esperar al servidor: sirve sin conexión), para `ahora + 1 h`, con la visita como datos.
- **Notificaciones denegadas:** no se programa nada y la visita se guarda directamente como `pendiente` (UX-DR16).
- **Al tocarla:** `ServicioVisitas` abre la pregunta (`PreguntaAbierta` = esa visita, evento) salvo ruta activa u otra pregunta abierta → `pendiente`. Visita de otra cuenta, inexistente, caducada o ya con aporte → se ignora.
- **Sin tocarla:** al abrir o volver a la app, las visitas `nueva` con `creado + 1 h` pasado → `pendiente` en Firestore.
- **Pendientes** observables: visitas propias sin aporte, `pendiente` (o `nueva` pasada 1 h), con menos de 24 h desde `creado`; las caducadas desaparecen. `ServicioVisitas.Pendientes`, `PreguntaAbierta`, eventos de cambio.
- **API para la 4.3b/4.4:** abrir la pregunta de una visita pendiente, «Más tarde» (→ `pendiente`, cierra) y descartar (→ `descartada`); al abrir, responder o descartar se cancela su notificación si aún no ha saltado.
- **Cerrar sesión o borrar la cuenta:** se cancelan sus notificaciones programadas.
- Solo clientes con sesión; negocio o sin cuenta, nada.

**Decisiones (26/11):**
- Partida en dos (usuario): esta parte, lógica; la 4.3b, botón €, lista y hoja «Pregunta» con «Más tarde» (maqueta antes, `deferred-work`).
- Con la app abierta y libre a la hora, solo sale la notificación de Android; la pregunta se abre al tocarla, nunca sola.

**Never:** sin UI nueva (4.3b); sin el flujo de pasos (4.4); sin sonido (5.5); sin cambiar las reglas de Firestore.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Visita creada | Permiso concedido | Notificación programada a +1 h con el id y el nombre del lugar |
| Denegadas | Sin permiso | Sin programar; visita escrita con `estado: pendiente` |
| Tocar, app cerrada | Arranque con la notificación | Tras sesión y lectura de visitas, `PreguntaAbierta` = esa visita |
| Ruta en curso | Toque con ruta activa | `pendiente`, sin abrir |
| Otra pregunta | Toque con `PreguntaAbierta` ocupada | `pendiente` |
| Sin tocar | Abre la app a +2 h | `nueva` → `pendiente`; está en `Pendientes` |
| Caducada | Visita de hace 25 h | Fuera de `Pendientes` |
| Más tarde | Con la pregunta abierta | `pendiente`, notificación cancelada, sin pregunta abierta |
| Ajena | Datos de otra cuenta o visita inexistente | Se ignora |
| Negocio / sin sesión | — | Nada |
| Salir | Cerrar sesión o borrar cuenta | Sus notificaciones canceladas |

</frozen-after-approval>

## Code Map

- `Packages/manifest.json` -- añadir `com.unity.mobile.notifications` (no está).
- `Scripts/Aplicacion/INotificaciones.cs` l.19-38 -- hoy solo permiso (`Estado`, `PuedePedir`, `Cambiado`, `PedirPermiso`, `AbrirAjustes`); ampliar con miembros por defecto.
- `Scripts/Adaptadores/Sistema/NotificacionesAndroid.cs` -- permiso con `UnityEngine.Android.Permission` (l.94-120); en PC/editor `PermisoConcedido` (l.122). Implementar programar/cancelar/tomar con `AndroidNotificationCenter` (canal, `SendNotificationWithExplicitID` con id numérico estable derivado del id de visita, `IntentData`, `GetLastNotificationIntent`). Su asmdef debe referenciar el paquete. En PC, nada.
- `Plugins/Android/ActividadPrincipal.java` -- entrada propia (2.8b, `onNewIntent` → `setIntent`); comprobar que el toque abre esta actividad y que `GetLastNotificationIntent` la ve (ajuste «custom activity» del paquete si hace falta).
- `Scripts/Arranque/Arranque.cs` -- `new NotificacionesAndroid()` l.61; `ServicioVisitas` en `Componer` l.287-289 (pasarle las notificaciones y el reloj); `AlVolverDelante` l.220 (patrón de `PasarCompartido` l.110-111): avisar a `ServicioVisitas` al arrancar y al volver.
- `Scripts/Aplicacion/ServicioVisitas.cs` -- hoy: escucha que guarda solo ids (l.58-65), `VisitaCreada` solo al confirmar el servidor, `Evaluar` decide crear. Guardar también `lugarId`, `creado`, `estado`, `aporteHecho`; programar en `Evaluar`; `Pendientes`, `PreguntaAbierta`, métodos y eventos.
- `Scripts/Aplicacion/IVisitas.cs` + `Adaptadores/Firebase/VisitasAlmacen.cs` -- añadir `CambiarEstado(uid, visitaId, estado)` (merge de solo `estado`: la regla de la 4.1 lo permite) y que `Crear` acepte el estado inicial (`nueva` o `pendiente`).
- `Scripts/Dominio/Visita.cs` -- añadir estado (`nueva/pendiente/respondida/descartada`) y `Creado`; regla pura de pendientes y caducidad (1 h, 24 h en `ParametrosNegocio`).
- `ServicioNavegacion.Activa` (l.79) para «ruta en curso».
- Textos: `UI/ClavesTexto.cs`, `Assets/Localizacion/Textos_es-ES.asset` + `Textos Shared Data.asset` (el texto lo arma quien tenga acceso a Localization: pasar el título ya traducido o una función de textos a `ServicioVisitas`).

## Tasks & Acceptance

**Execution:**
- [x] `Packages/manifest.json`, `NotificacionesAndroid.cs` (+asmdef), `INotificaciones.cs` -- paquete, canal y programar/cancelar/tomar.
- [x] `Dominio/Visita.cs`, `Dominio/ParametrosNegocio.cs` -- estado, `Creado`, 1 h y 24 h, regla de pendientes.
- [x] `IVisitas.cs`, `VisitasAlmacen.cs` -- estado inicial y `CambiarEstado`.
- [x] `ServicioVisitas.cs` -- programar, tomar la notificación, pendientes, pregunta abierta, «Más tarde», descartar, cancelar al salir.
- [x] `Arranque.cs` -- cablear notificaciones y avisos al arrancar/volver; textos.
- [x] `Assets/Tests/EditMode/PruebasPreguntas.cs` -- una prueba por fila con reloj y notificaciones falsas y `AlmacenEnMemoria`.

**Acceptance Criteria:**
- Dada la suite EditMode filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y no se rompe ninguna de visitas, bienvenida, cuentas ni arranque.
- Dada la build de Android (`CompilarApk`), cuando se compila con el paquete, entonces termina sin errores.

## Spec Change Log

## Review Triage Log

Implementada por un subagente de Claude (Codex sin uso hasta las 23:31); arreglos por el mismo subagente.

| # | Hallazgo | Veredicto | Ruta |
|---|----------|-----------|------|
| 1 | Programa antes de leer las visitas o aunque ya existiera; `canceladas` impide cancelar una reprogramada (ciego, casos límite) | medium: reprograma la de una visita contestada | patch |
| 2 | `creado` null sin conexión oculta la visita y se ignora el toque (ciego) | medium | patch |
| 3 | Nombre del lugar (p. ej. una clínica) en la pantalla bloqueada (ciego) | medium: dato de salud | patch |
| 4 | Sin icono pequeño ni reprogramar tras reiniciar (ciego) | medium | patch |
| 5 | Cerrar sesión antes de la primera lectura no cancela notificaciones anteriores (casos límite) | medium | patch |
| 6 | App delante más de 1 h: no pasa a pendiente ni caduca (ciego) | low-medium: el botón € de la 4.3b no se encendería | patch |
| 7 | Sin prueba del meta-dato del manifiesto, de `RevisarVisitas`, de `Componer` ni de la cancelación al rechazar (huecos, ciego) | medium | patch |
| 8 | Nombres internos de extras del paquete en `TomarAbierta` (ciego) | low: versión fijada | rechazado |
| 9 | Canal sin traducir y textos de respaldo duplicados (ciego) | low: la app solo está en español | rechazado |
| 10 | Fallo de `CambiarEstado` silencioso; «Más tarde» sin cuenta no cancela (ciego) | low | rechazado |
| 11 | `lugarId` distinto del prefijo del id (ciego, casos límite) | false: la regla de creación exige `id == lugarId_fecha` | rechazado |
| 12 | `creado` con `Kind` sin especificar (casos límite) | low/maybe-false: el adaptador convierte desde `Timestamp` a UTC | rechazado |
| 13 | Pregunta abierta con datos viejos tras una instantánea (casos límite) | low: lo decide la UI de la 4.3b | rechazado |
| 14 | Segundo toque antes de estar listo sobrescribe el primero (casos límite) | low, muy improbable | rechazado |
| 15 | Clave de cambio sin uid (casos límite) | low, muy improbable | rechazado |
| 16 | Excepción JNI pierde el toque (casos límite) | low | rechazado |
| 17 | `AbrirPregunta` con ruta activa (casos límite) | false: la abre el usuario con el botón € a propósito | rechazado |
| 18 | Colisión del id numérico (ciego, casos límite) | low, improbable | rechazado |
| 19 | Memoria y CLAUDE.md sin actualizar (ciego) | false: se actualizan al cerrar | rechazado |

## Design Notes

- **Id numérico de la notificación:** hash estable (no `string.GetHashCode`, que cambia entre ejecuciones) del id de visita, positivo.
- **Estado inicial con permiso denegado:** `Crear` escribe `estado: 'pendiente'` directamente (la regla de creación acepta los cuatro estados).
- **«Al abrir o volver»:** `Revisar()` público que llama el Arranque; también tras cada instantánea de la escucha.

## Verification

**Commands:**
- Unity por lotes con el editor cerrado: `-runTests -testPlatform EditMode -testFilter "PruebasPreguntas|PruebasVisitas|PruebasBienvenida|PruebasCuentas|PruebasArranque"` -- expected: todo en verde.
- `CompilarApk` (ver CLAUDE.md) -- expected: APK sin errores.

**Manual checks:**
- En el móvil, con la espera reducida en una build de depuración: notificación con la app cerrada; al tocarla se registra en logcat la pregunta abierta.

## Resultado de implementación (26/11/2026)

- Implementación completada; bloque congelado intacto. Paquete `com.unity.mobile.notifications` 2.5.0 (el que trae Unity 6000.3; su mínimo es 2.5.0, no la 2.3.2 del contexto de la épica). `ProjectSettings/NotificationsSettings.asset` lo crea el paquete.
- Regla pura nueva `Dominio/ReglaPreguntas` (`Abierta`, `PasaAPendiente`, `EsPendiente`, `Aviso`); `Visita` con `Estado`/`Creado`/`AporteHecho`; `ParametrosNegocio.PreguntaMinutosEspera = 60` y `VisitaHorasCaducidad = 24`.
- Notificación: id de texto `visita:<uid>/<visitaId>` → numérico FNV-1a positivo (`NotificacionesAndroid.IdNumerico`); datos `visita|<uid>|<visitaId>`. `TomarAbierta` quita los extras del intent para no tomarla dos veces. `ActividadAndroid` pone el meta-dato `custom_notification_android_activity` = `ActividadPrincipal` (sin él el paquete no sabe qué actividad abrir).
- `ServicioVisitas.Revisar()` lo llama el Arranque al arrancar y al volver delante (foco o salida de pausa); también tras cada instantánea. API: `PreguntaAbierta`/`PreguntaCambiada`, `Pendientes`/`PendientesCambiadas`, `AbrirPregunta(id)`, `MasTarde()`, `Descartar(id = abierta)`. Si la escucha muestra la visita contestada, la pregunta se cierra y su notificación se cancela (para la 4.4).
- Verification: filtro indicado **471/471** (20 nuevas en `PruebasPreguntas`), más `PruebasTextos|PruebasSegundoPlano` 11/11; `CompilarApk` bien (meta-dato comprobado en el manifiesto fusionado); `link.xml` y `addressables_content_state.bin` devueltos a como estaban. Resultados en `Logs/preguntas-*.xml|log`.
- Pendiente: comprobación manual en el móvil (notificación con la app cerrada y «pregunta abierta» en logcat).
- Arreglos de la revisión: programar solo con las visitas leídas (si no, se decide en la primera lectura) y cancelar la recién programada si `Crear` dice que ya existía y no sigue nueva; `creado` sin hora del servidor → hora local de la decisión; canal con pantalla bloqueada privada; icono pequeño `icono_notificacion` (`Assets/Iconos/IconoNotificacion.png`) y reprogramar al reiniciar el móvil, puestos por `ConfigurarAndroid.ConfigurarNotificaciones`; `INotificaciones.CancelarTodas` al salir de la cuenta; `ServicioVisitas.Comprobar` una vez por minuto desde `Arranque.Update`. Pruebas 144/144 (`PruebasPreguntas|PruebasVisitas|PruebasArranque|PruebasSegundoPlano|PruebasBienvenida`) y APK bien.
