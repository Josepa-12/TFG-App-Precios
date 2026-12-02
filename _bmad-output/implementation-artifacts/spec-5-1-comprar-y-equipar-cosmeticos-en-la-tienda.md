---
title: 'Historia 5.1, parte 1: comprar y equipar cosméticos (lógica y reglas)'
type: 'feature'
created: '2026-12-02'
status: 'done'
baseline_commit: 'a7757821be318fd0efe349e3f4666e4f52e02242'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-5-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Las monedas que se ganan aportando (4.11) no sirven para nada (FR50).

**Approach:** Catálogo fijo de cosméticos en el Dominio; `ServicioProgreso` lee lo comprado y lo equipado, compra (resta el precio y añade el cosmético en una sola escritura) y equipa; las reglas de Firestore solo dejan gastar el precio exacto, una vez, sin quedar en negativo, y equipar lo que es tuyo. Sin pantalla: la tienda y «Ir a la tienda» son la 5.1b.

## Boundaries & Constraints

**Decisiones (02/12, usuario):** 1) la 5.1 se parte en lógica y reglas (5.1a, esta) y pantalla (5.1b, en `deferred-work`).

**Always:**
- **Catálogo** (Dominio, precios en `ParametrosNegocio`): posición → `posicion/clasica` (gratis), `posicion/dorada` 150, `posicion/neon` 200; ruta → `ruta/clasica` (gratis), `ruta/discontinua` 100, `ruta/dorada` 250. Las clásicas son de todos y van equipadas por defecto.
- **Estado de cada cosmético** (regla pura): Equipado; Equipar (tuyo o gratis, no equipado); Comprar (alcanza); Faltan N monedas (no alcanza).
- **Comprar:** una escritura de `usuarios/<uid>` con `monedas` −precio (incremento) y `compras.<id>` = hora del servidor. Saldo y estado cambian al instante en local; si el servidor la rechaza, se deshace y salta un evento de rechazo (el toast es de la 5.1b). Comprar algo ya tuyo, gratis o sin saldo no escribe nada.
- **Equipar:** `equipados.posicion` / `equipados.ruta` = id; al instante en local, deshecho si se rechaza.
- **Eventos** `Comprado(id)` (para la 6.2) y `CompraRechazada(id)`; `Cambiado` también al cambiar compras o equipados.
- **Reglas** (`firebase/firestore.rules`): restar monedas solo con una compra válida (cliente; solo cambian `monedas` y una clave nueva de `compras`; esa clave está en el catálogo, que se repite en las reglas; la resta es su precio exacto; saldo final ≥ 0; sin XP). `compras` no se toca de otra forma; `equipados` solo con claves `posicion`/`ruta` y un id de su tipo que sea clásico o esté en `compras`. Lo demás de `usuarios/<uid>` no cambia.
- **Negocio o sin sesión:** no compra ni equipa (servicio y reglas).

**Never:** pantalla, textos ni toast (5.1b); dibujar los cosméticos en el mapa (5.2); dinero real; publicar las reglas en la consola.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Abrir | 120 monedas, nada comprado | Clásicas Equipado; discontinua Comprar; dorada de ruta Faltan 130 | N/A |
| Comprar | Discontinua con 120 | Saldo 20 al instante; Equipar; `Comprado` | N/A |
| Equipar | Discontinua comprada | Equipado; `ruta/clasica` pasa a Equipar | N/A |
| Sin saldo | Neón con 50 | Faltan 150; `Comprar` no escribe | N/A |
| Rechazo | El servidor deniega la compra | Saldo y estado vuelven; `CompraRechazada` | N/A |
| Ya comprado | Comprar dos veces | La segunda no escribe | N/A |
| Regla precio falso | −1 por la dorada | Denegado (emulador) | N/A |
| Regla doble compra | Clave ya presente en `compras` | Denegado | N/A |
| Regla negativo | Dorada 150 con 100 | Denegado | N/A |
| Regla equipar ajeno | Neón sin comprar | Denegado | N/A |
| Regla negocio | Compra de un negocio | Denegado | N/A |

</frozen-after-approval>

## Code Map

- `Scripts/Aplicacion/ServicioProgreso.cs` `Seguir` l.39-54, `AlCambiar` l.56-72 (ignora `PorEnviar` tras ver el servidor; leer también `compras` y `equipados`), `Numero` l.81. Añadir `Compras`, `Equipados`, `Estado(id)`, `Comprar(id)`, `Equipar(id)` y los eventos. Hoy no escribe nada: recibe ya `IAlmacen` en el constructor.
- `Scripts/Aplicacion/IAlmacen.cs` `Escribir` (merge, también en mapas) l.34, `Incremento` l.104 (negativos válidos), `HoraServidor` l.94. No hace falta lote ni ArrayUnion: `compras` es un mapa id → fecha.
- `Adaptadores/Firebase/AlmacenEnMemoria.cs` `Juntar` l.195 / `Sumar` l.216: comprobar que una clave de mapa con «/» se junta bien (y en Firestore real: escribir el mapa anidado, no una ruta de campo con «/»).
- Nuevos en Dominio: `Cosmetico` (id, tipo posición/ruta, precio, gratis), `CatalogoCosmeticos` (`Todos`, `De(id)`, `Clasica(tipo)`), `ReglaTienda.Estado(cosmetico, monedas, compras, equipados)` → `EstadoCosmetico` (+ monedas que faltan). Precios en `ParametrosNegocio` (`Precio*`).
- `firebase/firestore.rules` l.54-87 (`usuarios/{uid}` update; `recompensaValida` l.69 sigue igual; `creacionValida` l.30 no debe admitir `compras`/`equipados`). Pruebas nuevas `firebase/pruebas/tienda.test.js` con el patrón de `recompensas.test.js` (`de(uid)`, `increment`, `saldo()`).
- Pruebas EditMode nuevas `Tests/EditMode/PruebasTienda.cs` (regla, catálogo y servicio con `AlmacenEnMemoria`, incluido el rechazo con `ResponderEscritura` o equivalente); no romper `PruebasRecompensa`/`PruebasCuentas`.

