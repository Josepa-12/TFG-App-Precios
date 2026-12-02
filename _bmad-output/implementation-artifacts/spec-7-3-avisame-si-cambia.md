---
title: 'Historia 7.3: avísame si cambia'
type: 'feature'
created: '2026-11-18'
status: 'in-review'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 7'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Para saber si un precio cambia hay que mirar la ficha cada día (FR12, FR10, FR57).

**Approach:** Botón "Avísame si cambia" en la ficha; guarda en `usuarios/<uid>/vigilados/<lugarId>` una huella del precio mostrado. Al abrir o volver a la app, `ServicioVigilancia` recalcula y, si la huella cambió, lanza una notificación local que abre la ficha. Se desactiva desde la ficha y "Tu actividad".

## Boundaries & Constraints

**Always:**
- **Huella** (`HuellaPrecio`, Dominio, pura): texto estable con los precios mostrados de todos los conceptos y variantes del lugar (id + forma + céntimos), sin origen ni frescura. "Sin precio" = huella vacía.
- **Guardado:** `{lugarId, huella, nombre, creado}`, por `ServicioLugares` (dueño de los avisos activados, AD-18). Sin cuenta: `ExigirCuenta`.
- **Botón:** "Avísame si cambia" (con precio) o "Avísame cuando tenga precio" (sin precio); activado: "Te avisaremos" con estado seleccionado; otro toque lo desactiva.
- **Comprobación:** al arrancar y en `OnApplicationFocus(true)`, máximo una vez cada 15 min; lee del servidor (`GetSnapshotAsync(Source.Server)` de los lugares vigilados; sin conexión no comprueba). Si la huella cambió:
  - Notificación local inmediata "Cambió el precio en Clínica Areas" / "Clínica Areas ya tiene precio"; al tocarla abre la ficha.
  - Actualiza la huella guardada (para no repetir).
- **Sin permiso de notificaciones:** toast al volver y punto en "Tu actividad".
- **Lista:** en la ficha (estado del botón) y en "Tu actividad" bloque "Avisos activos" con nombre y botón "Desactivar".
- **Reglas:** `usuarios/{uid}/vigilados/{lugarId}`: solo el dueño; campos exactos.
- AD-7: sin push del servidor; solo comprobación al abrir o volver (Deferred de la arquitectura).

**Never:** sin comprobaciones en segundo plano.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Activar | Clínica Areas con precio | Guardado con huella; botón "Te avisaremos" |
| Sin precio | ChemaBarber | Botón "Avísame cuando tenga precio" |
| Cambia | Al volver, mandan los clientes con otro valor | Notificación "Cambió el precio…"; huella actualizada |
| Tiene precio | ChemaBarber recibe su primer aporte | "ChemaBarber ya tiene precio" |
| Igual | Solo cambia la frescura | Sin notificación |
| Frecuencia | Volver dos veces en 5 min | Una comprobación |
| Sin conexión | Al volver | No comprueba |
| Sin permiso | Notificaciones denegadas | Toast y punto en actividad |
| Desactivar | Desde actividad | Documento borrado; botón normal en la ficha |
| Tocar notificación | App cerrada | Abre la ficha del lugar |

</frozen-after-approval>

## Code Map

- Nuevos: `Dominio/HuellaPrecio.cs`, `Aplicacion/ServicioVigilancia.cs`, `Adaptadores/Firebase/VigiladosFirestore.cs`, `UI/BotonAvisame.cs`.
- `Aplicacion/INotificaciones.cs` (4.3; notificación inmediata con datos de lugar), `ServicioLugares.cs`.
- `UI/FilaAcciones.cs`, `UI/PantallaActividad.cs`, `Arranque/Arranque.cs` (foco).
- `firebase/firestore.rules` y pruebas. Tests: `PruebasVigilancia.cs`.

## Tasks & Acceptance

**Execution:**
- [x] Huella y pruebas.
- [x] Guardar y quitar vigilados; reglas.
- [x] Comprobación al abrir y volver con notificación.
- [x] Botón en la ficha y bloque en actividad.

**Acceptance Criteria:**
- Dada la suite EditMode y la de reglas, cuando se ejecutan, entonces cada fila de la matriz pasa.

