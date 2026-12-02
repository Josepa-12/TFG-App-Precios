---
title: 'Historia 8.1b: servicio de propiedad y correo verificado'
type: 'feature'
created: '2026-12-02'
status: 'done'
baseline_commit: 'f71a336b8b40c8b203a68fbdd6ccf12af8483a69'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-8-1-reclamar-y-verificar-mi-local.md'
  - '{project-root}/_bmad-output/planning-artifacts/architecture/architecture-TFG-App-Precios-2026-11-16/ARCHITECTURE-SPINE.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Con las reglas de la 8.1a ya publicables, la app no sabe reclamar un local, ni si el correo de la cuenta está verificado, ni borrar la propiedad al borrar la cuenta (FR10, FR43).

**Approach:** Partida (usuario, 02/12). Esta 8.1b es solo lógica, sin pantalla: `ServicioNegocio` decide y escribe la reclamación; `UsuarioCuenta` sabe si el correo está verificado y `ICuentas` puede reenviar el enlace; el borrado de la cuenta quita la propiedad. La hoja de reclamar y «¿Es tu negocio?» en la ficha son la 8.1c (`deferred-work`).

## Boundaries & Constraints

**Always:**
- **Dominio** (sin dependencias): `Propiedad` (`Uid`, `EstadoPropiedad` Pendiente|Verificada) y `ReglaCorreo` (`Coincide(cuenta, contacto)` sin mayúsculas ni espacios; `Enmascarar("info@clinicaareas.es")` → `i***@clinicaareas.es`).
- **Correo verificado:** `UsuarioCuenta.CorreoVerificado` (Firebase `IsEmailVerified`; Google lo trae a verdadero). `ICuentas`: `EnviarVerificacion(ct)` (a su correo), `CambiarCorreo(nuevo, ct)` (`SendEmailVerificationBeforeUpdatingEmail`: UX-DR16, «Reenviar enlace» también tras caducar) y `Recargar(ct)` (vuelve a leer al usuario y renueva el token con `GetTokenAsync(true)`, para que las reglas vean `email_verified`; actualiza `Usuario` y avisa `Cambiado`). Errores con códigos de `ErroresCuenta` (nuevos solo si hacen falta, p. ej. exigir inicio reciente). `CuentasFalsas` y el acceso falso los simulan.
- **`ServicioNegocio`** (`cuentas.Negocio`, lo crea `Arranque` junto a los demás con `INegocio`/`NegocioFirestore` sobre `IAlmacen`): `Reclamar(lugarId)` → `ResultadoReclamo` (`Verificada`, `Pendiente` con motivo `CorreoNoCoincide` (con el contacto enmascarado) o `SinContacto` o `CorreoSinVerificar`, `YaReclamado`, `NoPermitido` (sin sesión, cliente o borrando la cuenta), `Fallo`). Lee `contactosLugares/<id>` y `propiedad/<id>`; si ya hay propiedad de otro, `YaReclamado` sin escribir; escribe `verificada` solo si `CorreoVerificado` y `Coincide`, si no `pendiente`. `Promover(lugarId)` (pendiente propia → verificada si ahora cumple; si no, mismo motivo). `De(lugarId)` → `Propiedad?` y `Mia` (para ocultar «¿Es tu negocio?» con propiedad verificada). Solo lee con el servidor cuando hay conexión; sin ella, `Fallo(SinConexion)` (no se reclama a ciegas).
- **Mis locales (decisión de diseño):** como las reglas niegan `list` de `propiedad`, cada reclamación escribe en un solo lote `propiedad/<id>` y su espejo `usuarios/<uid>/locales/<id> = {lugarId, creado}`. `ServicioNegocio.Locales` (escucha de la subcolección, como `ServicioFavoritos.Documentos`) los lista para el panel (8.5) y para borrar con la cuenta.
- **Reglas** (`firestore.rules`, ampliar la 8.1a): `usuarios/{uid}/locales/{lugarId}`: leer y borrar su dueño; crear solo su dueño con `esNegocio()`, campos exactos y `existsAfter(propiedad/<id>)` con `getAfter(...).data.uid == uid` (lote cruzado, patrón de `aportes`); sin update. `propiedad` sigue como en la 8.1a.
- **Borrar la cuenta:** `ServicioCuentas.DocumentosDe` añade, para cada local, `propiedad/<id>` y `usuarios/<uid>/locales/<id>` antes de `usuarios/<uid>`; `Borrando` espera la lectura de `Negocio` como hace con `Vigilancia` (solo si es negocio); si algo falla tras borrar, `Restaurar` como ya hace.

