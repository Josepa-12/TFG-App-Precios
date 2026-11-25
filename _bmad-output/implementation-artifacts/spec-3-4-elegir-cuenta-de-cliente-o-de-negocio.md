---
title: 'Historia 3.4, parte 1: el tipo de cuenta en el servidor y en el servicio'
type: 'feature'
created: '2026-11-25'
status: 'done'
baseline_commit: '23102db53d7797369076f873b149991097babea1'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-3-3b-entrar-con-correo.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Todas las cuentas son iguales; un negocio no debe aportar como cliente ni tener monedas (FR39).

**Approach:** Primer inicio de sesión (sin `usuarios/<uid>.tipo`): pantalla "¿Cómo vas a usar PriceMap?" con Cliente y Negocio. Tipo guardado en `usuarios/<uid>.tipo`, inmutable. `ServicioCuentas` expone `TipoCuenta`; la UI oculta lo que no toca. Reglas impiden cambiarlo; `esCliente()` preparada para las épicas 4 y 7.

**Decidido (usuario, 25/11/2026):** historia partida en dos. **Esta parte 1:** tipo, guardado, servicio y reglas, sin pantalla. **Parte 2 (3.4b, en `deferred-work`):** la pantalla con la maqueta A (pantalla completa) aprobada.

## Boundaries & Constraints

**Always:**
- **Dominio:** `TipoCuenta` (Cliente, Negocio).
- **Guardado:** `usuarios/<uid>` con `tipo`, `creado` (`ServerTimestamp`) y, si cliente, `monedas: 0`, `xp: 0`. Por campo (merge), nunca sobrescribir (AD-18).
- **Reglas:** crear `usuarios/<uid>` solo el propio uid, `tipo` en ['cliente','negocio']; `tipo` no modificable; un cliente no puede crear con `monedas`/`xp` ≠ 0. Funciones `esCliente()` y `esNegocio()` que leen el documento del usuario.
- **Negocio en la app:** sin botón €, sin tienda ni monedas en el perfil, sin preguntas de llegada — lo aplican las historias de esas piezas consultando `TipoCuenta`; aquí solo el estado y una prueba de que `ServicioCuentas.EsCliente` es falso.
- Documento ya con tipo (otro móvil): no se pregunta. Atrás en la elección cierra sesión y vuelve sin cuenta.
- Sin conexión en el primer inicio: escritura en la cola de Firestore; la app sigue con el tipo elegido.

**Never:** sin cambio de tipo, sin cuentas mixtas; ninguna pantalla nueva en esta parte.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Primer inicio | Sin documento | `Eligiendo` |
| Elegir cliente | `Elegir(Cliente)` | `tipo: cliente`, monedas 0, XP 0; `EsCliente` |
| Elegir negocio | `Elegir(Negocio)` | `tipo: negocio`, sin monedas; `EsCliente` falso |
| Segundo móvil | Documento con tipo | Sin `Eligiendo` |
| Atrás | En la elección | Cierra sesión; uso sin cuenta |
| Regla cambiar tipo | Update `tipo` | Denegado (emulador) |
| Regla monedas al crear | Crear con `monedas: 500` | Denegado |
| Regla otro uid | Crear `usuarios/B` siendo A | Denegado |

</frozen-after-approval>

## Code Map

- `unity/PriceMap/Assets/Scripts/Aplicacion/ICuentas.cs` -- puerto: falta `void Salir()`. `CuentasFirebase` ya llama a `acceso.Salir()` (l. 102); `CuentasFalsas.Poner(null)` (l. 64).
- `Aplicacion/ServicioCuentas.cs` -- dueño del tipo (AD-18). `Cerrar(entrado:true)` lanza hoy la acción pendiente al momento (l. 249-261); `AlCambiarSesion` (l. 241). Reutilizar `SesionCambiada`/`EntradaCambiada`; añadir un evento propio del tipo.
- `Aplicacion/IAlmacen.cs` -- `Escuchar`/`Escribir`, `Documento.DelMovil`, `HoraServidor.Ahora`. Basta este puerto: no hace falta `PerfilFirestore`.
- `Adaptadores/Firebase/AlmacenFirestore.cs` -- real, aún sin componer. `ServidorNulo`, `CuentasFalsas` -- PC, editor y captura.
- `Arranque/Arranque.cs` l. 61-63 y 142-145 -- composición; `Arranque/CapturaPruebas.cs` l. 51-63 -- cuentas de la captura (sus capturas de la cuenta, l. 2546-2590, deben seguir igual).
- `firebase/firestore.rules` -- una sola regla recursiva `usuarios/{uid}/{resto=**}` que también abre el documento: **sustituirla** (los `allow` se suman). `firebase/pruebas/reglas.test.js` -- el `beforeEach` crea `usuarios/A` sin `tipo`: darle tipo.

