---
title: 'Historia 3.6, parte 1: favoritos de lugares'
type: 'feature'
created: '2026-11-26'
status: 'done'
baseline_commit: '1a1605d294a6c4e63649b453adee1afc49bcec5e'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-3-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** No se pueden guardar lugares favoritos ni encontrarlos después (FR10, FR17).

**Approach:** Corazón en la ficha de un lugar que guarda `usuarios/<uid>/favoritos/<lugarId>` en Firestore, y sección «Favoritos» en la hoja del buscador. **Decidido (usuario, 26/11/2026):** 3.6 partida en tres (parte 2: puntos libres con nombre; parte 3: ajustes en la nube, ambas en `deferred-work`); maqueta https://claude.ai/artifact/4mGqfjUZD4B8zsRa85xNWj, **opción B**: corazón redondo en la cabecera de la ficha, junto a la X; en el buscador, los **3 más cercanos** (sin posición, el último guardado primero) y «Ver todos (N)».

## Boundaries & Constraints

**Always:**
- Documento `{tipo: 'lugar', lugarId, creado: HoraServidor}`, id = id del lugar. Corazón vacío/lleno según exista; mismo estado en todas las fichas abiertas del lugar.
- **Sin cuenta:** el corazón llama a `ExigirCuenta`; al entrar se **guarda** (si ya estaba guardado en esa cuenta, se queda guardado; nunca se quita).
- **Quitar:** tocar el corazón lleno, sin confirmación; toast «Quitado de favoritos» con «Deshacer» durante 3 s, que vuelve a guardarlo (con su `creado` original).
- **Buscador:** sección «Favoritos» antes de las categorías (icono de la categoría, nombre, distancia con `FormatoDistancia`); «Ver todos (N)» solo si hay más de 3 y despliega la lista entera en la misma hoja («Ver menos» la vuelve a plegar). Tocar una fila abre la ficha del lugar, como un marcador. Sin favoritos o sin cuenta, la sección no sale; mientras se escribe, se oculta como las categorías.
- Un favorito cuyo lugar ya no está en los datos no se muestra (no se borra).
- **Sin conexión:** guardar y quitar se ven al momento (caché de Firestore) y se suben después.
- **Borrar la cuenta (3.5)** borra también sus favoritos; **cerrar sesión** vacía la lista.
- **Reglas:** `usuarios/{uid}/favoritos/{id}`: solo el dueño; con `tipo == 'lugar'`: exactamente `tipo`, `lugarId` (== id del documento) y `creado`. La regla recursiva de subcolecciones deja de cubrir `favoritos`.
- TalkBack: «Guardar en favoritos, botón» / «Quitar de favoritos, botón, seleccionado»; «Deshacer» con nombre y rol; filas «Clínica Areas, 450 m». 48 dp, 200 % sin cortes, claro y oscuro, textos `es-ES`.

**Never:** puntos libres (parte 2), ajustes en la nube (parte 3), carpetas, compartir favoritos, corazón en los marcadores del mapa.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Guardar | Corazón en Clínica Areas con cuenta | `favoritos/clinica-areas`; corazón lleno; sale en el buscador | Fallo de escritura: corazón vuelve a vacío y toast de error |
| Sin cuenta | Corazón sin sesión | Hoja de cuenta; al entrar, guardado | «Ahora no»: nada guardado |
| Quitar y deshacer | Corazón lleno → «Deshacer» | Se borra; toast 3 s; Deshacer lo vuelve a crear | — |
| Orden | 5 favoritos, con posición | Los 3 más cercanos y «Ver todos (5)» | Sin posición: últimos guardados |
| Otro móvil | Misma cuenta | Favoritos recuperados | — |
| Sin conexión | Guardar | Visible ya; se sube al reconectar | — |
| Regla | Campo extra, `lugarId` distinto o ajeno | Denegado (emulador) | — |

</frozen-after-approval>

## Code Map

