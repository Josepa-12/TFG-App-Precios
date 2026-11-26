---
title: 'Historia 3.6, parte 2: favoritos de puntos con nombre'
type: 'feature'
created: '2026-11-26'
status: 'done'
route: 'dispatch'
baseline_commit: 'e97c2a503bce9995878ae2ea7a274a6b8f6958cb'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-3-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Solo se pueden guardar lugares de los datos; un punto del mapa o una dirección («Casa de mamá») no se puede guardar (FR10, FR17).

**Approach:** El corazón también sale en la ficha de un punto libre (pulsación larga, dirección o punto del buscador). Al tocarlo se pide un nombre (obligatorio, máx. 40) y se guarda en `usuarios/<uid>/favoritos/punto:<autoId>`; los puntos salen en la sección «Favoritos» junto a los lugares. **Decidido (usuario, 26/11/2026):** maqueta https://claude.ai/artifact/88tdHZeBW3Nx5nSMoUmRno, **opción A**: el nombre se pide en una tarjeta centrada sobre un velo («Guardar en favoritos», campo con contador «n/40», «Cancelar» y «Guardar»), con el teclado debajo sin taparla. El campo sale con el título de la ficha (calle o nombre del sitio) ya seleccionado; escribir lo sustituye. Spec entero (~1.900 tokens), sin partir. Un punto guardado solo se reconoce al abrirlo desde la lista de favoritos: una pulsación larga o una búsqueda en el mismo sitio dan una ficha normal (corazón vacío) y se puede guardar otro.

## Boundaries & Constraints

**Always:**
- Documento `{tipo: 'punto', nombre, lat, lon, direccion, creado: HoraServidor}`; `direccion` es la que tenga la ficha (Photon o el resultado del buscador) o `''`. Id `punto:` + id aleatorio de 20 caracteres [A-Za-z0-9].
- Nombre: se recorta; vacío o solo espacios no deja guardar (botón desactivado); máx. 40 (el campo no deja escribir más). Cancelar o atrás: nada guardado.
- **Sin cuenta:** primero el nombre, luego `ExigirCuenta`; al entrar se guarda con ese nombre. «Ahora no»: nada guardado.
- Quitar, «Deshacer» (con todos sus campos y su `creado`), sin conexión, cerrar sesión, borrar cuenta y TalkBack: igual que los lugares (parte 1).
- **Buscador:** puntos y lugares en la misma lista y con el mismo orden (más cerca; sin posición, últimos guardados). Fila del punto: gota de `ChinchetaPunto`, su nombre y la distancia. Tocarla abre la ficha del punto: título = nombre, debajo la dirección guardada, corazón lleno; chincheta en el mapa; Ir y rutas como cualquier punto.
- **Reglas:** con `tipo == 'punto'`: exactamente esos seis campos, id que empieza por `punto:`, `nombre` texto de 1 a 40, `lat` entre −90 y 90, `lon` entre −180 y 180, `direccion` texto de hasta 200, `creado` fecha. Los lugares, como en la parte 1.
- Diálogo del nombre: `TecladoAndroid.PasarToques` al enfocar y al cerrar; TalkBack modal y exclusivo («Nombre del favorito, campo de texto»; «Guardar», «Cancelar»); 48 dp, 200 % sin cortes, claro y oscuro, textos `es-ES`.

**Never:** cambiar el nombre de un punto guardado (se quita y se vuelve a guardar; decidido por el usuario), reconocer un punto guardado por cercanía, ajustes en la nube (parte 3), carpetas, compartir favoritos, corazón en los marcadores del mapa, historial de direcciones.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Guardar punto | Pulsación larga → corazón → «Casa de mamá» → Guardar | `favoritos/punto:<id>` con los seis campos; corazón lleno; sale en el buscador con la gota | Fallo de escritura: corazón vacío y toast de error |
| Nombre vacío o largo | «   » / 45 caracteres | Guardar desactivado / el campo se queda en 40 | — |
| Sin cuenta | Corazón → nombre → Guardar sin sesión | Hoja de cuenta; al entrar, guardado con el nombre | «Ahora no»: nada |
| Abrir desde la lista | Toque en «Casa de mamá» | Ficha con ese título, la dirección y corazón lleno | — |
| Quitar y deshacer | Corazón lleno de un punto → «Deshacer» | Se borra; Deshacer lo vuelve a crear igual | — |
| Regla | `tipo:'punto'` con campo extra, nombre vacío o de 41, lat 91, id sin `punto:` | Denegado (emulador) | — |

</frozen-after-approval>

## Code Map

