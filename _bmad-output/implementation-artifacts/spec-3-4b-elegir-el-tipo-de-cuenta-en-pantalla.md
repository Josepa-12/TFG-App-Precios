---
title: 'Historia 3.4, parte 2: la pantalla para elegir cliente o negocio'
type: 'feature'
created: '2026-11-25'
status: 'done'
baseline_commit: '91ed4a2a0b8ed7513e1943c6cfdb317a46cafdbc'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-3-4-elegir-cuenta-de-cliente-o-de-negocio.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Desde la parte 1, una cuenta sin tipo queda en `ServicioCuentas.Eligiendo` y nada en pantalla le deja elegir (FR39).

**Approach:** Pantalla "¿Cómo vas a usar PriceMap?" con la **maqueta A aprobada** (usuario, 25/11/2026: https://claude.ai/artifact/PkbRkWH2ihwzJeaY8gCUWJ): pantalla completa como «Crea tu cuenta», sobre `Eligiendo`/`Elegir`/`CancelarEleccion`.

## Boundaries & Constraints

**Always:**
- **Maqueta A:** logo, título «¿Cómo vas a usar PriceMap?», «Elige el tipo de cuenta.», dos tarjetas en columna con icono, nombre, frase y círculo de selección («Cliente» — «Descubre precios y gana monedas aportando.»; «Negocio» — «Gestiona los precios de tu local.»), abajo el aviso «No podrás cambiarlo después.» con icono de información y «Continuar», activo solo con una tarjeta marcada. Colores y medidas de tokens, claro y oscuro.
- Sale cuando `Eligiendo` y no está delante la bienvenida ni la entrada en la cuenta (si no, en cuanto se cierren). Se quita cuando deja de serlo.
- Atrás de Android → `CancelarEleccion` (cierra sesión y vuelve sin cuenta). No hay otra forma de saltarla.
- **TalkBack:** modal exclusiva; foco al título al abrir; las tarjetas son opciones con estado seleccionado; «Continuar» dice que no está activo hasta elegir. Zonas ≥ 48 dp, 200 % sin cortes (la página se desplaza), «reducir animaciones» respetado.
- Textos en `es-ES` localizables.

**Never:** elegir sin «Continuar»; cambiar el tipo después; tocar las reglas o el servicio salvo lo imprescindible para la pantalla.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Cuenta nueva | Entra y el servidor no trae tipo | Sale la pantalla, nada marcado, «Continuar» inactivo |
| Elegir | Toca Cliente, luego Negocio, luego Continuar | Una sola marca a la vez; `Elegir(Negocio)`; se quita |
| Continuar sin marca | Toca Continuar | No pasa nada |
| Atrás | En la pantalla | `CancelarEleccion`; sin sesión; avatar sin letra |
| Bienvenida delante | `Eligiendo` con la bienvenida abierta | Sale al cerrarse la bienvenida |
| Con tipo | Segundo móvil | No sale |

</frozen-after-approval>

## Code Map

- `Scripts/Aplicacion/ServicioCuentas.cs` -- `Eligiendo`, `Elegir(TipoCuenta)`, `CancelarEleccion()`, evento `TipoCambiado` (parte 1). No cambiarlo.
- `Scripts/UI/HojaCuenta.cs` -- molde: modo `Completa` (l. 58-130: velo, `Pagina` ScrollView, logo `bienvenida__logo`/`__pin`, título `t-display`, pie con botones), `Controles()` → `PantallaBienvenida.ControlLector`, `PonerZonaSegura`, `EscalaFuente.Aplicar`. Reutilizar `PantallaBienvenida.Nuevo/NuevoBoton/Ver` y los estilos `cuenta__*` de `UI/PantallaMapa.uss` (l. ~2620).
- `Scripts/UI/IconoBienvenida.cs` -- `GlifoBienvenida` con Painter2D: añadir los glifos de bolsa (cliente), tienda (negocio) e información, como en la maqueta.
- `Scripts/UI/PantallaMapa.cs` -- cuenta: `CrearCuenta` l. 441, `AbrirCuenta`/`CerrarCuenta` l. 474-555 (velo, `hueco-cuenta`, `accesibilidad.Exclusivo`, `ModalNuevo`, foco de vuelta), `ModalUbicacionAbierta` l. 678, `Atras()` l. 3377, cierre de la bienvenida l. 415-424, `AlEntrar` (toast «Hola…»), `AjustarCuenta`, `OlvidarCuenta`.
- `Scripts/UI/AccesibilidadPantalla.cs` l. 114-123 -- `Boton(..., valor, visible, seleccionado, enModal, grupo, alEnfocar)`: `seleccionado` da el estado Selected.
- `Scripts/UI/ClavesTexto.cs` (constantes + `Todas`), `Localizacion/Textos_es-ES.asset` y `Textos Shared Data.asset` -- textos nuevos.
- `Scripts/Arranque/CapturaPruebas.cs` -- `Cuenta()` l. 2552 (cuentas falsas `cuentasCaptura`, `Capturar`, comprobación de cortes y 48 dp): añadir las capturas.

## Tasks & Acceptance

**Execution:**
- [x] `Scripts/UI/PantallaTipoCuenta.cs` (+ estilos en `PantallaMapa.uss`, glifos) -- la pantalla de la maqueta A; la marca vive en la vista; `Continuar` llama a `Elegir`.
- [x] `Scripts/UI/PantallaMapa.cs` -- abrirla y quitarla con `TipoCambiado` respetando bienvenida y entrada; atrás → `CancelarEleccion`; en `ModalUbicacionAbierta`; TalkBack exclusivo; foco de vuelta al cerrar.
- [x] Textos `es-ES` y `ClavesTexto`.
- [x] `Tests/EditMode/` (`PruebasCuentasTipo.cs` o una nueva `PruebasTipoCuenta.cs`) -- la matriz con un panel del tamaño del móvil y eventos repartidos por Unity (como `PruebasGestosEnPanel`), TalkBack y 200 %.
- [x] `CapturaPruebas` -- `tipo-cuenta`, `tipo-cuenta-marcada` (con «Negocio») y sus `-oscuro`, `tipo-cuenta-200`; sin cortes y 48 dp.

**Acceptance Criteria:**
- Dada la entrada con Google o correo de una cuenta nueva, cuando el servidor dice que no hay tipo, entonces la pantalla sale encima del mapa y el toast «Hola…» no queda tapado ni a medias.
- Dada la pantalla con TalkBack, cuando se recorre, entonces solo se leen sus elementos y las tarjetas anuncian si están seleccionadas.
- Dada la suite EditMode, cuando se ejecuta, entonces pasan todas.

## Implementation Notes

- `PantallaTipoCuenta`+`TarjetaTipoCuenta` (UI), hueco `hueco-tipo-cuenta` en `PantallaMapa.uxml` entre la cuenta y la bienvenida; glifos `Bolsa`, `Tienda`, `Info`; `ControlLector.Seleccionado`; once textos `tipocuenta.*` (regenerados con `PrepararInterfaz.Asegurar`). Espera a cualquier ventana modal (`ModalUbicacionAbierta`) y se vuelve a ajustar al cerrarse la explicación o el aviso. `ServicioCuentas` sin tocar.
- Pruebas en `PruebasTipoCuenta.cs` (parcial de `PruebasCuentas`) y `PruebasTipoCuentaEnPanel` (panel del Redmi con eventos de Unity).
- Verificado tras la revisión (25/11/2026): EditMode 1873/1873; APK, build de PC y captura (88 imágenes, «mal 0» en todas) sin errores. Sin probar en un móvil (TalkBack y atrás de verdad).

## Spec Change Log

## Review Triage Log

| Capa | Hallazgo | Veredicto | Prueba | Destino |
|---|---|---|---|---|
| propia | Al 200 % el icono de la tarjeta, el círculo y el icono del aviso se encogen | false | Medidos al 100 % y al 200 %: 52/26/24/20 dp en los dos (prueba de panel y captura); solo lo parecía junto al texto grande. Quedan `min-*` como seguro y la prueba | reject |
| edge | Sale encima de la explicación o el aviso de la ubicación | medium | `AjustarTipoCuenta` solo espera a bienvenida y cuenta; el tipo llega tarde del servidor | patch |
| edge | Al cerrarse con esa ventana debajo, TalkBack deja de ser modal | medium | `CerrarTipoCuenta` solo mira `FichaAbierta` | patch |
| edge | El foco va al avatar escondido (ruta a la vista) | low | La cápsula se oculta con ruta; arreglo directo | patch |
| edge | Al destruir la pantalla con ella abierta queda registrada | low | Solo al destruir la escena | reject |
| edge | Atrás no cierra si Salir no es inmediato | false | `CuentasFirebase.Salir` llama a `Leer()` en el acto y avisa | reject |
| blind | TalkBack no vuelve a ser modal con otra ventana abierta | medium | Igual que la segunda de edge | patch |
| blind | Puede salir encima de una navegación | low | La cápsula y el avatar no se ven navegando y nada llama a ExigirCuenta; solo con el servidor muy tarde | reject |
| blind | Arrastrar sobre una tarjeta la marca | low | Marcar no elige: hace falta «Continuar» | reject |
| blind | «Hola» se anuncia dos veces si el servidor tarda | low | Raro y sin daño | reject |
| blind | Otro móvil elige con ella abierta: se cierra sin explicar | low | Dos móviles a la vez | reject |
| blind | «Continuar» inactivo sin estado de desactivado | low | Lo pide así el intent; TalkBack dice el valor | reject |
| blind | Color de «Continuar» inactivo copiado de otros tokens | low | Cosmético | reject |
| blind | El borde de foco mueve 1 px | low | Cosmético | reject |
| blind | `TipoPantalla_Al200_…` no pone el 200 % | low | Cierto: el nombre engaña; lo mide `PruebasTipoCuentaEnPanel` | patch |
| blind | Prueba de contraste repetida y sin el foco | low | Menor | reject |
| blind | Nombres de los ficheros de prueba parecidos | low | Menor | reject |
| blind | La captura deja la cuenta sin tipo al acabar | low | Es la última que entra con Ana; las 22 de la cuenta salen bien | reject |
| blind | CLAUDE.md y memoria | low | Al cerrar | defer |
| gap | Sin pruebas con la ficha, la llegada o el menú debajo | medium | Ninguna prueba falla al quitar esas ramas | patch |

## Design Notes

- **Decidido aquí:** el saludo «Hola, …» se da después de elegir (si la pantalla sale, el toast se quita y se vuelve a mostrar al continuar); atrás no muestra ningún aviso, el foco va al avatar.
- Mientras se espera al servidor (sesión sin tipo aún sabido) no se enseña nada.

## Verification

**Commands:**
- Pruebas EditMode por lotes -- todas pasan.
- `CompilarApk`, `CompilarPcPruebas` y captura de PC -- sin errores; capturas `tipo-cuenta*` sin cortes en claro, oscuro y 200 %.