## Tasks & Acceptance

**Execution:**
- [x] `Scripts/Dominio/TipoCuenta.cs` -- enum y su texto de guardado (`cliente`/`negocio`) con lectura que rechaza lo desconocido -- el dominio no ve Firestore.
- [x] `ICuentas`, `CuentasFirebase`, `CuentasFalsas` -- `Salir()`.
- [x] `ServicioCuentas` (+ `IAlmacen`) -- con sesión escucha `usuarios/<uid>`: `Tipo` (null = no se sabe), `EsCliente`, `Eligiendo` (solo si una lectura que no es `DelMovil` no trae tipo), `Elegir(tipo)` (escribe por campo sin esperar a la confirmación y pone el tipo ya), `CancelarEleccion()` → `Salir`. Al cambiar de sesión, se deja de escuchar la anterior. La acción pendiente de `ExigirCuenta` espera a que haya tipo; cancelar la tira.
- [x] `Adaptadores/Firebase/AlmacenEnMemoria.cs`, `Arranque`, `CapturaPruebas` -- almacén de PC, editor y captura; el real con Firebase.
- [x] `firebase/firestore.rules` + `pruebas/reglas.test.js` -- documento y subcolecciones por separado; `esCliente()`/`esNegocio()`; filas de la matriz y las de abajo; `LEEME.md` al día.
- [x] `Tests/EditMode/PruebasCuentas.cs` -- matriz con cuentas y almacén falsos.

**Acceptance Criteria:**
- Dada la suite de reglas, cuando se ejecuta, entonces pasan las filas de reglas y se deniegan: crear sin `tipo`, crear como negocio con `monedas`, cambiar `monedas`/`xp`/`creado` al actualizar; las subcolecciones siguen como estaban.
- Dada una sesión cuyo documento solo está en el móvil sin tipo, cuando llega la lectura del servidor con tipo, entonces no se pasa por `Eligiendo`.
- Dada una acción que exige cuenta, cuando se entra por primera vez, entonces la acción sigue solo tras `Elegir`.
- Dada la suite EditMode, cuando se ejecuta, entonces pasan todas.

## Implementation Notes

- `TipoCuenta`+`TiposCuenta` (Dominio); `ICuentas.Salir`; `ServicioCuentas(…, IAlmacen almacen = null, Action<string> registrar = null)`: sin almacén se porta como antes (sin tipo ni pregunta). `TipoCambiado` avisa de `Tipo`/`Eligiendo`. En una sesión, el tipo sabido no cambia. Las pruebas, en `PruebasCuentasTipo.cs` (parcial de `PruebasCuentas`, como el correo).
- Reglas: `usuarios/{uid}` (leer y borrar el dueño; crear con `creacionValida`; actualizar sin tocar `tipo`/`creado`/`monedas`/`xp`) y `usuarios/{uid}/{coleccion}/{resto=**}` aparte. Un cliente puede crear sin `monedas`/`xp` (cuentan como 0). Un documento antiguo sin `tipo` no se puede completar (sería una actualización que cambia `tipo`): no hay ninguno fuera de las pruebas. `esCliente()`/`esNegocio()` aún sin usar ni probar (las usarán las épicas 4 y 7).
- Verificado tras la revisión (25/11/2026): reglas 42/42; EditMode 1846/1846; `CompilarApk`, `CompilarPcPruebas` y captura de PC (83 imágenes, las 22 de la cuenta) sin errores. Las reglas nuevas aún no están publicadas en la consola de Firebase.

## Spec Change Log

## Review Triage Log

