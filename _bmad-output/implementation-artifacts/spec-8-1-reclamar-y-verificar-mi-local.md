---
title: 'Historia 8.1a: reclamar y verificar mi local (sembrado y reglas)'
type: 'feature'
created: '2026-12-02'
status: 'review'
baseline_commit: '723a12006f8da43670333b5a1f5b49db1e1384f4'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 8'
  - '{project-root}/_bmad-output/planning-artifacts/architecture/architecture-TFG-App-Precios-2026-11-16/ARCHITECTURE-SPINE.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Un dueño no puede demostrar que el local es suyo (FR43, FR10) y el servidor no tiene dónde guardar la propiedad ni el correo público de cada local.

**Approach:** Partida en dos (usuario, 02/12). Esta parte 8.1a es solo servidor: un script del administrador siembra `contactosLugares/<id>` con los correos de una tabla a mano, y las reglas de Firestore abren `propiedad/<lugarId>` con sus pruebas. Sin código de Unity. La 8.1b (servicio, verificación de correo, hoja de reclamar y «¿Es tu negocio?» en la ficha) queda en `deferred-work`.

## Boundaries & Constraints

**Always:**
- **Decisión (02/12):** los correos salen de una tabla a mano `firebase/sembrar/contactos.json` (`{ "<lugarId>": "correo" }`); sin entrada, el local queda sin contacto y su reclamación irá a aprobación manual. No se tocan los datos base ni el exportador.
- **Sembrado** (`firebase/sembrar/`, Node + Admin SDK; `package.json`, `sembrar.js`, `contactos.json`, `LEEME.md`): lee `contactos.json`, comprueba que cada id existe en `unity/PriceMap/Assets/Datos/Resources/lugares.json` y que el correo es válido, lo pasa a minúsculas y escribe `contactosLugares/<id> = {email}` con `set`. Idempotente. Funciona contra el emulador (`FIRESTORE_EMULATOR_HOST`) y contra el proyecto real con credenciales del administrador; nunca guarda credenciales en git. Un id o correo inválido aborta antes de escribir nada.
- **Reglas `contactosLugares/{lugarId}`:** `get` solo con sesión; `list` y escritura denegados a la app.
- **Reglas `propiedad/{lugarId}`** `{uid, estado: 'verificada'|'pendiente', creado}`, campos exactos, `creado == request.time`, `uid == request.auth.uid`, id válido (`identificadorValido`), `get` con sesión (para «ya reclamado»), `list` denegado:
  - Crear `verificada`: solo `esNegocio()`, `request.auth.token.email_verified == true` y `request.auth.token.email.lower() == get(contactosLugares/<id>).data.email` (si no hay contacto, no).
  - Crear `pendiente`: solo `esNegocio()` y si no existe propiedad (un reclamante a la vez).
  - Update: solo su dueño, de `pendiente` a `verificada` cumpliendo la misma condición; nada más cambia.
  - Delete: solo su dueño (se usa al borrar la cuenta en la 8.1b). La aprobación manual la hace el administrador en la consola.
- Las reglas nuevas no usan comodín y no abren nada más.

**Never:** sin verificación por SMS ni por carta, sin panel web de administración, sin tocar `Assets/` ni la app.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Coincide | Negocio verificado, correo = contacto | Crear `verificada`: permitido | N/A |
| Mayúsculas | Correo de la cuenta `Info@Local.es`, contacto `info@local.es` | Permitido | N/A |
| No coincide | Correo distinto | `verificada` denegada; `pendiente` permitida | N/A |
| Sin verificar | `email_verified` falso | `verificada` denegada | N/A |
| Sin contacto | No existe `contactosLugares/<id>` | `verificada` denegada; `pendiente` permitida | N/A |
| Ya reclamado | Existe `propiedad` de otro | Crear `pendiente` denegado | N/A |
| Cliente o sin tipo | Cuenta cliente | Crear cualquiera denegado | N/A |
| Otro uid | `uid` ajeno en el documento | Denegado | N/A |
| Subir de nivel | Dueño pendiente cumple la condición | Update a `verificada`: permitido; sin cumplirla o por otro: denegado | N/A |
| Contactos | `list`, escribir, leer sin sesión | Denegado; `get` con sesión permitido | N/A |
| Sembrar dos veces | Ejecutar el script otra vez | Mismos documentos | N/A |
| Tabla mala | Id desconocido o correo sin `@` | Aborta sin escribir nada | Mensaje con la línea |

</frozen-after-approval>

## Code Map

- `firebase/firestore.rules` -- tras `vigilados`: funciones `propiedadValida`/`correoCoincide` y los dos `match`; reutilizar `esNegocio`, `identificadorValido`, `esDueno`.
- `firebase/pruebas/vigilados.test.js` -- plantilla de las pruebas (env, `usuario(uid, datos)`, `assertFails`); `package.json` lista los archivos de `npm test`: añadir `propiedad.test.js`.
- `firebase/pruebas/propiedad.test.js` -- nuevo; contexto con token: `env.authenticatedContext(uid, { email, email_verified })`.
- `firebase/sembrar/*` -- nuevo; `unity/PriceMap/Assets/Datos/Resources/lugares.json` solo se lee (campo `lugares[].id`).
- `firebase/LEEME.md` -- añadir sección del sembrado y de la aprobación manual en la consola.