## Spec Change Log

**Decisiones del usuario (02/12, maqueta `docs/diseno/vigilancia/maqueta.html`):** ficha, opción B (botón con texto de 44 dp bajo las acciones, campana dibujada con Painter2D; activado: fondo azul claro y «Te avisaremos», estado seleccionado en TalkBack; otro toque desactiva con toast «Aviso desactivado»). «Tu actividad», opción B (bloque «Avisos activos» dentro de Favoritos, solo si hay alguno; sin pestaña nueva). Solo clientes ven el botón (ni negocio ni puntos libres; sin cuenta sí, y pide cuenta y vuelve a la acción).

**Decididas por Claude, aceptadas por el usuario (02/12):**
1. Tope de 20 avisos activos por usuario (toast «Ya vigilas 20 lugares» al intentar el 21.º; no se comprueba en las reglas).
2. La notificación sale también con la app en primer plano (Android la muestra igual); sin permiso, toast al volver (con el nombre si es un lugar; «…en N lugares que vigilas» si son varios).
3. La huella se calcula con el mismo precio mostrado de la ficha (incluye aportes de clientes y «oficial más nuevo gana»), ignorando frescura, origen y «En revisión» (`HuellaPrecio`, formas y céntimos por concepto y variante, ordenados; > 2000 caracteres se resume con un hash `h:`).
4. La comprobación lee del servidor la colección de aportes de cada lugar vigilado (una lectura por lugar, `IAlmacen.LeerColeccionDelServidor` con `Source.Server`), como mucho 20 lugares cada 15 min; sin conexión no comprueba y no gasta el intervalo (se reintenta al volver); sin sesión de cliente tampoco (queda pedida para cuando haya).
5. Tras notificar se actualiza la huella guardada (antes de mostrar la notificación); si falla guardarla, se vuelve a notificar la próxima vez (aceptado).
6. Sin permiso de notificaciones: toast al volver y punto rojo en la fila «Ver mi actividad» del perfil (y TalkBack «Hay cambios de precio sin avisar»); se quita al abrir «Tu actividad». No hay punto en el avatar.
7. Reglas: `usuarios/{uid}/vigilados/{lugarId}`: dueño y `esCliente()` para crear y actualizar; campos exactos `lugarId`, `huella` (≤ 2000), `nombre` (≤ 200), `creado == request.time` al crear; el update solo cambia la huella; borrar, el dueño siempre (desactivar y borrar la cuenta; va antes que `usuarios/<uid>` en `DocumentosDe`).
8. Canal nuevo «Avisos de precio» (`avisos_precio`, privado en bloqueo). La notificación lleva los datos `vigilancia|<uid>|<lugar>`; `ServicioVigilancia.Revisar` toma la notificación tocada antes que `ServicioVisitas.Revisar` y le pasa las que no son suyas (`ServicioVisitas.Tocada`).

**Implementación (02/12):** Dominio `HuellaPrecio`; Aplicación `IVigilados`/`Vigilado`/`LecturaVigilados`, `ServicioVigilancia`, `IAlmacen.LeerColeccionDelServidor`, `IAportesPublicos.LeerDelServidor`, `ServicioAportesLugares.ConAportes(lugar, aportes)`/`LeerDelServidor`, `INotificaciones.Mostrar`, `ServicioActividad.Vigilados/DesactivarAviso`, `ServicioCuentas.Vigilancia` (+ espera de lectura y `DocumentosDe(…, vigilados)`); adaptadores `VigiladosFirestore`, `NotificacionesAndroid.Mostrar`; UI `BotonAvisame`, `FichaLugar.Avisame/FilaAvisame`, parcial `PantallaMapaVigilancia`, bloque en `PantallaActividad`, punto en `FilaPerfil`/`EntradaPerfil`; reglas y `firebase/pruebas/vigilados.test.js`; textos `vigilancia.*`.

## Review Triage Log

## Verification

**Commands:**
- Pruebas EditMode por lotes; `npm test` de reglas.

**Manual checks:**
- Dos móviles: uno vigila, el otro aporta tres veces; el primero recibe la notificación al volver.