| Capa | Hallazgo | Veredicto | Prueba | Destino |
|---|---|---|---|---|
| edge | Documento con tipo no válido o sin tipo: Elegir se deniega y pregunta siempre | low | Desde la app no se puede dar: crear exige tipo válido y quitarlo se deniega (probado); solo desde la consola | reject |
| edge | Escritura rechazada tras poner el tipo: la app y el servidor no coinciden | low | Solo con dos móviles de la misma cuenta eligiendo a la vez y uno sin conexión | reject |
| edge | Falla la escucha y la acción de ExigirCuenta se queda esperando | low | Real (`esperaTipo` no se limpia en `!r.Ok`); arreglo de una línea | patch |
| edge | Salir falla: sigue Eligiendo con sesión | low | El estado es coherente (se puede elegir); solo se pierde la acción | reject |
| edge | Elegir con un enum fuera de rango lanza | false | Falla a gritos con una entrada que el programa no produce | reject |
| edge | AlmacenEnMemoria no pasa byte/uint/decimal a long | low | Nadie los escribe | reject |
| blind | Reglas con lista de prohibidos en vez de permitidos | low | Hoy no hay más campos protegidos; la épica 5 los añadirá (LEEME lo dice) | reject |
| blind | Tipo no entendido: pregunta siempre | low | Igual que la primera de edge | reject |
| blind | Guardado fallido no se reconcilia | low | Igual que la segunda de edge | reject |
| blind | Lectura fallida sin salida | low | Igual que la tercera de edge | patch |
| blind | `esCliente()`/`esNegocio()` sin pruebas | low | Las prueba la 4.1, que es la primera que las usa | reject |
| blind | Faltan casos de reglas (cliente sin monedas, borrar y volver a crear) | low | Ciertos y baratos; los ajenos ya los cubre `todoDenegado` y «"0"» se deniega por tipo | patch |
| blind | Salir de Firebase se traga la excepción sin prueba | low | Va con la pantalla de la 3.4b, que es quien llama a CancelarEleccion | defer |
| blind | ServicioCuentas no se libera | low | Vive lo que la app; ya era así con `Cambiado` | reject |
| blind | AlmacenEnMemoria distinto de Firestore (listas, DelMovil, reglas) | low | Documentado; las ramas de copia y fallo se prueban con `AlmacenGuion` | reject |
| blind | Documento borrado en otra parte: el tipo sigue | low | Borrar es de la 3.5, que cierra la sesión | reject |
| blind | CLAUDE.md y memoria sin actualizar | low | Archivos de contexto: se ponen al día al cerrar | defer |
| gap | La rama con Firebase de CrearCuentas no comprueba el almacén | medium | Quitar `new AlmacenFirestore` no rompe ninguna prueba | patch |
| gap | Salir de Firebase cuando falla, sin prueba | low | Disposición del revisor; con la 3.4b | defer |
| gap | Acción en cola con la lectura fallida, sin definir | low | Igual que la tercera de edge | patch |
| gap | Eligiendo sin pantalla hasta la 3.4b | low | Aceptado al partir la historia; no hay ninguna llamada a ExigirCuenta en la app | reject |

## Design Notes

- **Reglas, decididas aquí:** al actualizar no cambian `tipo`, `creado`, `monedas` ni `xp` (la épica 5 abrirá el incremento); un negocio nunca lleva `monedas`/`xp`; `creado == request.time`. Borrar el propio documento sigue permitido (la 3.5 lo necesita para el RGPD); queda el resquicio de borrarlo y crearlo con otro tipo perdiéndolo todo: anotarlo en `LEEME.md`.
- Sin poder leer el documento (sin conexión y sin copia, o fallo): ni tipo ni `Eligiendo`; `Escuchar` reintenta al volver la conexión, y la siguiente sesión empieza de nuevo.
- Un `tipo` que no se entiende cuenta como sin tipo (y se registra solo el código, nunca el uid).

## Verification

**Commands:**
- `cd firebase/pruebas && npm test` (PowerShell) -- todas pasan.
- Pruebas EditMode por lotes -- todas pasan; `CompilarApk` y `CompilarPcPruebas` sin errores; las capturas de la cuenta siguen bien.