- `Aplicacion/IAlmacen.cs` -- solo documentos (`Leer/Escribir/Escuchar/Borrar`); añadir `EscucharColeccion(ruta, Action<Resultado<IReadOnlyList<DocumentoConId>>>)`. `Escribir` ya mezcla y crea.
- `Adaptadores/Firebase/IAccesoFirestore.cs`, `AccesoFirestore.cs` (:24 `SetAsync MergeAll`, :33 `MetadataChanges.Include`), `AlmacenFirestore.cs` (`EsDeDocumento` :104 exige par: añadir el caso impar para colecciones), `AlmacenEnMemoria.cs` (`Poner`, `Escrituras`, `Borrados`; añadir escucha de colección).
- `Aplicacion/ServicioCuentas.cs` -- `ExigirCuenta(Action)` (:197, aún sin usar en la UI), `RutaUsuario` (:89), `DocumentosDe(uid)` (:437: añadir los favoritos conocidos), evento al cerrar sesión.
- Nuevos: `Dominio/Favorito.cs`, `Dominio/ReglaFavoritos.cs` (orden y los 3 primeros, pura), `Aplicacion/ServicioFavoritos.cs` (`Favoritos`, `Cambiados`, `Es(id)`, `Guardar`, `Quitar`, `Deshacer`), `UI/SeccionFavoritos.cs`.
- `UI/FichaLugar.cs` -- cabecera :92-118 (título y `BotonCerrar`): corazón antes de la X solo con `Lugar` (no en `ficha--punto`). `BotonRedondo` admite iconos nuevos (añadir `Corazon`/`CorazonLleno`).
- `UI/HojaBuscador.cs` -- `Panel` (:247); sección antes de `FilaChips` (:257); `MostrandoCategorias` (:143) para ocultarla al escribir.
- `UI/Toast.cs` -- hoy solo `Label` con `pickingMode = Ignore` (:25): añadir acción opcional (botón que sí recibe toques) sin cambiar `Mostrar(texto)`.
- `UI/PantallaMapa.cs` -- composición de la ficha (:308) y `MostrarToast` (:2459); `Arranque/Arranque.cs` -- crear `ServicioFavoritos` con `IAlmacen` y cuentas.
- `firebase/firestore.rules` (:53-55 regla recursiva) y `firebase/pruebas/reglas.test.js` (`SUBCOLECCIONES` :22, bucle :199-216).
- `Arranque/CapturaPruebas.cs` -- grupo `Favoritos`.

## Tasks & Acceptance

**Execution:**
- [x] `IAlmacen` + Firestore + memoria -- escuchar una colección -- los favoritos son documentos sueltos.
- [x] `Favorito`, `ReglaFavoritos`, `ServicioFavoritos` -- guardar, quitar, deshacer, sin cuenta, cerrar sesión, borrar cuenta.
- [x] `FichaLugar`, `BotonRedondo`, `Toast` -- corazón en la cabecera y toast con «Deshacer».
- [x] `SeccionFavoritos` en `HojaBuscador` -- 3 y «Ver todos», tocar abre la ficha.
- [x] Reglas y pruebas del emulador; `PruebasFavoritos.cs` (matriz con `AlmacenEnMemoria` y `CuentasFalsas`, panel del móvil, TalkBack); textos `es-ES`; capturas `favoritos(-oscuro)`, `favoritos-buscador(-oscuro)`, `favoritos-quitado`, `favoritos-200`.

**Acceptance Criteria:**
- Dada la app cerrada y abierta otra vez con la misma cuenta, cuando se abre el buscador, entonces salen los mismos favoritos.
- Dadas las pruebas de la épica 3 y las reglas, cuando se ejecutan, entonces pasan todas.

