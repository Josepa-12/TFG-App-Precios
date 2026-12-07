---
title: 'Cosmético de posición «coche 3D» y cuenta de demostración con todo'
type: 'feature'
created: '2026-12-07'
status: 'done'
baseline_commit: '73e8e02d4e127d7ba5c1abeabafa8a55568afe12'
route: 'dispatch'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** El usuario ha modelado un coche en Blender y quiere usarlo en la app en lugar de la flecha de navegación, como cosmético comprado con monedas. Además necesita su cuenta con todos los cosméticos para probarlos y enseñarlos en la defensa.

**Approach:** Un cosmético de posición más, `posicion/coche`, dibujado con imágenes renderizadas de su modelo a 45°, y una operación de administrador que añade todas las compras a una cuenta elegida.

## Boundaries & Constraints

**Always:** De base, la flecha de siempre. Maqueta aprobada (https://claude.ai/artifact/DzFYUspgsEsGR57Lkg8Axu): opción C (coche suelto, sombra suave y borde claro, sin disco), 64 dp de largo, vista a 45°. El coche gira según hacia dónde se va (`rumbo − giro del mapa`), como la flecha. Igual en claro y oscuro. Sin sesión, cuenta de negocio o sin comprarlo, lo clásico. El catálogo y su precio se repiten en las reglas de Firestore.

**Never:** No modificar el `.blend` original. No escribir correos ni credenciales en el código o en git (repositorio público). No añadir a la app ningún atajo que dé cosméticos gratis a una cuenta. No dibujar el coche como objeto 3D en el mapa.

**Decisiones (07/12):** precio 200 monedas. El coche solo sustituye a la flecha al navegar en coche; a pie o mirando el mapa, el punto azul clásico. Los cosméticos de la cuenta de demostración se dan a mano en la consola de Firebase (pasos para el usuario, sin script ni claves).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Navegando en coche | `posicion/coche` equipado | Coche en vez de disco y flecha, girado según el rumbo | N/A |
| Sin rumbo | rumbo nulo | Apunta al norte, como la flecha | N/A |
| Sin señal GPS | navegando, sin lecturas | Coche atenuado en su último sitio | N/A |
| Sin saldo | menos monedas que el precio | «Te faltan N» | No se escribe |
| Compra rechazada | reglas sin publicar | Se deshace y toast actual | Como hoy |

</frozen-after-approval>

## Code Map

- `herramientas/coche/CochePriceMap.blend` (copia ya hecha) y `renderizar-maqueta.py` (cámara, luces y giro usados en la maqueta; 36 rumbos de 256 px: partir de él y sustituirlo por `renderizar.py`). El frente del coche mira a -Y; rumbo 0 = hacia arriba en pantalla. Blender: `C:/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe -b` (trae numpy, no hay PIL).
- `unity/PriceMap/Assets/Scripts/Dominio/Cosmetico.cs` -- `CatalogoCosmeticos` (ids, orden, precios).
- `unity/PriceMap/Assets/Scripts/Dominio/ParametrosNegocio.cs:65` -- precios `Precio*`.
- `unity/PriceMap/Assets/Scripts/UI/MarcadorPosicion.cs` -- `PonerAspecto` (hoy solo dorada y neón), `Actualizar` (disco + flecha, atenuado).
- `unity/PriceMap/Assets/Scripts/UI/PantallaMapaCosmeticos.cs` -- aplica lo equipado; no cambia.
- `unity/PriceMap/Assets/Scripts/UI/PantallaTienda.cs` -- `Seccion` (rejilla en una fila), `VistaPreviaCosmetico` (Painter2D, líneas 459-600), `ClaveNombre` → texto `tienda.nombre.coche`.
- `unity/PriceMap/Assets/UI/PantallaMapa.uss` -- `.marcador-posicion*` (~374-495), `.tienda__rejilla` (~4483).
- `firebase/firestore.rules` -- `compraValida` (~157) y `equipadosValidos` (~178).
- Pruebas: `PruebasTienda`, `PruebasCosmeticosMapa`, `PruebasCosmeticosConstantes`, `firebase/pruebas/tienda.test.js`.

## Tasks & Acceptance

**Execution:**
- [x] `herramientas/coche/renderizar.py` y copia del `.blend` -- 72 rumbos (cada 5°) a 45°, con borde claro, en un atlas -- reproducible.
- [x] `unity/PriceMap/Assets/...` atlas PNG -- importarlo sin compresión que manche el borde y con tamaño suficiente para 64 dp a 3x.
- [x] `Cosmetico.cs`, `ParametrosNegocio.cs`, textos -- añadir `posicion/coche`, nombre «Coche».
- [x] `MarcadorPosicion.cs`, `PantallaMapa.uss` -- con la flecha y el coche equipado: imagen del rumbo más cercano y sombra; sin disco ni flecha.
- [x] `PantallaTienda.cs`, `PantallaMapa.uss` -- cuarta tarjeta de posición con la imagen del coche; la sección en dos filas de dos para que quepan.
- [x] `firestore.rules`, `tienda.test.js` -- comprar y equipar `posicion/coche`.
- [x] Cuenta de demostración -- guía de pasos: mapa `compras` de `usuarios/<uid>` con los cinco ids de pago (tipo timestamp).
- [x] Pruebas EditMode de la matriz y captura `cosmetico-coche3d(-oscuro)`, `tienda`.

**Acceptance Criteria:**
- Given el coche comprado y equipado, when inicio una ruta en coche, then veo mi coche apuntando hacia donde voy.
- Given la flecha clásica equipada, when navego, then todo se ve como hoy.
- Given la cuenta de demostración, when abro la tienda, then puedo equipar todos los cosméticos sin gastar monedas.

## Implementation Notes

- Atlas RGBA de 3072 × 1536 (12 × 6 vistas de 256 px), sin compresión, mipmaps ni
  reducción NPOT. `ImagenCoche` carga una única textura compartida cuando se muestra
  el coche y selecciona sus UV. El borde claro y la sombra radial están en el atlas.
- `renderizar.py` reproduce cámara, luz y giro de la maqueta sin guardar el `.blend`.
- Posición en dos filas de dos; rutas con tres tarjetas. La imagen del coche se adapta
  a la tarjeta y a la confirmación. Solo sustituye la flecha al navegar en coche.
- Guía administrativa: `docs/cuenta-demostracion-cosmeticos.md`, sin datos personales
  ni operaciones sobre cuentas. Catálogo sincronizado con compras, equipados y evaluación.
- Estado comunicado por el usuario — EditMode: 594/594 filtradas; reglas: 608/608;
  captura de PC correcta. Pendiente: probar en un teléfono y publicar las reglas.


## Spec Change Log

## Review Triage Log

| Hallazgo | Veredicto | Evidencia / ruta |
|---|---|---|
| Memoria del TFG y notas del spec con «?» en vez de tildes (ciego, huecos) | medium | Confirmado en el diff. patch |
| `eventoEvaluacionValido` no admite `posicion/coche` (huecos) | medium | firestore.rules:736; las compras se perderían de la evaluación. patch |
| El atlas (18 MiB) se carga para todos (ciego) | medium | Constructor de `ImagenCoche` en el marcador y en cada vista. patch |
| Sombra casi invisible frente a la maqueta aprobada (orquestador) | medium | Captura `cosmetico-coche3d`. patch |
| Vista de la hoja de confirmar no crece (borde, ciego) | low | 44 fijos en línea. patch |
| Sin pruebas de tamaño y centrado, giro del mapa, `uv` y vista de tienda (huecos, ciego); aserto que compara constantes | medium | Verificado por la capa. patch |
| `Indice` podría dar 72 por redondeo (borde) | low | Corrección directa. patch |
| Asignación de `Punto` duplicada (borde, ciego) | low | Borrado. patch |
| Separación desigual entre filas de la tienda al 200 % (ciego) | low | Captura `tienda-200`. patch |
| `renderizar-maqueta.py` no se ejecuta (ciego) | low | Sin imports. patch (borrar) |
| Comentarios desfasados (ciego) | low | patch |
| LEEME y memoria mezclan estado de sesión (ciego) | low | patch |
| Sin atlas no queda marcador (borde, ciego) | low | El recurso va en la build y una prueba lo carga; exigiría otra rama. rechazado |
| El `.blend` lleva la ruta de usuario (ciego) | low | Ya hay archivos versionados con esa ruta; no añade nada. rechazado |
| No se avisa de que el coche solo sale navegando en coche (ciego) | low | Es la decisión del usuario; un texto nuevo no está pedido. rechazado, se le comenta |
| Sin mipmaps (ciego) | maybe-false | Se vería en pantallas de baja densidad; de ser cierto, low. rechazado |
| Rejilla con índices fijos (ciego) | low | Solo fallaría con un quinto cosmético. rechazado |
| Temporal del render sin try/finally (ciego) | low | Herramienta de uso puntual. rechazado |
| `ColorPrincipal` da color de ruta para el coche (ciego) | false | `Dibujar` sale antes de usarlo para el coche. rechazado |

## Design Notes

Imágenes y no 3D real: es lo que enseña la maqueta, se dibuja en la capa de interfaz como la flecha y nunca queda tapado por edificios. Límite: si se inclina el mapa a mano, el coche sigue visto a 45°.

En la maqueta: el coche mide el 84,7 % del lado de su imagen, el borde claro es de ~1 dp y la sombra es una elipse difusa (alfa 0,4 en el centro) algo por debajo del centro.

La cuenta debe ser de tipo cliente: la tienda no existe para negocios.

## Verification

**Commands:**
- `Unity -runTests -testFilter "PruebasTienda|PruebasCosmeticos|PruebasFlechaYSenal|PruebasCuentas|PruebasArranque"` -- todo en verde.
- `cd firebase/pruebas && npm test` -- reglas en verde.
- `PriceMap.exe -captura <carpeta> -solo` grupos de tienda y cosméticos -- sin líneas `mal [1-9]` en el log.

**Manual checks:**
- En el móvil: navegar en coche y ver que gira bien; publicar las reglas antes de comprar.
