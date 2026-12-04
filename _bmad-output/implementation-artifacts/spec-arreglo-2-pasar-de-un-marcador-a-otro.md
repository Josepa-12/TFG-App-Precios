---
title: 'Arreglo 2: con la ficha abierta, tocar otro marcador abre su ficha sin cerrar antes'
type: 'bugfix'
created: '2026-12-04'
status: 'in-review'
route: 'dispatch'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Con la ficha de un lugar abierta hay que pulsar fuera (se cierra) y luego pulsar otra etiqueta de precio. Un velo transparente (`ficha-velo`) cubre el mapa y cualquier toque solo cierra la ficha; `PantallaMapa.TocarMapa` también devuelve tras `CerrarFicha()` sin mirar marcadores.

**Approach:** Un toque en el velo busca el marcador visible más cercano (mismo criterio que `TocarMapa`: < 24 dp). Si es de otro lugar, la ficha pasa a ese lugar (`AbrirFicha`, que ya soporta ficha→ficha); si no hay marcador cerca, o es el de la ficha actual, se cierra como hasta ahora.

## Boundaries & Constraints

**Always:** Solo cambia el toque con la ficha abierta. El resto de modos de `TocarMapa` (EligiendoLocal, EligiendoRuta, fila de voz, menú de precios, modal de ubicación) no cambian: con el menú abierto el toque sigue solo cerrándolo. TalkBack: el foco y la modal siguen el flujo ya existente de `AbrirFicha` (ficha a ficha).

**Never:** No cambiar la cámara más de lo que ya hace `AbrirFicha` (`CentrarEnFicha`). No añadir API pública salvo un evento o método pequeño en `FichaLugar` para pasar la posición del toque. No tocar el gesto de arrastrar el mapa (el velo ya lo tapa: `TapaPunto`).

</frozen-after-approval>

## Code Map

- `unity/PriceMap/Assets/Scripts/UI/FichaLugar.cs` 245-249 (`Velo` con `new Clickable(TocarFuera)`), 709 (`TocarFuera() => Cerrar()`) -- el velo no da la posición del toque; usar `Clickable(Action<EventBase>)` o `PointerUpEvent` y avisar a `PantallaMapa` con la posición (panel) del toque.
- `unity/PriceMap/Assets/Scripts/UI/PantallaMapa.cs` 1843-1856 (`TocarMapa`), 1859 (`AbrirFicha`), 3773 (`Velo`) -- cómo se pasa `PuntoPantalla`+`escala` a `capa.MasCercano(px)`; la línea 1850 `if (FichaAbierta) { CerrarFicha(); return false; }` es lo que se cambia. Extraer un método común «marcador tocado distinto del de la ficha».
- `unity/PriceMap/Assets/Scripts/UI/CapaMarcadores.cs` (`MasCercano`, `Fijado`) -- reutilizar; el marcador de la ficha es `Fijado`.
- `unity/PriceMap/Assets/Tests/EditMode/PruebasFicha.cs` 380-395 -- la prueba `TocarElMapaFueraDeLaFichaLaCierraSinMoverlo` fija el comportamiento viejo («tampoco abre otra ficha»): actualizarla al nuevo (el cierre sin marcador sigue igual).

## Tasks & Acceptance

**Execution:**
- [x] `FichaLugar.cs` -- el velo avisa del toque con su posición; sin suscriptor, cierra como hoy -- compatibilidad
- [x] `PantallaMapa.cs` -- con ficha abierta, toque con marcador cercano de otro lugar → `AbrirFicha(ese)`; si no → `CerrarFicha()`; conectar el aviso del velo y `TocarMapa` al mismo método
- [x] `PruebasFicha.cs` -- actualizar la prueba vieja y añadir: A abierta, tocar marcador B → ficha de B abierta; tocar el marcador de A → cierra; tocar vacío → cierra; menú abierto + marcador → solo cierra el menú

**Acceptance Criteria:**
- Given la ficha de A abierta, when toco el marcador de B, then se abre la ficha de B sin pasos intermedios y A no queda abierta.
- Given la ficha de A abierta, when toco un sitio sin marcador, then se cierra y el mapa no se mueve.
- Given TalkBack activo, when paso de A a B, then el foco va al título de B (flujo de `FichaModalEnTalkBack`).

## Implementation Notes

- Implementado en la rama `unity`, sin commit. Solo se han editado los tres archivos C# del Code Map y este spec; `CapaMarcadores.cs` se reutiliza sin cambios. No se han modificado archivos `.meta`, `.unity` ni `.asset`, ni los cambios previos del usuario.
- `unity/PriceMap/Assets/Scripts/UI/FichaLugar.cs`: el velo conserva `Clickable`, ahora con su callback `Action<EventBase>`. El nuevo evento público `ToqueFuera` entrega coordenadas del panel para puntero y ratón. Sin suscriptor o sin posición se conserva el cierre; `TocarFuera()` mantiene su compatibilidad. El callback es interno para probarlo sin añadir más API pública.
- `unity/PriceMap/Assets/Scripts/UI/PantallaMapa.cs`: conecta y desconecta el evento del velo. Convierte dp a px con la escala actual, la última disponible o 1 si no hay disposición, y pasa por `TocarMapa` para conservar las prioridades de los otros modos. El método privado común `TocarConFicha` reutiliza `MasCercano` (visible, distancia estrictamente menor de 24 dp): abre otro lugar o cierra. Reconoce el actual por `Fijado` y también por id de lugar. No cambia `TapaPunto`, la cámara ni el flujo de modal/foco de `AbrirFicha`.
- `unity/PriceMap/Assets/Tests/EditMode/PruebasFicha.cs`: actualizada la prueba antigua; casos por mapa y velo para cambiar A→B, cerrar sobre A, cerrar en vacío sin mover la cámara y dar prioridad al menú. Incluye puntero/ratón, escala 0,5, cierre sin suscriptor y cambio de ficha con TalkBack (solo nodos nuevos, foco al título y devolución al marcador de B).
- Las pruebas del velo invocan el callback de `Clickable` con eventos UI Toolkit; no simulan el despacho completo en un panel. Quedan pendientes la ejecución de las suites y la comprobación manual del toque real y TalkBack en Unity/dispositivo.
- Revisión estática del diff y `git diff --check` sin errores de espacios. Unity no se ha ejecutado por instrucción del usuario (licencia por lotes caída); no se afirma compilación ni pruebas en verde.

## Verification

**Commands:**
- `-testFilter "PruebasFicha|PruebasMarcadores|PruebasPantallaMapa|PruebasComoLlegar"` -- PENDIENTE: no ejecutado; necesita licencia de Unity activa.
