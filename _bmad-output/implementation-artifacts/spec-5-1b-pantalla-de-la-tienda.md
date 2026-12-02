---
title: 'Historia 5.1, parte 2: pantalla de la tienda'
type: 'feature'
created: '2026-12-02'
status: 'done'
baseline_commit: 'f295a57184292fc828906f9a89da4662379b65c2'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-5-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La 5.1a ya compra y equipa cosméticos, pero el cliente no tiene dónde verlos ni gastar sus monedas (FR50).

**Approach:** Pantalla «Tienda» que se abre desde una fila del perfil y desde un botón secundario «Ir a la tienda» en la pantalla de recompensa: saldo arriba, cosméticos de posición y de ruta en tarjetas con vista previa dibujada, nombre, precio y su estado; comprar pide confirmación; todo sale de `ServicioProgreso`.

**Decisiones (usuario, 02/12):** «Ir a la tienda» cierra la recompensa y abre el perfil con la tienda encima (Atrás: tienda → perfil → mapa). El cierre solo de la recompensa a los 5 s se mantiene. Aspecto: maqueta **opción A** https://claude.ai/artifact/VPXAN2XwfYbNfLpSCTtb5S (barra con flecha, «Tienda» y pastilla de saldo con moneda; secciones «Tu posición» y «Línea de la ruta»; rejilla de tres tarjetas por fila con vista previa, nombre, precio con moneda o «Gratis»/«Tuya» y botón debajo; la equipada con borde de acento; con letra grande, menos columnas).

## Boundaries & Constraints

**Always:** Solo cliente con sesión: sin cuenta o con cuenta de negocio no hay fila ni botón. Estado de cada tarjeta de `ServicioProgreso.Estado(id)`: Equipado (desactivado), «Equipar» (secundario), «Comprar · 150» (principal), desactivado «Te faltan N» (TalkBack: «te faltan N monedas»). Comprar → hoja con vista previa, «¿Comprar Dorada por 150 monedas?», «Te quedarán N monedas.» (Comprar / Cancelar); equipar, sin confirmación. Se repinta con `ServicioProgreso.Cambiado` (otro dispositivo, rechazo). `CompraRechazada` → toast «No se ha podido comprar. Se te han devuelto las monedas.». «Ir a la tienda» es secundario, nunca más destacado que «Volver al mapa». TalkBack: cada tarjeta un botón con «Dorada, cosmético de posición, 150 monedas, te faltan 40 monedas» (+ desactivado); saldo leído «240 monedas». Escala de fuente del sistema hasta 200 %, zona segura, claro y oscuro, 48 dp de toque. Textos en `PrepararInterfaz.TextosEs` + `ClavesTexto`.

**Never:** Pintar los cosméticos en el mapa (5.2). Tocar la lógica de compra, las reglas o el catálogo de la 5.1a. Emojis o imágenes: vistas previas dibujadas (Painter2D/USS). Más de un botón principal por tarjeta.

## I/O & Edge-Case Matrix

| Escenario | Estado | Resultado |
|-----------|--------|-----------|
| Abrir con 120 | nada comprado | Saldo 120; clásicas «Equipado»; Discontinua «Comprar · 100»; Dorada de ruta «Te faltan 130 monedas» desactivado |
| Comprar | 120, Discontinua → Comprar en la hoja | Saldo 20 al momento; Discontinua «Equipar» |
| Cancelar | hoja abierta → Cancelar o Atrás | Hoja cerrada, nada escrito |
| Equipar | Discontinua comprada | Discontinua «Equipado», Clásica de ruta «Equipar» |
| Rechazo | servidor rechaza | Saldo y tarjeta vuelven; toast |
| Cambio fuera | otro dispositivo compra/equipa | Tarjetas y saldo se repintan |
| Sesión cerrada o negocio con la tienda abierta | — | La tienda se cierra |
| Atrás | hoja abierta / tienda | Cierra la hoja / vuelve al perfil |

</frozen-after-approval>

## Code Map

