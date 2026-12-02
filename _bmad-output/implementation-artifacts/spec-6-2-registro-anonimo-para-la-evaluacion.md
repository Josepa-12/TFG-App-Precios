---
title: 'Historia 6.2: registro anónimo para la evaluación'
type: 'feature'
created: '2026-11-18'
status: 'review'
route: 'dispatch'
review_loop_iteration: 1
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 6'
  - '{project-root}/_bmad-output/planning-artifacts/architecture/architecture-TFG-App-Precios-2026-11-16/ARCHITECTURE-SPINE.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Las métricas de la memoria (SM-2, SM-3, SM-4) necesitan datos de uso reales, solo con consentimiento y sin identificar a nadie (FR59, AD-16).

**Approach:** Puerto `IRegistroEventos` con adaptador Firestore en `evaluacion/<idAnonimo>/eventos`. Consentimiento en la bienvenida (3.1), cambiable en Ajustes > Privacidad. Los servicios publican eventos de dominio y un único `ServicioEvaluacion` los traduce a la lista cerrada.

## Boundaries & Constraints

**Always:**
- **Id anónimo:** GUID por instalación en `IPreferencias` (`evaluacion.id`), sin relación con el uid; se genera al aceptar. Retirar el consentimiento deja de registrar (no borra lo enviado; ver pregunta 1).
- **Consentimiento:** casilla en el paso de permisos de la bienvenida (3.1) "Participar en la evaluación del TFG (anónimo)", desmarcada por defecto, con texto explicativo; mismo interruptor en Ajustes > Privacidad y ubicación. Sin consentimiento, `RegistroNulo`.
- **Eventos** (lista cerrada, `snake_case`): `visita_verificada`, `pregunta_respondida`, `pregunta_aplazada`, `aporte_creado`, `confirmacion`, `compra_tienda`.
  - Campos: `nombre`, `creado` (`ServerTimestamp`) y datos mínimos sin ubicación exacta ni uid: `plantilla` (todos los que tienen lugar), `frescura` del precio mostrado en `confirmacion` y `aporte_creado` (SM-4), `tipoAporte` en `aporte_creado`, `cosmeticoId` en `compra_tienda`. Nunca `lugarId` (permitiría reidentificar con la visita; ver pregunta 2).
- **Fuente única:** `ServicioEvaluacion` se suscribe a `VisitaCreada`, `PreguntaRespondida`, `PreguntaAplazada`, `AporteCreado`, `CompraTienda`; ningún otro módulo llama a `IRegistroEventos`.
- **Reglas:** `evaluacion/{id}/eventos/{e}`: solo crear, `nombre` de la lista, campos permitidos por evento, `creado == request.time`; lectura, update y delete denegados desde la app. No exige sesión (participan también usuarios sin cuenta).
- Sin conexión: cola de Firestore.

**Never:** sin uid, sin coordenadas, sin `lugarId`, sin leer eventos desde la app.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Sin consentimiento | Visita creada | Nada registrado |
| Con consentimiento | Visita creada | `visita_verificada` con `plantilla` |
| Aplazar | "Más tarde" | `pregunta_aplazada` |
| Confirmar | Confirmación de precio antiguo | `confirmacion` con `frescura: antiguo` y `aporte_creado` |
| Compra | Dorada | `compra_tienda` con `cosmeticoId` |
| Retirar | Desactivar en Ajustes | Deja de registrar |
| Regla nombre | `nombre: otro` | Denegado |
| Regla leer | Leer eventos | Denegado |
| Regla campo | Evento con `uid` | Denegado |

</frozen-after-approval>

## Open Questions

1. **Retirar el consentimiento.** Resuelta 02/12: **A**. A) Deja de registrar; lo enviado sigue (anónimo e irreconocible) y se explica en el texto (recomendado). B) Borrar lo enviado: la app no puede (no lee ni borra); lo haría el administrador con el id que le diera el usuario.
2. **¿`lugarId` en los eventos?** Resuelta 02/12: **A**. A) No (recomendado: más privado; SM-2 a SM-4 no lo necesitan). B) Sí, para analizar por lugar.

## Code Map

- Nuevos: `Aplicacion/IRegistroEventos.cs`, `Aplicacion/EventoEvaluacion.cs`, `Aplicacion/ServicioEvaluacion.cs`, `Adaptadores/Firebase/RegistroFirestore.cs`, `Aplicacion/RegistroNulo.cs`.
- `UI/PantallaBienvenida.cs` (casilla), `UI/PantallaAjustes.cs` (interruptor).
- `Arranque/Arranque.cs`: suscripciones.
- `firebase/firestore.rules` y pruebas. Tests: `PruebasEvaluacion.cs`.

## Tasks & Acceptance

**Execution:**
- [x] Puerto, servicio y adaptador.
- [x] Consentimiento en bienvenida y Ajustes.
- [x] Reglas y pruebas.
- [x] Pruebas de la matriz.

**Acceptance Criteria:**
- Dada la suite EditMode y la de reglas, cuando se ejecutan, entonces cada fila de la matriz pasa.

## Spec Change Log

- 02/12/2026: implementado según las respuestas A/A ya aprobadas. `CompraTienda` se conecta al evento real `ServicioProgreso.Comprado`.
- Frescura: `al_dia`, `podria_haber_cambiado`, `antiguo`; `sin_precio` indica que no había un precio con frescura. Se captura al iniciar el envío, antes de esperar al servidor. Plantillas: `servicio_local`, `hosteleria`, `ocio`.
- El consentimiento y el GUID solo se guardan en preferencias locales. Retirarlo conserva el GUID y lo entregado a Firestore (incluida su cola); el texto lo explica. PC/editor/captura usan `RegistroNulo`.

## Review Triage Log

- Revisión local, 02/12: corregidos el registro de claves en `PrepararInterfaz`/`ClavesTexto.Todas`, la inclusión explícita de `evaluacion.test.js` en `npm test` y la altura cero del hueco de Ajustes.
- Revisados: campos cerrados sin uid/lugar/coordenadas, frescura capturada antes de esperar, id automático, bajas de suscripciones, estado y rol Toggle para TalkBack, texto al 200 % y composición sin cuenta. Los errores de evaluación no interrumpen la acción del usuario.
- Límite: mientras Firebase se prepara no se invoca su SDK ni se retienen eventos en otra cola; una vez listo, se usa su cola sin conexión. Pendiente comprobar TalkBack en dispositivo y publicar las reglas; no se ha hecho commit ni push.

## Verification

**Commands:**
- EditMode por lotes, solo `PruebasEvaluacion|PruebasBienvenida|PruebasAjustes|PruebasArranque|PruebasCapas|PruebasTextos`, con Unity cerrado antes de arrancar: **121/121 correctas**; resultado final en `evaluacion-final.xml` y `evaluacion-final.log` del scratchpad indicado por el usuario.
- PowerShell: `npm ci` y `npm test` desde `firebase/pruebas`: **294/294 correctas** (74 nuevas); resumen en `reglas-evaluacion-2.log` del mismo scratchpad.
- Matriz: visitas con/sin consentimiento, aplazamiento, respuesta, confirmación antigua + aporte, compra dorada, retirada y reglas de nombre/lectura/uid. Además: persistencia, cierre de sesión, desuscripción, fallo del registro, cola, campos exactos y controles en panel al 100/200 %.
