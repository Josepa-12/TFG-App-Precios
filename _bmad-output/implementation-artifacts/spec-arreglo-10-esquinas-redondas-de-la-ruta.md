---
title: 'Arreglo 10: las esquinas de la línea de la ruta se ven redondas, no con picos'
type: 'bugfix'
created: '2026-12-04'
status: 'in-review'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Al acercar el mapa navegando, las esquinas de la línea de la ruta salen cortadas en ángulos (picos rectangulares, como un octógono). `MapaVectorial.Linea` pone un disco en cada vértice para redondear las uniones, pero `Disco` tiene solo 8 lados fijos (`const int lados = 8`) y con la línea ancha en pantalla se ve el polígono.

**Approach:** Que el disco de las uniones y extremos de la **ruta** (borde, relleno, alternativas) tenga muchos más lados (32), para que se vea circular. Las calles del mapa siguen como están (ya son finas; no hace falta pagar más triángulos en móviles).

## Boundaries & Constraints

**Always:** `Disco` recibe el número de lados; ruta y alternativas usan 32; calles, mantienen 8 (o el valor que hay hoy). El disco debe quedar inscrito/circunscrito de forma que el radio visual no crezca más allá del ancho de la cinta (los vértices del disco en `r`, como ahora). Los trazos de la ruta discontinua (`extremosRedondos: false`) no cambian.

**Never:** No cambiar anchos, colores, colas de render, ni `Trozos`. Sin asignaciones nuevas por fotograma (la ruta se construye al rehacerla).

</frozen-after-approval>

## Code Map

- `unity/PriceMap/Assets/Scripts/Vectorial/MapaVectorial.cs` 875-895 (`Linea(Malla, IList<Vector3>, float, bool)`), 937-948 (`Disco`, `lados = 8`), llamadas desde `ConstruirRuta` (~549-550, 543-545) y `ConstruirAlternativas` (~452) y las calles (`Linea(m, e, ext, aMundo, ancho)` ~861) — añadir un parámetro `lados` a `Linea` y `Disco` (valor por defecto 8 para las calles; 32 para la ruta).
- `unity/PriceMap/Assets/Tests/EditMode/PruebasMapaVectorial.cs` y `PruebasRutas.cs` (2.6b: «línea») — pruebas de la malla de la ruta: ajustar recuentos de vértices si alguna los fija; añadir una que compruebe que una ruta con una esquina de 90° tiene discos de 32 lados (p. ej. los vértices alrededor del codo equidistan de él a `ancho/2` ± 1 %).

## Verification

- `-testFilter "PruebasMapaVectorial|PruebasRutas|PruebasComoLlegar|PruebasCosmeticosMapa"` -- verde; APK y comprobación visual en el móvil (esquinas redondas).

## Implementation Notes

- `MapaVectorial`: constantes `LadosDiscoCalle = 8` y `LadosDiscoRuta = 32`; `Linea(..., int lados = LadosDiscoCalle)` y `Disco(m, c, r, lados)`. Ruta continua (borde y relleno) y alternativas usan 32; calles y los trazos de la discontinua (`extremosRedondos: false`) siguen con 8.
- Pruebas: `PruebasCosmeticosMapa` ajustada (recuento de la aproximada: 4·2 + 33·3) y nueva `RutaContinua_UnionesYExtremosConDiscosDe32Lados` (recuento de vértices y radio ancho/2 del primer disco). Filtro pedido: 203/203 verdes.