- `UI/PantallaAjustes.cs` + `UI/PantallaMapaAjustes.cs` -- patrón a copiar: `Pagina()` (barra con flecha `perfil__atras`, título, `ScrollView perfil__contenido`), `Controles()`, `DesplazarHasta`, `Repintar`, `PonerZonaSegura`, `Olvidar`; `CrearAjustes()` registra la fila con `entradasPerfil.Add(new EntradaPerfil(…))`; `AbrirAjustes()` mete la vista en `vistaPerfil.parent` y declara TalkBack (`enModal`, `grupo`, `Exclusivo`); `CerrarAjustes()` devuelve el foco a `vistaPerfil.FilaDe(clave)`. Enganches en `PantallaMapa.cs`: `Actualizar` l.1703, `Olvidar…` l.3576, `PonerEscala` l.3748, `Repintar` l.3772, `Ajustar…` l.3784, creación l.351, `Atras` l.3523 (Tienda justo antes de Ajustes), `CerrarPerfil` (`PantallaMapaPerfil.cs:165`).
- `UI/PantallaPerfil.cs:28-63` `EntradaPerfil` -- añadir `soloCliente` (no se ve con negocio); `GlifoBienvenida.Tienda` ya existe.
- `UI/PantallaPerfil.cs:235-255` -- hoja «¿Cerrar sesión?» (`perfil-hoja`, `cuenta__asa`, `perfil__pie`, `NuevoBoton`/`Enlace`): patrón de la hoja de confirmación.
- `UI/PantallaRecompensa.cs` -- `NuevoBoton("recompensa-volver", …, principal: true)` l.59 en `.recompensa__pie`; añadir el secundario y el evento `IrATienda`. `PantallaMapaPreguntas.cs:245-267` `MostrarRecompensa` (declara solo `Volver` en TalkBack l.262).
- Moneda: `.recompensa__moneda` (uss l.4120) y tokens `--color-reward*` (`Tokens.uss` l.18-20 / 282-284).
- Vistas previas: colores de posición `--color-posicion*` (`Tokens.uss` l.52-54), ruta `PaletaMapa.cs:19-20` (`#2F5BEA`/`#1E3FB0` claro, `#4C7DFF`/`#2F5BEA` oscuro); dorada `#E3B23C`, neón `#22D3EE` (maqueta del PRD).
- `UI/Toast.cs` vía `PonerToast` en `PantallaMapa`.
- `Arranque/CapturaPruebas.cs` -- rutina `Ajustes()` l.3480 como modelo; registrar en `grupos` l.327-337; monedas con `almacenCaptura.Poner("usuarios/<uid>", …)`.
- Pruebas en panel: `PruebasAjustes.cs:475-553` (`PruebasAjustesEnPanel`) como modelo.
- Textos: `ClavesTexto.cs` (+ `Todas`), `Editor/PrepararInterfaz.cs:29` `TextosEs`, luego `-executeMethod PriceMap.EditorTools.PrepararInterfaz.Asegurar`.

## Tasks & Acceptance

**Execution:**
- [x] `UI/PantallaTienda.cs` -- pantalla (saldo, dos secciones, tarjetas, hoja de confirmación, `Repintar`, TalkBack por tarjeta) + `VistaPreviaCosmetico` (Painter2D).
- [x] `UI/PantallaMapaTienda.cs` -- parcial: fila del perfil (`soloCliente`), abrir/cerrar, `Atras`, toast de rechazo, cierre al perder la sesión de cliente, enganches de escala/tema/zona.
- [x] `UI/PantallaPerfil.cs` -- `EntradaPerfil.soloCliente`.
- [x] `UI/PantallaRecompensa.cs` + `PantallaMapaPreguntas.cs` -- botón secundario «Ir a la tienda» bajo «Volver al mapa» (evento; cierra la recompensa, abre perfil y tienda) y su TalkBack; `CierreMs` igual.
- [x] `Assets/UI/PantallaMapa.uss` -- `.tienda__*`; `ClavesTexto.cs` + `PrepararInterfaz.cs` -- textos `tienda.*`.
- [x] `Tests/EditMode/PruebasTiendaEnPanel.cs` -- una prueba por fila de la matriz, 48 dp, 200 % y TalkBack.
- [x] `Arranque/CapturaPruebas.cs` -- rutina `Tienda`: `tienda`, `tienda-oscuro`, `tienda-comprar`, `tienda-200`.

**Acceptance Criteria:**
- Given un cliente en el perfil, when toca «Tienda», then se abre la tienda con su saldo y Atrás vuelve al perfil con el foco en la fila.
- Given la pantalla de recompensa de un cliente, when toca «Ir a la tienda», then ve la tienda.

## Verification

