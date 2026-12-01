---
title: 'Historia 4.9, parte 1: avisos del aporte sin conexión'
type: 'feature'
created: '2026-12-01'
status: 'done'
baseline_commit: 'c98f7bd5bd3f97ffd6a140b7b85fc3b422fea99f'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Sin conexión el lote del aporte queda en la cola de Firestore; a los 8 s la app lo da por bueno con «¡Gracias por tu respuesta!» y nunca dice si luego se publicó o se rechazó (FR30, AD-8, UX-DR15/16).

**Approach:** Un aporte que pasa la espera queda «pendiente» con un aviso que lo dice; cuando el lote se resuelve, aviso de publicado o de rechazo. Sin cola propia: solo la de Firestore. Esta parte cubre la app abierta; tras cerrar y abrir la app, la 4.9b.

## Boundaries & Constraints

**Decisiones (01/12, usuario):** 1) «Lo ven todos» (escuchar los aportes de otros en la ficha) pasa a la 4.10; 2) avisos solo si tarda; 3) rechazo según el motivo; 4) historia partida: reinicio con aportes en cola → 4.9b.

**Always:**
- **Con conexión** (el lote responde antes de 8 s): igual que hoy, «¡Gracias por tu respuesta!» (o «¡Pionero!…»).
- **Pendiente** (vence la espera): `Gracias` y toast «¡Gracias! Se enviará cuando tengas conexión» (también si era pionero). El aporte entra en `ServicioAportes.Pendientes` (memoria).
- **Se publica** después: toast «Tu precio ya está publicado»; evento `AportePublicado(Aporte)`; sale de `Pendientes`.
- **Rechazo `SinPermiso`** (visita caducada): `visitas.RechazarAporte` (como hoy) y toast «No se pudo publicar tu precio: la visita ha caducado». **Otro error:** `visitas.Restaurar` (vuelve a pendientes, como hoy) y toast «No se pudo enviar tu precio. Puedes repetirlo desde €». Evento `AporteRechazado(Aporte, string error)`; sale de `Pendientes`. Ninguno da recompensa (la 4.11 sumará solo tras publicar).
- Los avisos salen aunque la hoja esté cerrada o haya otra pregunta abierta; uno por aporte, nunca repetido. Al cambiar de cuenta o cerrar sesión, `Pendientes` se vacía y no salen avisos de la cuenta anterior.
- **Un solo camino:** solo `AportesFirestore` escribe en `/aportes/` (prueba que recorre `Assets/Scripts`); la parte pública sigue sin autor.
- Textos con clave en `ClavesTexto` (y en `Todas`) + `TextosEs` + tabla de Localization.

**Never:** cola o reintentos propios (AD-8); vigilar aportes tras reiniciar (4.9b); escuchar aportes de otros o tocar la ficha (4.10); avisos de la valoración; recompensa o monedas (4.11); cambiar reglas de Firebase.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Con conexión | Lote responde en < 8 s | «¡Gracias por tu respuesta!»; `Pendientes` vacío | N/A |
| Sin conexión | Lote sin respuesta a los 8 s | `Gracias`, toast «¡Gracias! Se enviará…», aporte en `Pendientes` | N/A |
| Pionero pendiente | Pionero sin respuesta a los 8 s | Toast pendiente (no el de pionero) | N/A |
| Se publica | Lote pendiente termina bien | Toast «Tu precio ya está publicado», `AportePublicado` una vez | N/A |
| Caducada | Lote pendiente → `SinPermiso` | Visita descartada, toast «…la visita ha caducado» | Sin recompensa |
| Otro fallo | Lote pendiente → `Desconocido` | Visita a pendientes, toast «…Puedes repetirlo desde €» | Sin recompensa |
| Hoja cerrada | Se publica con la hoja cerrada | Toast igualmente | N/A |
| Cambio de cuenta | Sesión cambia con un pendiente que luego responde | Sin aviso, `Pendientes` vacío | N/A |
| Un solo camino | Código fuente | Solo `AportesFirestore` escribe `/aportes/` | N/A |

</frozen-after-approval>

## Code Map

- `Scripts/Aplicacion/ServicioAportes.cs` -- `EnviarPrecio` (l.186-217: `WhenAny` con `esperar`; l.195 da por bueno al vencer): marcar pendiente (`Pendientes`, y `EnvioPendiente` del flujo actual para elegir el texto del toast). `Observar` (l.223-235) ya hace `RechazarAporte`/`Restaurar`; añadir el resultado bueno (`AportePublicado`) y `AporteRechazado`, y lanzar el evento aunque la visita ya no esté abierta (hoy el `Error` solo se pone si sigue abierta: mantenerlo). La guarda de sesión (`turno != sesion`, uid) evita avisos de otra cuenta; `Sesion()` (l.43-48) vacía `Pendientes`. `AporteCreado` sigue igual (sin suscriptores).
- `Scripts/UI/PantallaMapaPreguntas.cs` -- toast de gracias l.125-131: con `EnvioPendiente`, el texto pendiente; suscribirse (y desuscribirse al destruir) a `AportePublicado`/`AporteRechazado` → `MostrarToast` (`PantallaMapa.cs:2466-2476`).
- `Scripts/UI/ClavesTexto.cs`, `Editor/PrepararInterfaz.cs` (`TextosEs`, `AsegurarTextos`), `Localizacion/*.asset` -- cuatro textos nuevos (regenerar con `AsegurarTextos`).
- Pruebas: `Tests/EditMode/PruebasAportes.cs` (espera controlada y `ResponderLote` con `TaskCompletionSource`; modelos de espera l.~166 y ~411), `PruebasPreguntasEnPanel.cs` (toasts, `pantalla.Toast.Texto.text`), prueba de un solo camino (modelo: las que leen código, p. ej. «Java leído» en `PruebasInicio`).

## Tasks & Acceptance

**Execution:**
- [x] `ServicioAportes.cs` -- pendientes, eventos y cambio de cuenta.
- [x] `PantallaMapaPreguntas.cs` + textos -- los cuatro avisos.
- [x] Pruebas -- una por fila de la matriz.

**Acceptance Criteria:**
- Dada la suite filtrada, cuando se ejecuta, entonces cada fila de la matriz pasa y nada de preguntas, aportes, visitas ni cuentas se rompe.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasPreguntas|PruebasPreguntasEnPanel|PruebasFlujoPregunta|PruebasAportes|PruebasVisitas|PruebasCuentas|PruebasArranque|PruebasTextos"` -- expected: todo en verde.

**Manual checks (móvil):**
- Modo avión, aportar (toast pendiente), quitar el modo avión con la app abierta → «Tu precio ya está publicado».