## Implementation Notes

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | La escucha falla al arrancar (servidor `Iniciando`) y no se reintenta | false | `CuentasFirebase.EscucharSiListo` solo lee la sesión con el servidor `Listo`: sin él no hay `Usuario` ni escucha | rechazado |
| 2 | Tras un fallo de la escucha, la lista no vuelve y `BorrarCuenta` falla toda la sesión | low | Solo con un error de permisos; se arregla saliendo y entrando; arreglo con reintentos | rechazado |
| 3 | Borrar la cuenta deja favoritos que no pasan el filtro de forma | low | `DocumentosDe` recibe solo los válidos; las reglas ya no dejan crear otros, pero la caché o versiones viejas sí; arreglo directo (guardar todos los ids) | patch |
| 4 | Favorito pendiente invisible por la hora del servidor nula | false | `AccesoFirestore.Leido` usa `ServerTimestampBehavior.Estimate` | rechazado |
| 5 | `MetadataChanges.Include` en la colección da fotos de más que rehacen lista y TalkBack | low | No hace falta el estado de caché por documento; cambio de una palabra | patch |
| 6 | La lista se rehace con cada lectura del GPS (filas y `Reconstruir` de TalkBack cada segundo) | medium | `MoverFavoritos` pinta si cambia la posición; `Pintar` dispara `Cambiados` → `DeclararFavoritos` → `Reconstruir` | patch |
| 7 | `Dispose` no suelta `cuentas.Favoritos` | low | `BorrarCuenta` esperaría la lectura de un servicio muerto; una línea | patch |
| 8 | Dos `Guardar` antes de la primera lectura: se pierde uno | low | Hace falta tocar dos corazones mientras se entra; no ocurre en la práctica | rechazado |
| 9 | Error de la escucha y de escritura con el mismo toast | low | Solo con errores de permisos; texto genérico válido | rechazado |
| 10 | Deshacer de 3 s corto con TalkBack | false | El spec fija 3 s; el corazón sigue siendo la otra vía | rechazado |
| 11 | `QuitadoFavoritos` sin `?.` en `accesibilidad` | false | `accesibilidad` se crea en `PantallaMapa.cs:245`, antes que los favoritos | rechazado |
| 12 | Filas de favoritos sin `EscalaFuente` (al 200 % salen al 100 %) | medium | `Pintar` hace `Olvidar` y nunca `Aplicar`; `Resultados` lo hace con `GeometryChangedEvent` | patch |
| 13 | Comentarios XML movidos (`Documento` en `IAlmacen`, `Ajustes` en la captura) | low | El resumen de `Documento` queda sobre `DocumentoConId` y el de `Ajustes` sobre `Favoritos` | patch |
| 14 | Corazón con la clase `ficha__cerrar`, sin hueco con la X | low | Cabecera en fila sin margen entre los dos botones | patch |
| 15 | Reglas: sin `esCliente()`, `creado` libre, sin límite de `lugarId` | false | El spec pide solo el dueño; `creado` libre es necesario para deshacer | rechazado |
| 16 | Datos de prueba de `ajustes` con forma de favorito | low | Estético | rechazado |
| 17 | Faltan pruebas de errores (varias) | — | Cubiertas por 21–24 | — |
| 18 | `Capturar` reescrito (render a textura, `runInBackground`) sin comprobar nulos ni `finally` | low | Siempre hay cámara y panel; mejora la captura sin foco | rechazado |
| 19 | CLAUDE.md y memoria del TFG sin actualizar | — | Se hace al cerrar (paso 5) | rechazado |
| 20 | Limpiezas: «3» en dos sitios, curvas del corazón, línea en blanco en `PrepararInterfaz`, ids de Localization | low | Solo la línea en blanco es directa; el corazón se mira en la captura | patch (línea en blanco) |
| 21 | Ninguna prueba comprueba que `Arranque` crea el servicio | gap | Todas las pruebas lo crean ellas | patch |
| 22 | Sin prueba de `BorrarCuenta` con la lectura de favoritos fallida | gap | Sin prueba de `EsperarLectura` | patch |
| 23 | `AlmacenFirestore.EscucharColeccion` sin pruebas de servidor no listo ni de error | gap | Solo ruta no válida, éxito y `Dispose` | patch |
| 24 | Sin prueba del filtro de forma ni de que la sección sale (`Flex`) | gap | Solo se comprueba `None` al escribir | patch |
| 25 | Orden por distancia en la pantalla real sin probar | gap | La regla sí está probada | defer |
| 26 | `Expandida` sigue a true si la lista baja a 3 o menos | low | Al volver a crecer sale desplegada sin pedirlo; una línea | patch |
| 27 | Undo usado antes de que la escucha vea el borrado | false | La foto local llega en el fotograma siguiente; el toast no se toca tan rápido | rechazado |
| 28 | `Quitar(null)` / `Deshacer(null)` | false | `FichaLugar` comprueba `Lugar`; nadie más llama | rechazado |
| 29 | Toast de error falso al salir o borrar | maybe-false | Habría que ver si llega PERMISSION_DENIED antes de `SesionCambiada`; la escucha ya parada lo ignora; a lo sumo low | rechazado |
| 30 | Corazón en TalkBack sin buscador | false | Sin buscador solo en pruebas | rechazado |
| 31 | La captura falla si no está «clinica-areas» | false | Los datos lo traen | rechazado |
| 32 | (captura) `favoritos-buscador` con la hoja plegada | medium | `ExpandirBuscador` no hace nada con la hoja cerrada; ahora `AbrirBuscadorConLector` y comprobación de que la sección se ve | patch |
| 33 | (captura) Toast con acción en dos pastillas, corazón sin rojo | medium | Distinto de la maqueta B: una pastilla con «Deshacer» a la derecha en acento; corazón `--color-danger` | patch |
| 34 | (captura) Filas sin icono, distancia pegada al nombre, «Ver todos» abajo, sin aire con los chips | medium | Distinto de la maqueta: círculo de 32 dp con el color de la categoría, distancia a la derecha, «Ver todos» en la fila del título | patch |

## Verification

**Commands:**
- Solo épica 3: `-testFilter "PruebasCuentas|PruebasTipoCuenta|PruebasBienvenida|PruebasFirebase|PruebasArranque|PruebasPerfil|PruebasAjustes|PruebasFavoritos"`; nada de suite entera ni APK.
- `cd firebase/pruebas && npm ci && npm test` (en PowerShell; puerto 8080 libre).
- `CompilarPcPruebas` y captura `-solo Favoritos`; sin errores ni cortes.