**Commands:**
- Unity por lotes: `-testFilter "PruebasTienda|PruebasRecompensa|PruebasCuentas|PruebasAportes|PruebasArranque|PruebasPerfil|PruebasAjustes|PruebasPreguntas|PruebasTextos"` -- expected: todo en verde.
- Build de PC y `PriceMap.exe -captura <carpeta> -solo Tienda` -- expected: capturas sin solapes, claro, oscuro y 200 %.

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
|---|------|----------|-----------|------|-----------|
| 1 | verification + blind + edge | El toast de rechazo queda detrás del perfil (rechazo tras volver al perfil, o cerrar la tienda con el toast a la vista) y nada prueba el orden | medium | patch | `AvisarCompraRechazada` solo lo sube con la tienda; `CerrarTienda` lo baja tras `hueco-explicacion` con el perfil (opaco) aún abierto. Sube con tienda o perfil y baja al cerrar el perfil; pruebas de orden. |
| 2 | verification | El 200 % solo se prueba llamando a `PonerEscala` a mano | medium | patch | Quitar `PonerEscala` de `AjustarTienda` no rompería nada; prueba por `PantallaMapa` con `EscalaFuente.Forzada`. |
| 3 | verification + blind | Sin caso «sesión sin tipo» para la fila | low | patch | `Tienda_Negocio_SinFila` solo con «negocio»; se añade el caso sin tipo. |
| 4 | verification | `Tienda_EntraUnaCuentaDeNegocio_SeCierra` pasa sin comprobar si el perfil se cerró | low | patch | `SeVeLaFila(null)` da false; se añade la comprobación del perfil. |
| 5 | blind | Sin prueba de que cada cosmético del catálogo tenga nombre | low | patch | `Nombre()` arma la clave en ejecución; un cosmético nuevo sin texto enseñaría la clave. Prueba sobre `CatalogoCosmeticos.Todos`. |
| 6 | blind | El comentario de la rutina `Tienda` no lista `tienda-recompensa` | low | patch | Corrección directa del comentario. |
| 7 | blind | «Ir a la tienda» desaparece a los 5 s | false | rechazado | Decisión del usuario (02/12): se mantiene el cierre solo. |
| 8 | blind | Equipar durante una compra pendiente que se rechaza | false | rechazado | Cubierto en la 5.1a (`Servicio_EquiparLoPendiente_YLaCompraSeRechaza_VuelveLaClasica`); la tienda se repinta con `Cambiado`. |
| 9 | blind | El toast no dice qué cosmético falló | low | rechazado | Se compra de uno en uno, con hoja de confirmación; poco probable. |
| 10 | blind | Reflexión sin mensaje claro en captura y prueba | low | rechazado | Solo herramientas de prueba; el siguiente error ya avisa. |
| 11 | blind | `--color-ruta` repite `PaletaMapa` sin prueba; una prueba compara el acento con la ruta | low | rechazado | Comentado en `Tokens.uss`; poco probable que cambie; pide pruebas nuevas. |
| 12 | blind | Pares de color nuevos sin prueba de contraste | maybe-false | rechazado | Son pares ya usados en otras pantallas (muted/surface-2, accent-ink/accent); las vistas previas no son texto. Sería low. |
| 13 | blind | Sin hueco entre los dos botones de la recompensa | false | rechazado | La captura `tienda-recompensa` muestra separación entre ellos. |
| 14 | blind | CLAUDE.md y memoria sin actualizar | false | rechazado | Se hace al cerrar la historia. |
| 15 | blind | `ToArray` repetido en `Actualizar` | low | rechazado | Seis tarjetas; despreciable. |
| 16 | blind | Cosmético desconocido sale «Equipado» | false | rechazado | Las tarjetas salen del catálogo: `Estado` nunca es null para ellas. |
| 17 | edge | `Confirmar` cierra la hoja aunque `Comprar` devuelva false | low | rechazado | Solo sin sesión de cliente o sin saldo, y en esos casos `Cambiado`/el cierre de la tienda ya actúan; raro. |
| 18 | edge | Recompensa encima de un perfil a medio cerrar sesión o borrar | low | rechazado | La recompensa sale tras una pregunta, con el mapa delante; muy poco probable. |
| 19 | edge | `Progreso` null al crear la pantalla: botón sin fila | false | rechazado | `Arranque` crea el progreso antes de la pantalla; `TiendaDisponible` también exige progreso. |
| 20 | edge | Cambio a otra cuenta cliente con la hoja abierta | false | rechazado | Cambiar de cuenta pasa por cerrar sesión (`Usuario` null), que cierra la tienda. |
| 21 | edge | Botón muerto si la cuenta deja de ser cliente con la recompensa abierta | low | rechazado | El tipo no cambia dentro de una sesión; raro. |