## Tasks & Acceptance

**Execution:**
- [x] Dominio: `Cosmetico`, `CatalogoCosmeticos`, `ReglaTienda`, precios en `ParametrosNegocio`.
- [x] `ServicioProgreso`: compras, equipados, comprar, equipar, eventos y vuelta atrás si se rechaza.
- [x] Reglas y `tienda.test.js` (una por fila «Regla» de la matriz).
- [x] `PruebasTienda` (una por fila de la matriz).

**Acceptance Criteria:**
- Dadas la suite filtrada y la de reglas, cuando se ejecutan, entonces cada fila de la matriz pasa y nada de recompensas, aportes, ajustes ni cuentas se rompe.

## Design Notes

`compras` como mapa (id → fecha) en vez de lista: el merge de `Escribir` basta, no hace falta ArrayUnion, y las reglas ven la clave nueva con `diff().affectedKeys()`. El saldo optimista vive solo en el servicio: si llega una foto `PorEnviar` se sigue ignorando, como hoy.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasTienda|PruebasRecompensa|PruebasCuentas|PruebasAportes|PruebasArranque"` -- expected: todo en verde.
- `cd firebase/pruebas && npm test` (PowerShell, puerto 8080 libre) -- expected: todo en verde.

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
|---|------|----------|-----------|------|-----------|
| 1 | verification-gap | Sin prueba de dos equipos seguidos del mismo tipo (la respuesta vieja no debe pisar) | medium | patch | Ninguna prueba deja dos `Equipar` pendientes; añadida `Servicio_DosEquiposSeguidos_LaRespuestaViejaNoPisa`. |
| 2 | blind | La prueba de sincronía del catálogo no mira `equipadosValidos` | medium | patch | Un cosmético nuevo en C# y `compraValida` pero no en `equipadosValidos` se compraría y no se podría equipar; la prueba ahora comprueba la clásica y la lista de cada tipo. |
| 3 | blind + edge | `Substring` con `fin == -1` si falta `compraDe` | low | patch | Junto al 2 (misma prueba): `Assert.Greater(fin, inicio)`. |
| 4 | blind | `firebase/LEEME.md` dice que `monedas`/`xp` no cambian y no habla de `compras`/`equipados` | low | patch | LEEME l.8 desfasado; añadido el punto de la tienda y las compras en el resquicio. |
| 5 | blind | `esCliente()` sobra en `compraValida`/`equipadosValidos` (lectura más por compra) | low | patch | En `usuarios/<uid>` con `esDueno`, `resource.data.tipo` ya es el tipo de quien pide; quitado. |
| 6 | blind | Sin prueba de equipar una compra pendiente que luego se rechaza | low | patch | `Publicar` ya vuelve a la clásica; añadida `Servicio_EquiparLoPendiente_YLaCompraSeRechaza_VuelveLaClasica`. |
| 7 | edge | Excepción de un suscriptor en `async void Esperar` | low | rechazado | El contexto de Unity solo registra la excepción; poco probable y pide guardas nuevas. |
| 8 | edge + blind | Tras fallar la escucha y volver a escuchar al mismo uid, `Vaciar` tira lo pendiente; y con la escucha caída se sigue comprando | low | rechazado | Fallo de escucha raro (p. ej. cuenta borrada); las reglas siguen mandando; el arreglo añade ramas. |
| 9 | edge | `ResponderEscritura` que devuelve null o lanza | low | rechazado | Solo pruebas; nadie lo usa así. |
| 10 | edge | `Clasica`/`Clave` caen en «ruta» con un tipo nuevo | low | rechazado | Hipotético; hoy hay dos tipos. |
| 11 | edge | Precio negativo pasa a gratis | false | rechazado | Los precios son constantes de `ParametrosNegocio`; nadie construye `Cosmetico` con negativos. |
| 12 | blind | Compra sin conexión perdida al reiniciar → rechazo falso | false | rechazado | Firestore fusiona lo pendiente en la vista local (`HasPendingWrites` → se muestra mientras no hay foto del servidor) y una foto sin pendientes ya trae la escritura confirmada. |
| 13 | blind | `AlmacenEnMemoria` no imita la foto local inmediata | low | rechazado | Las pruebas lo cubren con `PonerPendiente`; cambiarlo afecta a todas las pruebas. |
| 14 | blind | Sin estado público «por confirmar» para la pantalla | false | rechazado | Es cosa de la 5.1b; el intent no lo pide aquí. |
| 15 | blind | `ICollection` en vez de `IReadOnlyCollection` (copias con `ToArray`) | low | rechazado | Seis elementos; despreciable. |
| 16 | blind | `.meta` sin seguimiento; papeleo (memoria, CLAUDE.md) | false | rechazado | No es un defecto del código: entran en el commit y en el cierre. |