- `Aplicacion/ServicioFavoritos.cs` -- hoy filtra solo `tipo=='lugar'` (`Seguir` L46-62), `Escribir(id, creado)` escribe los campos del lugar (L77-83), `Deshacer(Favorito)` (L99). Generalizar: aceptar puntos válidos, `GuardarPunto(nombre, Coordenada, direccion)` (nombre antes de `ExigirCuenta`), escritura y deshacer con todos los campos. `Documentos` (todos los ids) ya sirve para borrar la cuenta.
- `Dominio/Favorito.cs` (solo `LugarId`, `Creado`), `Dominio/ReglaFavoritos.cs` (`Ordenar` hace join con `Lugar` y devuelve `Lugar`): pasar a un elemento común lugar/punto con posición, nombre y orden; la regla sigue pura.
- `UI/FichaLugar.cs` -- `RefrescarFavorito`/`TocarFavorito` (L51-63) exigen `Lugar`; ficha de punto: `AbrirPunto(Coordenada, bool)` L249, `AbrirPunto(ResultadoBusqueda)` L259-275, privado L285-305, `Punto`/`Conocido`; `PonerDireccionPunto` (L315) no guarda la `Direccion`: guardarla para el favorito.
- `UI/PantallaMapa.cs` -- abrir punto: `PulsarLargoMapa` L1884, `ElegirResultado` L1514-1519, privado `AbrirPunto` L1903-1927 (chincheta, Photon solo si `conocido==null`), `PedirDireccionPunto` L1949; TalkBack del corazón L2025-2026 (`ficha.Lugar != null`). Patrón de modal TalkBack: L503-518 (`Exclusivo`, `ModalNuevo`, `PedirFoco`), cierre L566-568.
- `UI/ExplicacionUbicacion.cs` -- modal con velo, tarjeta y dos botones (ctor protegido L40, `Mostrar` L83): base o modelo del diálogo nuevo `UI/DialogoNombre.cs` (no hay ninguno con campo de texto). `TecladoAndroid.PasarToques` como en `HojaBuscador` L215-216.
- `UI/SeccionFavoritos.cs` (filas de `Lugar`, `Elegido: Action<Lugar>`, icono L65-68) y `UI/PantallaMapaFavoritos.cs` (`Elegido += AbrirFicha` L20, TalkBack L37-53): filas de puntos con la gota de `ChinchetaPunto.Dibujar` (L101) y apertura de la ficha del punto.
- `firebase/firestore.rules` L53-61 y `firebase/pruebas/reglas.test.js` L237-260 (L250 hoy exige denegar `tipo:'punto'`: cambia).
- `Arranque/CapturaPruebas.cs` -- `Favoritos()` L3040; pulsación larga como L857.

## Tasks & Acceptance

**Execution:**
- [x] `Favorito`, `ReglaFavoritos`, `ServicioFavoritos` -- puntos: id, campos, guardar con nombre, deshacer, filtro -- mismo flujo que los lugares.
- [x] `DialogoNombre` + `FichaLugar` + `PantallaMapa` -- corazón en la ficha de punto, diálogo del nombre, TalkBack, título del punto guardado.
- [x] `SeccionFavoritos`, `PantallaMapaFavoritos` -- filas de puntos y apertura de su ficha.
- [x] Reglas y pruebas del emulador; `PruebasFavoritos.cs` (matriz con `AlmacenEnMemoria` y `CuentasFalsas`, panel del móvil, TalkBack del diálogo); textos `es-ES`; capturas `favorito-punto-nombre(-oscuro)`, `favorito-punto-ficha`, `favoritos-buscador-puntos`, `favorito-punto-nombre-200`.

**Acceptance Criteria:**
- Dado un punto guardado, cuando se abre la app en otro móvil con la misma cuenta, entonces sale en el buscador con su nombre.
- Dadas las pruebas de la épica 3 y las reglas, cuando se ejecutan, entonces pasan todas.

## Implementation Notes

- `Favorito` conserva los datos del punto y `ElementoFavorito` reúne puntos y lugares para ordenar y pintar la misma lista. El servicio genera ids aleatorios de 20 caracteres, escucha ambos tipos y restaura todos los campos, incluido `creado`.
- El corazón de punto abre `DialogoNombre`: nombre seleccionado, recorte de espacios, máximo de 40 caracteres, contador, cancelación y flujo de cuenta posterior. El diálogo reutiliza los tokens del modal y del campo de cuenta, reserva el espacio del teclado y aísla el recorrido de TalkBack.
- Solo la apertura desde Favoritos conserva la identidad del punto; abrir las mismas coordenadas normalmente vuelve a mostrar el corazón vacío. La ficha conserva la dirección recibida y utiliza la chincheta y las acciones de ruta existentes.
- Reglas cerradas para los seis campos del punto y textos nuevos en la tabla es-ES y su generador. No se han modificado las secciones de intención congeladas.

## Spec Change Log

## Review Triage Log