## Tasks & Acceptance

**Execution:**
- [x] `firebase/sembrar/` -- script, `contactos.json` (vacío con el formato explicado en el LEEME) y su `package.json` -- sembrado idempotente y validado
- [x] `firebase/pruebas/` -- prueba del script (módulo con la lógica pura: leer, validar, normalizar) y `propiedad.test.js` con cada fila de la matriz -- cubrir reglas y sembrado
- [x] `firebase/firestore.rules` -- reglas de `contactosLugares` y `propiedad` -- frontera de seguridad (AD-5, AD-6)
- [x] `firebase/LEEME.md`, `_bmad-output/implementation-artifacts/sprint-status.yaml` -- documentar y pasar 8-1 a `review` al cerrar

**Acceptance Criteria:**
- Dada la suite de reglas con el emulador, cuando se ejecuta `npm test`, entonces pasan todas las existentes y cada fila de la matriz.
- Dado el script con la tabla de prueba contra el emulador, cuando se ejecuta dos veces, entonces `contactosLugares` queda igual.

## Implementation Notes

## Spec Change Log

## Review Triage Log

| Hallazgo | Veredicto | Ruta | Evidencia |
|---|---|---|---|
| Contacto guardado con mayúsculas o sin `email` rompe la verificación | medium | patch | `correoCoincide` comparaba sin `.lower()` el guardado; arreglado y probado (49 pruebas de propiedad) |
| Pruebas sin token con `email` numérico o `email_verified` en texto | low | patch | Añadidas |
| BOM en `propiedad.test.js` | low | patch | Quitado |
| Un `pendiente` ajeno bloquea al dueño real (okupa) | medium | defer | Es lo que fija el spec (un reclamante a la vez, aprobación manual); el administrador borra en la consola |
| `contactosLugares` legible con sesión (ids salen de `lugares.json`) | low | defer | Lo fija el spec; son correos públicos de negocios; falta valorar RGPD en la memoria |
| Sembrado por lotes de 500 sin prueba de más de un lote | low | defer | Tabla real pequeña; sin ruta alterna de lugares en `sembrar()` |
| Fallo de red entre lotes deja escritura parcial | false | reject | Idempotente: repetir completa; ya dicho en el LEEME |
| Token con correo obsoleto promociona | false | reject | Límite de Firebase Auth (token de 1 h); no atacable sin la cuenta |
| `FIRESTORE_EMULATOR_HOST` activo con el proyecto real | low | reject | Guardia añadiría complejidad; improbable |
| Etiqueta de dominio de más de 63 o clave en regex con valores anidados | low | reject | Falla igualmente o no causa daño; solo cambia el mensaje |
| Sin `--dry-run`, docs de `npm ci` repetidas, `firebase-admin` con `^` | low | reject | Cosmético para un script del administrador |

## Verification

**Commands:**
- `cd firebase/pruebas && npm ci && npm test` (en PowerShell, puerto 8080 libre) -- expected: todas las pruebas pasan, sin fallos nuevos

### Resultado de implementación (02/12/2026)

- Sembrado con Admin SDK, validación completa previa, normalización, lotes de 500,
  tabla inicial vacía, lockfile y guía de emulador/ADC. Sin cambios en Unity.
- Reglas de contactos y propiedad con pruebas de permisos, campos, promoción y borrado.
- 436 pruebas aprobadas: 377 existentes, 45 de propiedad y 14 de sembrado.
- `npm ci` estándar bloqueado por `spawn EPERM`; instalación completada con
  `npm ci --ignore-scripts --no-audit --no-fund`. El lockfile del sembrado usa las
  mismas dependencias resueltas del exportador existente, sin modificarlo.
- `npm test` no pudo lanzar Java desde Node por la restricción de procesos.
  Verificación equivalente: emulador 1.22.0 arrancado directamente con Java 21,
  `-Duser.language=en -Duser.country=US`, puerto 8081, proyecto `demo-pricemap`;
  cada archivo del comando npm ejecutado por separado con
  `node --test --test-isolation=none --test-timeout=30000 <archivo>` y
  `FIRESTORE_EMULATOR_HOST=127.0.0.1:8081`. Todos pasan, sin omisiones.
  La locale española del emulador falla por un recurso de traducción ausente.
- Prueba integrada: dos sembrados dejan documentos idénticos; id/correo inválido
  posterior a una entrada válida no cambia ningún documento. Además se ejecutó
  dos veces el CLI con una tabla temporal válida: ambas terminaron correctamente.
- Pendiente operativo: llenar contactos reales y publicar reglas; no se ha escrito
  en el proyecto real. 8.1b sigue diferida. Fallos de red entre lotes pueden dejar
  sembrado parcial recuperable repitiendo el script (documentado).