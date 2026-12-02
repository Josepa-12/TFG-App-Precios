# Epic 5 Context: Tienda, insignias y reputación

<!-- Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change. -->

## Goal

El cliente gasta las monedas que gana con sus aportes (épica 4) en cosméticos que se ven al momento en el mapa (su posición y la línea de la ruta), gana insignias por hitos, sube de reputación (Nueva, Fiable, Experta) y oye sonidos cortos al llegar, al salir la pregunta y al ganar monedas. Cierra el bucle de la gamificación que el TFG quiere medir: que las recompensas animen a responder la pregunta de llegada (se contrasta con el uso real de la tienda).

## Stories

- Story 5.1: Comprar y equipar cosméticos en la tienda
- Story 5.2: Ver mis cosméticos en el mapa
- Story 5.3: Ganar insignias
- Story 5.4: Mi reputación
- Story 5.5: Sonidos de recompensa

## Requirements & Constraints

- **Tienda:** nueva sección del perfil y botón «Ir a la tienda» en la pantalla de recompensa (hoy no existe). Cosméticos de posición: clásica (gratis), dorada 150, neón 200; de ruta: clásica, discontinua 100, dorada 250. Cada tarjeta con su estado: equipado, comprar o equipar. Con monedas insuficientes, botón desactivado con «Te faltan N monedas». La compra descuenta con incremento atómico y el cosmético pasa a ser del usuario.
- **En el mapa:** el cosmético de posición cambia el círculo, el cono (a pie) y la flecha (en coche); el de ruta, la línea de la ruta al navegar. Se ve al instante, sin reiniciar.
- **Insignias:** primer precio, explorador, 10 aportes, 50 aportes, racha de 7 días, crítico; se guardan en el progreso. Sección del perfil: ganadas con su icono, no ganadas en gris con candado; al tocar, cómo se gana.
- **Reputación:** Nueva → Fiable a 5 aportes → Experta a 20; se guarda en el progreso y se ve en el perfil junto al nivel. La épica 7 la usará para pesar los avisos (×1, ×1,5, ×2) y la regla exigirá que el peso del aviso coincida con la reputación guardada.
- **Sonidos:** cortos y suaves en llegada, aparición de la pregunta y monedas ganadas. Silenciables con la burbuja del altavoz (encima del botón €) y respetando el modo silencio del móvil. Nunca única señal: siempre con cambio visible y anuncio de TalkBack.
- **Negocio:** sin monedas, sin tienda (y por tanto sin cosméticos, insignias ni reputación de cliente).
- **Progreso en la nube:** monedas, XP, compras, cosméticos equipados, insignias y reputación se recuperan en otro dispositivo.
- **Seguridad:** nadie puede modificar progreso, monedas ni reputación de otro usuario; comprobado en el servidor.
- **Por decidir en el PRD:** precio definitivo de cada cosmético tras las pruebas (los de arriba son los de partida). Los criterios exactos de «explorador», «racha de 7 días» y «crítico» no están definidos en la planificación: preguntar al usuario.

## Technical Decisions

- **Un solo escritor por campo:** `ServicioProgreso` (ya existe: monedas, XP, nivel, `Cambiado`) es el único que escribe en `usuarios/<uid>` monedas, XP, reputación, insignias, compras y cosméticos equipados; siempre por campo (merge), nunca el documento entero; monedas/XP con `Incremento` de `IAlmacen` (→ `FieldValue.Increment`). Los ajustes los sigue escribiendo `ServicioAjustesNube`; el tipo, `ServicioCuentas`.
- **Reglas (`firebase/firestore.rules`), estado real:** en `usuarios/{uid}` `monedas`/`xp` hoy solo pueden **subir** (+1..+35 / +1..+40) con `recompensaValida` (copia nueva de aporte o valoración en el mismo lote). Gastar en la tienda necesita una vía nueva: bajar monedas solo con una compra válida (precio exacto del catálogo, sin XP, saldo ≥ 0, cosmético aún no comprado), con su prueba de emulador. Ojo: hoy cualquier otro campo nuevo del documento queda libre para el dueño; compras, equipados, insignias y reputación necesitan validación propia (reputación e insignias no deben poder falsearse a mano, porque la épica 7 pesa avisos con ella). Las reglas se publican a mano en la consola: avisar al usuario.
- **Reputación e insignias se deducen de los aportes:** salen de la copia privada `usuarios/<uid>/aportes` (y valoraciones), no de los públicos, que no tienen autor.
- **Dominio puro:** catálogo de cosméticos, umbrales de reputación (5/20), pesos y criterios de insignias solo en `ParametrosNegocio`; reglas (`Nivel`, reputación, insignias, compra) en el Dominio con prueba EditMode cada una.
- **Mapa:** la posición la dibuja `MarcadorPosicion` (+`Disco`) y la ruta `MapaVectorial` (línea con borde, colores ya parametrizados para la ruta aproximada); el cosmético entra como un parámetro de aspecto, sin tocar la lógica.
- **Evaluación (épica 6):** la compra será el evento `compra_tienda` de la lista cerrada; dejar el punto de enganche.
- **Sonido:** respetar el modo silencio del sistema en Android (adaptador detrás de un puerto; en PC/editor/captura, versión nula, como `VozNula`). Preferencia de silencio local y, si se sube a la nube, ampliar `ajustesValidos`.

## UX & Interaction Patterns

- Maqueta de referencia: `mockups/key-perfil-tienda.html` (perfil con nivel, reputación y monedas; tienda con equipado/comprar/equipar, claro y oscuro). Capturas del prototipo citadas: `19-perfil.png`, `20-tienda.png`, `47-reputacion.png`.
- Tarjeta de cosmético: miniatura, nombre, precio en monedas, estado comprado/equipado. Insignia: icono dibujado (sin emojis); bloqueada en gris con candado.
- «Ir a la tienda» es botón secundario, nunca más destacado que «Volver al mapa».
- Perfil vacío: «Aún no has aportado precios. Navega a un sitio con la app y te preguntaremos al llegar.»
- «Reducir animaciones» sigue quitando la animación de la moneda y del anillo.
- Maqueta (Artifact) antes de cada cambio visual y capturas de la build de PC al cerrar cada historia.

## Cross-Story Dependencies

- 5.1 → 5.2 (lo equipado en la tienda es lo que dibuja el mapa). 5.3 y 5.4 leen las copias privadas de los aportes de la épica 4 y se muestran en el perfil (`PantallaPerfil`, 3.5a) junto al nivel/anillo (`AnilloNivel`, 4.11).
- Con la épica 4: `PantallaRecompensa` (4.11b) recibe «Ir a la tienda»; los sonidos de monedas y pregunta se enganchan a `ServicioAportes` (`AportePublicado`, recompensa) y `ServicioVisitas`; el de llegada a `ServicioNavegacion.Llegado` (2.9).
- Con la épica 3: borrar la cuenta ya borra `usuarios/<uid>` (los nuevos campos van con él); el aviso de privacidad debe mencionar lo nuevo que se guarda si cambia.
- Hacia la épica 7: el peso de los avisos depende de la reputación guardada aquí.