| # | Hallazgo | Veredicto | Evidencia | Ruta |
|---|----------|-----------|-----------|------|
| 1 | Guardar antes de que llegue la dirección de Photon: se guarda con `direccion` vacía y la ficha se queda en «Buscando la dirección…» | medium | `PedirNombreFavorito` lee `DireccionPunto` al abrir el diálogo; `PonerDireccionPunto` sale si `puntoFavoritoId != null` | patch |
| 2 | `IdentificarFavorito` antes de que se guarde («Ahora no» deja un id fantasma) | low | Corazón correcto (usa `Es`); el único efecto era bloquear la dirección, que arregla el 1 | patch (con 1) |
| 3 | Tras guardar, la ficha no muestra el nombre arriba (la maqueta sí) | low | El título sigue siendo la calle hasta reabrir desde la lista; un cambio directo | patch |
| 4 | `ReglaFavoritos.Ordenar`: `ToDictionary` revienta con ids de lugar repetidos | low | El `Join` anterior los toleraba; arreglo directo (`GroupBy`) | patch |
| 5 | `TecladoAndroid.Alto` (5 objetos JNI) cada 50 ms | low | Solo con el diálogo abierto; bajar la frecuencia es un cambio directo | patch |
| 6 | Fórmula de `TecladoAndroid.Alto` sin probar en el móvil | maybe-false | Depende de la escala de Unity y la barra de navegación; se resuelve en el móvil | defer |
| 7 | Capturas `favorito-punto-ficha` y `favoritos-buscador-puntos` salen en oscuro sin sufijo y sin versión clara | medium | El bucle termina en oscuro; las capturas deben ir en claro y oscuro | patch |
| 8 | Lectura de puntos mal formados en C# sin pruebas | gap | Solo se prueban documentos válidos y uno de forma de lugar | patch |
| 9 | Reglas más flojas que el cliente: `punto:` sin nada detrás, nombre solo con espacios | low | El cliente siempre escribe `punto:` + 20; arreglo directo en reglas y lector | patch |
| 10 | Volver a pulsar el mismo sitio deja guardar otro punto | false | Decisión del usuario (opción B) | rechazado |
| 11 | Nombre por defecto vacío/nulo o de coordenadas | low | `Titulo.text` nunca es nulo; con coordenadas se puede escribir encima | rechazado |
| 12 | Emoji: `Substring(0,40)` parte un par sustituto; `size()` y `Length` cuentan distinto | low | Raro (emoji justo en la posición 40); arreglo con más ramas | rechazado |
| 13 | Un solo `pendiente`: dos guardados antes de la primera lectura | low | El diálogo es modal; no se pueden lanzar dos a la vez | rechazado |
| 14 | Quitar y volver a tocar el corazón dentro del deshacer duplica | low | Hace falta tocar el corazón y luego «Deshacer»; arreglo con estado nuevo | rechazado |
| 15 | TalkBack: campo como botón, contador no leído, corazón visible oculto | false | El campo del buscador también va con `Boton`; el corazón solo se registra con favoritos y la ficha siempre tiene posición | rechazado |
| 16 | `Exclusivo` anterior no se restaura al cerrar | false | La ficha no usa `Exclusivo`; con otra modal abierta no se puede abrir el diálogo | rechazado |
| 17 | Captura: `First(f => f.EsPunto)` con el guardado pendiente | false | En la captura hay sesión y lectura hechas; la captura salió bien | rechazado |
| 18 | `DialogoNombre.cs.meta` sin seguimiento; docs sin actualizar | false | El `.meta` entra en el commit; los docs se actualizan al cerrar | rechazado |
| 19 | `Favorito.LugarId` guarda ids de punto; campo `lugar` en `Filas` | low | Solo nombres; sin daño concreto | rechazado |

## Verification

**Commands:**
- Solo épica 3: `-testFilter "PruebasCuentas|PruebasTipoCuenta|PruebasBienvenida|PruebasFirebase|PruebasArranque|PruebasPerfil|PruebasAjustes|PruebasFavoritos|PruebasPuntoLibre"`; nada de suite entera ni APK.
- `cd firebase/pruebas && npm ci && npm test` (en PowerShell; puerto 8080 libre).
- `CompilarPcPruebas` (`-buildTarget Win64`) y captura `-solo Favoritos`; sin errores ni cortes.


**Resultados (26/11/2026):**
- Unity 6000.3.28f1, EditMode, Win64 y el filtro de épica 3 indicado arriba: **508/508**. Informe: `Logs/spec-3-6b-tests.xml`; registro: `Logs/spec-3-6b-tests.log`.
- `npm ci` y `npm test` en PowerShell con el puerto 8080 libre: **44/44** pruebas de reglas. Registro: `Logs/spec-3-6b-reglas.log`. npm avisa de la versión de Node 26 frente al rango de `superstatic`, pero instalación y pruebas terminan correctamente.
- `PriceMap.EditorTools.ConfigurarAndroid.CompilarPcPruebas`, `-buildTarget Win64`: compilación correcta. Registro: `Logs/spec-3-6b-build.log`.
- Ejecutable con `-solo Favoritos`: capturas en `Logs/spec-3-6b-capturas/`, incluidas las cinco nuevas solicitadas. Revisadas visualmente en claro, oscuro y al 200 %, sin cortes en los controles nuevos; registro de captura sin errores.
- `git diff --check`: correcto. Los archivos generados por la compilación de Addressables se han retirado del cambio.
- Limitaciones: teclado Android y TalkBack comprobados mediante panel y recorrido automatizado, sin dispositivo Android físico; recuperación de otra sesión/móvil simulada con el almacén de pruebas. Reglas sin desplegar. Sin APK, commit ni push.
