---
title: 'Arreglo 9: los puntos de interés importantes ganan en los solapes (el centro comercial se ve sin acercar tanto)'
type: 'bugfix'
created: '2026-12-04'
status: 'in-review'
route: 'dispatch'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** En zonas con muchos puntos (la tesela z14 de Sanlúcar trae 487: paradas, aparcamientos, pistas, parques…), puntos como «Centro de Ocio Sanlúcar» (tienda/mall, rank 10) no se ven hasta acercar mucho, porque `CapaPuntosInteres.Actualizar` ordena los solapes solo por `rank` (menor primero) y los puntos de poca importancia con rank bajo (aparcamientos, pistas…) les quitan el sitio. Los datos sí traen el punto.

**Approach (decisión del usuario, 04/12):** solo cambiar la prioridad; icono y nombre siguen apareciendo juntos y la distancia máxima (1.200 m) no cambia. Orden de importancia = primero el peso de la categoría (los que el usuario busca para ir: centros comerciales y tiendas, supermercados, salud y farmacias, comer y bares, hoteles, cultura, gasolina… antes que aparcamientos, pistas deportivas, parques, culto, transporte), y dentro de la misma categoría, el `rank` y los desempates de hoy (id, nombre, posición).

## Boundaries & Constraints

**Always:** Función pura y probada: p. ej. `ReglaPuntosInteres.PesoCategoria(CategoriaPoi)` (entero, menor = antes) usada por `CapaPuntosInteres.CompararImportancia`. Orden estable entre fotogramas (sin parpadeos). Con una categoría activa de «Encuentra cerca» todo sigue igual (solo se ve esa categoría). El toque en puntos (arreglo 8) usa solo los visibles: no cambia.

**Never:** No cambiar `DistanciaMaxima`, el tamaño de icono/nombre, `ReglaPuntosInteres.Categoria` ni qué puntos se dibujan. No ocultar ninguna categoría nueva.

</frozen-after-approval>

## Code Map

- `unity/PriceMap/Assets/Scripts/UI/CapaPuntosInteres.cs` 144, 180-189 (`candidatos.Sort(PorImportancia)`, `CompararImportancia`: rank → id → nombre → posición) — insertar el peso de categoría antes del rank. `PuntoInteresVista.Categoria` ya existe.
- `unity/PriceMap/Assets/Scripts/Dominio/ReglaPuntosInteres.cs` y `Dominio/CategoriaPoi.cs` — sitio de `PesoCategoria` (enum: Comer, Rapida, Cafe, Bares, Super, Tiendas, Gasolina, Carga, Parking, Hoteles, Farmacia, Salud, Deporte, Parques, Cultura, Bancos, Belleza, Talleres, Transporte, Educacion, Publico, Culto).
- Pruebas: `PruebasPuntosInteres.cs` (ya hay pruebas de orden/solape; mira `CompararImportancia`); `PruebasCerca.cs` si afecta.
- Datos reales para un caso de prueba (sin red): en el scratchpad hay `t_7902_6389.pbf` (tesela z14 de Sanlúcar, `C:\Users\guape\AppData\Local\Temp\claude\s\140633861025\scratchpad\mvt\`). No hace falta usarla en las pruebas; sirve de referencia: «Centro de Ocio Sanlúcar» = shop/mall rank 10; ALDI grocery/supermarket 34, Mercadona 22/24.

## Tasks & Acceptance

**Execution:**
- [ ] `ReglaPuntosInteres.PesoCategoria` (+ pruebas: cada categoría tiene peso; Tiendas/Super/Salud/Farmacia/Comer < Parking/Deporte/Parques/Culto/Transporte)
- [ ] `CapaPuntosInteres.CompararImportancia` usa peso → rank → resto
- [ ] Prueba de capa: un mall rank 10 y un parking rank 1 que se pisan → se ve el mall; dos de la misma categoría → manda el rank (como hoy); orden estable entre dos `Actualizar`

**Acceptance Criteria:**
- Given un centro comercial y un aparcamiento que se pisan, when se colocan, then se ve el centro comercial aunque el aparcamiento tenga menor `rank`.
- Given dos puntos de la misma categoría que se pisan, then gana el de menor `rank`, como antes.

## Verification

- `-testFilter "PruebasPuntosInteres|PruebasCerca|PruebasMapaVectorial"` -- verde; captura `-solo` de puntos de interés si hay rutina (`CapturaPruebasMapa`).

## Implementation Notes

- `ReglaPuntosInteres.PesoCategoria` (Dominio, menor = antes, todos distintos; `Ninguna` = 99): Tiendas 1, Super 2, Salud 3, Farmacia 4, Comer 5, Rapida 6, Cafe 7, Bares 8, Hoteles 9, Cultura 10, Gasolina 11, Carga 12, Bancos 13, Belleza 14, Talleres 15, Educacion 16, Publico 17, Deporte 18, Parques 19, Parking 20, Culto 21, Transporte 22.
- `CapaPuntosInteres.CompararImportancia`: peso de categoría -> rank -> id -> nombre -> posición.
- Pruebas nuevas en `PruebasPuntosInteres.cs`: `CadaCategoriaTienePesoYLasImportantesVanAntes` y `EnUnSolapeGanaLaCategoriaImportanteAunqueTengaPeorRank` (mall rank 10 vs parking rank 1, estable en dos `Actualizar`). Las de mismo rank/misma categoría (`bar`) siguen valiendo para «manda el rank».
