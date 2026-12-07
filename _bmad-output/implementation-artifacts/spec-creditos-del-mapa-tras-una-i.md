---
title: 'Créditos del mapa tras una «i»'
type: 'feature'
created: '2026-12-07'
status: 'done'
route: 'oneshot'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La atribución de OpenFreeMap y OpenStreetMap ocupa dos líneas fijas sobre el mapa.

**Approach:** Opción B de la maqueta aprobada (https://claude.ai/artifact/F7ow6ZwudBGwNzcGBVF3aV): al abrir se ve el texto completo como ahora; a los 5 s o al mover el mapa se recoge en una «i» abajo a la derecha; tocar la «i» vuelve a mostrarlo. Con el botón € visible, la «i» sube por encima.

</frozen-after-approval>

## Implementation Notes

- Decidido: reabierto con la «i», se recoge igual (otro toque en la «i», mover el mapa o 5 s). La «i» sigue siempre a la vista junto al texto.
- Decidido: los 5 s cuentan desde que el mapa se ve (sin pantalla de inicio ni bienvenida delante).
- La «i» ocupa el sitio del texto en todos los casos (sin ruta, con ruta y en «Cómo llegar»); el texto sale a su izquierda.
- Zona de toque de 44 dp, rótulo de TalkBack «Créditos del mapa»; con TalkBack activo el texto se puede abrir y no hace falta leerlo en 5 s.
- Código de Codex; correcciones de TalkBack y de la revisión, de Claude. Parcial nuevo `PantallaMapaAtribucion.cs`.
- Verificación: 799/799 pruebas filtradas (`PruebasAtribucion|PruebasPantallaMapa|PruebasFiltro|PruebasCuentas|PruebasRutas|PruebasBienvenida|PruebasTextos|PruebasContraste|PruebasArranque|PruebasVoz|PruebasCosmeticosConstantes`), antes de hacer público `AlternarAtribucion` para la captura (después compila la versión de PC). Captura de PC `-solo Buscador`: `creditos(-oscuro)`. Sin APK ni móvil.

## Review Triage Log

- medium, corregido: el plazo corría con ventanas o la ficha delante.
- low, corregido: un fotograma largo podía gastar los 5 s (tope de 0,25 s).
- medium, corregido: la «i» crecía con la letra al 200 % (`escala-fija`).
- low, corregido: el fondo del texto ocupaba todo el ancho (`max-width`).
- medium, corregido: el texto podía tapar la fila de voz (abrirla recoge los créditos).
- low, descartado: los marcadores no esquivan el texto abierto; ya era así con el texto fijo.
- low, descartado: zona de toque de 44 dp; es la medida de otros controles de la app.
- medium, corregido: TalkBack perdía el foco al recogerse (`RecuperarFoco`).
- maybe-false, descartado (sería low): TalkBack podría leer el texto dos veces; se sabría probando en un móvil.
- low, corregido: el recogido por gesto estaba fuera del `try`.
- low, corregido: los botones de zoom no recogían los créditos.
- low, descartado: la «i» sin estado pulsado ni sombra; en la captura se distingue bien.
- low, corregido en parte: la captura enseña el texto abierto; los demás estados no.
- low, descartado: faltan pruebas de casos secundarios.
- low, aplazado: el texto no enlaza a la licencia de OpenStreetMap (tampoco antes).
- low, corregido: orden de estilos, comentarios y plazo con nombre.
- low, corregido: faltaba actualizar spec, memoria y `CLAUDE.md`.