**Never:** sin pantalla ni textos de interfaz (8.1c); sin aprobar propiedades desde la app; sin cambiar el tipo de cuenta (3.4).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Coincide | Negocio, correo verificado = contacto | `Verificada`; escribe propiedad y espejo | N/A |
| Mayúsculas | `Info@X.es` vs `info@x.es` | `Verificada` | N/A |
| No coincide | Correo verificado distinto | `Pendiente(CorreoNoCoincide, c***@x.es)` | N/A |
| Sin verificar | `CorreoVerificado` falso | `Pendiente(CorreoSinVerificar)`, no `Verificada` | N/A |
| Sin contacto | Sin `contactosLugares/<id>` | `Pendiente(SinContacto)` | N/A |
| Ya reclamado | `propiedad` de otro | `YaReclamado`, sin escribir | N/A |
| Cliente o sin sesión | `EsCliente` o sin usuario | `NoPermitido` | N/A |
| Promover | Pendiente propia, correo ahora verificado y coincide | `Verificada` | Si no, `Pendiente` con su motivo |
| Sin conexión | Servidor no responde | `Fallo(SinConexion)`, nada escrito | N/A |
| Reenviar | `CambiarCorreo` o `EnviarVerificacion` | Enlace enviado; error con código | `ErroresCuenta` |
| Borrar cuenta | Dueño de 2 locales | `DocumentosDe` lista `propiedad` y `locales` de ambos antes de `usuarios` | Falla → `Restaurar` |
| Espejo ajeno | Crear `locales` de otro uid o sin propiedad | Reglas deniegan | N/A |

</frozen-after-approval>

## Code Map

- `Aplicacion/ICuentas.cs`, `Aplicacion/ServicioCuentas.cs` (`DocumentosDe` l. 454, borrado l. 565-584, `Vigilancia` l. 63 como modelo), `Adaptadores/Firebase/IAccesoAuth.cs`, `AccesoAuth.cs` (`Leido`, `Actual()`), `CuentasFirebase.cs`, `CuentasFalsas.cs` -- correo verificado y reenvíos.
- Modelo a copiar: `Aplicacion/ServicioAvisos.cs`+`IAvisos.cs` y `Adaptadores/Firebase/AvisosFirestore.cs`; escucha de colección: `ServicioVigilancia`+`VigiladosFirestore`; `Aplicacion/IAlmacen.cs` (`Leer`, `EscribirLote`, `Borrar`); `AlmacenEnMemoria`.
- Nuevos: `Dominio/Propiedad.cs`, `Dominio/ReglaCorreo.cs`, `Aplicacion/INegocio.cs`, `ServicioNegocio.cs`, `Adaptadores/Firebase/NegocioFirestore.cs`; `Arranque/Arranque.cs` (junto a `ServicioAvisos`, l. ~360).
- `firebase/firestore.rules`, `firebase/pruebas/propiedad.test.js` (reglas del espejo).
- Pruebas EditMode: `PruebasNegocio.cs` y `PruebasReglaCorreo.cs`; ampliar `PruebasCuentas` (borrado).

## Tasks & Acceptance

**Execution:**
- [x] `Dominio/` -- `Propiedad`, `ReglaCorreo` -- coincidencia y máscara puras
- [x] `ICuentas`, `UsuarioCuenta`, `IAccesoAuth`, `AccesoAuth`, `CuentasFirebase`, `CuentasFalsas` -- `CorreoVerificado`, `EnviarVerificacion`, `CambiarCorreo`, `Recargar`
- [x] `INegocio`, `ServicioNegocio`, `NegocioFirestore`, `Arranque` -- reclamar, promover, `De`, `Locales`
- [x] `ServicioCuentas` -- `Negocio`, `DocumentosDe` con locales, lectura al borrar
- [x] `firebase/` -- reglas y pruebas del espejo `locales`
- [x] `Assets/Tests/EditMode/` -- una prueba por fila de la matriz

**Acceptance Criteria:**
- Dado el filtro `PruebasNegocio|PruebasReglaCorreo|PruebasCuentas|PruebasArranque`, cuando se ejecuta, pasan todas; con `npm test` de reglas, también.

## Implementation Notes

## Spec Change Log

## Review Triage Log

| Hallazgo | Veredicto | Ruta | Evidencia |
|---|---|---|---|
| Error de `borrar cuenta` pasó a `cuenta-inicio-reciente` (rompía `Firebase_Borrar_SinSesionDespues`) | medium | patch (antes de revisar) | `RequiresRecentLogin` salió de `CodigosAuth.De`; `DeVerificacion` solo para correo |
| Acentos corruptos («?») en `ServicioNegocio.cs` y `PruebasArranque.cs` | low | patch | Verificado en el código |
| Doble toque: el segundo lote falla y se ve `Fallo` aunque ya esté reclamado | medium | patch | Rama `SinPermiso` ahora devuelve el estado propio |
| `Valido` con `$` admite `bar
` | low | patch | Cambiado a `\z` |
| `Contacto` con `Existe=false` y `Campos` null | low | patch | Devuelve éxito con null |
| Summaries de `ICuentas` movidos | low | patch | Corregidos |
| Sin pruebas: Google verificado, promover vía `Reclamar`, `AlmacenFirestore.LeerDelServidor`, `DeVerificacion` sin mapear | medium | patch | Añadidas |
| `propiedad` creada sin espejo (cliente modificado) deja huérfano tras borrar la cuenta | low | defer | Solo con cliente trucado; la app escribe ambos |
| Borrar el espejo sin borrar `propiedad` | false | reject | Solo se perjudica el propio dueño |
| Borrar cuenta con `Tipo` distinto de negocio omite locales | false | reject | Solo un negocio tiene locales (`Tipo == Negocio`) |
| `Reclamar` no llama a `Recargar` si el correo está sin verificar | low | defer | Lo hace la pantalla (8.1c) con «Ya lo he verificado» |
| `HashSet` de operaciones, `LanguageCode` global, `Enmascarar` vacío, `Cambiado` en `Recargar` | low | reject | Hilo único; `EnviarContrasena` ya fija el idioma; contactos validados al sembrar |

## Design Notes

El espejo `usuarios/<uid>/locales` existe porque `propiedad` no se puede listar (8.1a); lo necesitan el borrado de la cuenta y el panel de la 8.5. El orden de borrado importa: `propiedad` y `locales` se borran sin necesitar el perfil, pero van antes de `usuarios/<uid>` por simetría con favoritos y vigilados.

## Verification

**Commands:**
- `"$U" -batchmode -projectPath unity/PriceMap -runTests -testPlatform EditMode -testFilter "PruebasNegocio|PruebasReglaCorreo|PruebasCuentas|PruebasArranque" ...` -- expected: todo en verde (editor cerrado)
- `cd firebase/pruebas && npm test` (PowerShell) -- expected: todo en verde

### Resultado de implementación (02/12/2026)

- Dominio puro, servicio de reclamación/promoción, lectura de propiedad y escucha de locales;
  composición desde Arranque. Alta atómica de propiedad y espejo, promoción sin cambiar creado.
- Correo verificado, reenvío, cambio de correo previo a verificación y recarga de Auth con
  renovación forzada del token. El SDK Unity 14.1 expone `TokenAsync(true)` (equivalente
  a `GetTokenAsync(true)` del requisito). Adaptadores falsos actualizados.
- `IAlmacen.LeerDelServidor` usa `Source.Server`; una lectura de caché o pendiente se rechaza.
  Borrado espera locales y reclamaciones en curso, elimina propiedad/espejo antes del perfil
  y mantiene la restauración existente ante fallo de Auth.
- Reglas del espejo y pruebas de lote, permisos, campos, lectura y borrado. Sin pantallas.

**Verificación realizada:**
- Compilación con Roslyn de Unity y sus response files/referencias reales: Dominio, Aplicación,
  Firebase, Arranque y todo el ensamblado EditMode correctos. Solo un warning preexistente de
  `AndroidPlatformIconKind.Legacy` en PruebasIconoApp.
- 32 casos nuevos de dominio, servicio, borrado y correo ejecutados correctamente mediante
  harness .NET independiente que invoca las pruebas NUnit. No sustituye a la suite Unity.
- 448 pruebas de Firestore/sembrado aprobadas (incluidas las 57 de propiedad/espejo).
  `npm test` no puede lanzar Java por las restricciones de procesos; se arrancó el emulador
  1.22.0 directamente con Java 21, locale inglesa, puerto 8081, proyecto demo-pricemap,
  y se ejecutaron todos los archivos del script con `node --test --test-isolation=none
  --test-timeout=30000 <archivo>` y `FIRESTORE_EMULATOR_HOST=127.0.0.1:8081`.
- `git diff --check` correcto.

**Pendiente de aceptación:** ejecutar el filtro completo de Unity indicado arriba con un editor
  funcional. El intento normal falló al conectar con Unity Package Manager; con `-noUpm`
  quedó bloqueado por la conexión IPC de licencias (`com.unity.editor.headless` no encontrado).
  No se han publicado reglas ni enviado correos reales. La entrega de enlaces y la renovación
  del token frente a Firebase real requieren comprobación integrada.

### Correcciones de revisión (03/12/2026)

- Acentos reparados en UTF-8, incluidos los de estas notas; summaries de ICuentas recolocados.
- Doble toque propio devuelve la propiedad releída; validación con `\z`; contacto inexistente o sin campos devuelve null.
- Pruebas nuevas para estos casos, Google, promoción mediante Reclamar, lectura de servidor y error Auth desconocido.
- Sin arrancar Unity: compilados Dominio, Aplicación, Firebase, Arranque y todo EditMode; 41 casos aprobados en el harness independiente.
- El test de traducción del error de LeerDelServidor queda compilado para ejecutarlo en Unity: usa LogAssert y Debug.LogWarning del editor. No se ejecutó en el harness.
