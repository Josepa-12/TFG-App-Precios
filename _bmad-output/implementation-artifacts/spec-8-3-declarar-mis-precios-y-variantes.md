---
title: 'Historia 8.3: declarar mis precios y variantes'
type: 'feature'
created: '2026-11-18'
status: 'done'
route: 'dispatch'
baseline_commit: 'e27f74dd34c188bcaa3c945683409463709df615'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 8'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-8-1-reclamar-y-verificar-mi-local.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** El dueño verificado no puede publicar sus precios (FR45, FR60, NFR-6).

**Decisiones (usuario, 03/12/2026):** historia **entera** (no se parte; unos 1.800 tokens, riesgo de contexto largo asumido); las horas **pueden cruzar la medianoche** (22→02 vale; error solo si desde = hasta); el editor se abre con un botón **«Editar precios» en la ficha** de un local propio verificado (API `AbrirEditorPrecios(lugarId)` para que la 8.5 lo abra desde su panel); al abrirlo lista los **conceptos actuales del local** (también los de la web), cada uno con «Declarar mi precio», más «Añadir concepto»; declarar sobre un concepto existente usa su mismo id; **maqueta aprobada** (https://claude.ai/artifact/PJt9DurcBBaSa6oRpeTxm7, `docs/diseno/precios/maqueta.html`) con **horas por pasos de 30 minutos** (botones − y ＋ de 48 dp, sin teclado, ajustables con TalkBack; un toque largo acelera).

**Approach:** Editor de precios en el panel del negocio: conceptos (agrupados por área) con forma (fijo, desde, rango por persona, "a consultar"), importe, unidad y variantes (horario, día, tipo de cliente). Un documento por concepto en `lugares/<id>/declaraciones/<conceptoId>`. El Dominio ya trata `Declaracion` como fuente (1.3): "Declarado por el negocio" hasta que manden los clientes (4.10).

## Boundaries & Constraints

**Always:**
- **Documento** `declaraciones/{conceptoId}`: `{area, nombre, unidad, forma, importeCent | minCent+maxCent | consultar: true, variantes: [{id, condicion: {tipo, desde, hasta, dias, tipoCliente}, forma, importeCent…}], actualizado}`.
  - `conceptoId` = slug del nombre (AD-11); renombrar crea uno nuevo y borra la declaración vieja (deja de mostrarse; los aportes viejos siguen con su id).
- **Validación** (`ValidarDeclaracion`, Dominio, pura): importes > 0 (NFR-6), `maxCent > minCent`, nombre 3–60, condición coherente (`desde` ≠ `hasta`: una franja puede cruzar la medianoche, 22→02 vale; días no vacíos). Errores junto a su campo sin borrar lo demás.
- **Condiciones** (FR60): reutilizan `CondicionVariante`/`TipoCondicion` (1.3): franja horaria, días de la semana, tipo de cliente (texto corto, p. ej. "Jubilados").
- **Reglas:** escribir en `declaraciones` solo si `propiedad/<lugarId>.uid == request.auth.uid` y `estado == 'verificada'`; campos y tipos validados (importes enteros > 0); `actualizado == request.time`.
- **Ficha:** declaraciones leídas con listener, entran en `FuentesPrecio`; origen "Declarado por el negocio · 18/11/2026"; si también hay precios web, manda lo declarado (decisión de la 1.3, comprobar `CalculadoraPrecio`).
- **Editor:** añadir, editar, borrar concepto (con confirmación); añadir variantes dentro del concepto; guardar por concepto. TalkBack en todos los campos.

**Never:** sin importar precios desde la web automáticamente, sin editar locales no verificados.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Declarar fijo | "Corte de pelo", 12 € | Documento `corte-de-pelo`; ficha "12 € · Declarado por el negocio" |
| Rango | Menú 15–25 € por persona | Rango en la ficha |
| Variante | "Con luz" 20–24 h, 24 € | Variante bajo el concepto, destacada en su horario |
| Precio 0 | 0 € | Error junto al campo; lo demás intacto |
| Rango invertido | 25–15 | Error |
| Horas iguales | Desde 22 hasta 22 | Error junto a las horas |
| Franja nocturna | 22:00→02:00 | Válida; vigente de 22:00 a 02:00 |
| Concepto existente | «Corte de pelo» ya sale de la web; declarar 12 € | Se escribe con su mismo id y lo declarado manda |
| No verificado | Propiedad pendiente | Sin botón «Editar precios» (8.5 lo explica); regla denegada |
| Otro negocio | Declarar en local ajeno | Denegado |
| Mandan clientes | 3 aportes recientes | La ficha muestra "Según 3 clientes" |

</frozen-after-approval>

## Code Map

- **Dominio:** `Declaracion` solo tiene `Valor` y `Creado` (no área, nombre, unidad ni id: eso es de `Concepto`); `ValorPrecio` (`Fijo/Desde/Rango`, `EsValido`) y `FormaPrecio {Fijo, Rango, Desde}` **sin «consultar»** (solo `PrecioWeb.EsConsultar`): añadirlo para declaraciones. `CondicionVariante` (`Horario(desde,hasta)` cruza medianoche, desde == hasta = todo el día; `EnDias`; `DeCliente`) lleva un solo tipo por condición: el documento guarda `condicion` con un único `tipo`. `Variante` (id `concepto@variante`) ya tiene sus propias `Declaraciones`. `CalculadoraPrecio` ya prioriza declarado > web, y clientes (≥ 3 en 183 días) > oficial salvo oficial más nuevo (01/12); `Origen.Declarado()` sin fecha, la fecha va en `Frescura`. Reutilizar `ReglaImporte.Leer` y `ParametrosNegocio.AporteMaximoCent`; añadir constantes de nombre (3–60) y tope de variantes. El slug del `conceptoId` no existe aún: crearlo desde `ReglaPuntosInteres.NombreNormalizado` (minúsculas, sin tildes, espacios→«-», ≤ 60; patrón `^[a-z0-9-]{1,60}$`).
- **Nada lee declaraciones hoy** (`RepositorioLugaresJson` solo crea `PrecioWeb`; `FuentesPrecio.Declaraciones` queda vacío). Patrón a copiar: `IAportesPublicos` + `Firebase/AportesPublicosAlmacen` + `ServicioAportesLugares` (escucha por ficha y visibles, reintento 10 s, `UsarAportes` en `ServicioLugares` con **un solo gancho**: encadenar o generalizar) + `Dominio/ReglaAportesLugar.Mezclar` (crea conceptos nuevos con `Nuevo(...)`; hace falta una `ReglaDeclaracionesLugar.Mezclar` análoga). Alta en `Arranque.cs` (~344–362) junto a `ServicioNegocio`/`ServicioAltas`. Escritura: modelo `NegocioFirestore`/`LugaresFirestore` sobre `IAlmacen`.
- **Reglas** (`firebase/firestore.rules`): `identificadorValido`, `centimosValidos`, `esNegocio()`; `tramoValido` es exacto (solo gasto-persona) → función nueva de rango libre (`minCent < maxCent`). Propiedad verificada: `get(/databases/$(database)/documents/propiedad/$(lugarId)).data.uid == request.auth.uid && .estado == 'verificada'`. Nuevo `lugares/{lugarId}/declaraciones/{conceptoId}`: lectura pública con sesión según la regla de aportes, create/update/delete solo del dueño verificado, `actualizado == request.time`, `variantes` con tope de tamaño y elementos validados (sin bucles). Pruebas: `firebase/pruebas/declaraciones.test.js` (modelo `propiedad.test.js`; añadirlo al script `test` de `package.json`).
- **UI:** no hay panel de negocio (8.5 lo hará y enlazará aquí). `FichaLugar` (`BotonNegocio`, `EstadoNegocio`, `RefrescarNegocio`) y `PantallaMapaNegocio.RefrescarNegocio` (`cuentas.Negocio.De`, `Mia(propiedad)`): añadir el botón «Editar precios». Modelo de hoja y errores: `HojaAlta`/`PantallaMapaAlta` (hueco, `Exclusivo`, Atrás, TalkBack); campos: `FormularioCuenta`; importe: `HojaPregunta` + `ReglaImporte`. `FilaConcepto`/`FilaVariante` son de solo lectura (aspecto). **No existe selector de horas ni lista editable con borrar:** hay que construirlos (confirmación de borrar con `Toast.Mostrar(texto, accion, alAccionar)` «Deshacer» o diálogo tipo `DialogoNombre`).
- **Nuevos:** `Dominio/ReglaDeclaracion.cs` (validación, slug), `Dominio/ReglaDeclaracionesLugar.cs`, `Aplicacion/IDeclaraciones.cs` + `ServicioDeclaraciones`, `Adaptadores/Firebase/DeclaracionesFirestore.cs`, `UI/EditorPrecios.cs`, `UI/EditorConcepto.cs`, `UI/EditorVariante.cs`, parcial `PantallaMapaPrecios.cs`, textos `precios.*`, captura `EditorPrecios`. Tests: `PruebasDeclaraciones.cs`, `PruebasEditorPreciosEnPanel.cs`.

## Tasks & Acceptance

**Execution:**
- [x] Maqueta aprobada (`docs/diseno/precios/maqueta.html` + Artifact): horas por pasos de 30 minutos.
- [x] Dominio: forma «consultar», `ReglaDeclaracion` (validación y slug) y pruebas.
- [x] Reglas de `declaraciones` y pruebas (`declaraciones.test.js`).
- [x] Adaptador, `ServicioDeclaraciones` (listener) y mezcla en la ficha y en `FuentesPrecio`.
- [x] Botón «Editar precios» y editor (lista, concepto, variantes con horas y días, borrar); captura `EditorPrecios`.

**Acceptance Criteria:**
- Dada la suite EditMode y la de reglas, cuando se ejecutan, entonces cada fila de la matriz pasa.

## Spec Change Log

## Review Triage Log

| # | Hallazgo (capas) | Veredicto | Ruta | Evidencia |
|---|---|---|---|---|
| 1 | Un «A consultar» declarado sale sin fecha y los clientes antiguos ganan aunque la declaración sea posterior (EC) | high | patch | `CalculadoraPrecio.Calcular`: `fechaOficial` sale de `oficial.Frescura`, que es null para consultar |
| 2 | Un concepto de la web con nombre < 3 o > 60, unidad > 30 o área > 60 no se puede declarar y no se ve error (BH, EC) | high | patch | `ReglaDeclaracion.Validar` exige el nombre aunque `NombreEditable` sea falso y el error no tiene campo visible |
| 3 | Renombrar: el borrado del id viejo no se envía si el guardado queda `EnCola` y su fallo se descarta con `_ =` (BH, EC) | medium | patch | `ServicioDeclaraciones.Guardar`: el concepto viejo y el nuevo conviven |
| 4 | Una escritura en cola rechazada después se descarta sin aviso (BH, EC) | medium | patch | Sin `Rechazada` ni toast; en la 8.2b sí se hizo |
| 5 | El editor no distingue «no cargado» o «lectura fallida» de «sin declaraciones»: declarar de nuevo pisa un concepto ya declarado con sus variantes (BH) | medium | patch | `DeclaradosEditor` devuelve `Ninguna` antes del primer snapshot |
| 6 | `propiedadMia` no se reinicia al cambiar el lugar de la ficha ni se recomprueba al abrir el editor (BH, EC) | medium | patch | `EditarPreciosVisible` depende de un flag que solo actualiza `RefrescarNegocio` |
| 7 | Una variante editada conserva su id aunque cambie de tipo o de cliente; y en la mezcla, una variante con el mismo id que la de la web conserva la condición de la web (BH, EC) | medium | patch | `EditorVariante.Leer` copia `original.Id`; `Mezclar` solo sustituye el precio |
| 8 | Se escucha `declaraciones` de todos los lugares visibles aunque los públicos nunca las tienen (BH) | medium | patch | `ServicioAportesLugares.Fijar` pasa toda la lista; `Mezclar` sale con `Publico` |
| 9 | Sin pruebas: `Puede` (cliente, sin sesión, `Borrando`), claves y tipos exactos de variante y condición frente a las reglas (VG) | medium | patch | Todas las pruebas dan igual resultado si se quita la comprobación |
| 10 | Cableado de `Arranque` sin prueba (VG) | low | defer | Mismo hueco que otras historias; basta un caso en `PruebasArranque` |
| 11 | Sin tope de conceptos por local; reglas laxas con claves que no corresponden al tipo, ids de variante repetidos y `conceptoId` distinto del slug (BH) | low | defer | Solo escribe el dueño verificado en su propio local |
| 12 | Un guardado en cola quizá no se vea al instante: `actualizado` llega null mientras el sello del servidor está pendiente (BH) | medium | defer | Sin evidencia; se comprueba en el móvil sin conexión (maybe-false) |
| 13 | Declaraciones ilegibles por el cliente se descartan en silencio; iniciales de días y «24:00» fuera de la localización; error genérico de variante sin marcar cuál (BH, EC) | low | defer | Sin daño demostrado |
| 14 | Mensajes de horas y de nombre vacío poco precisos; lectura pública `if true` (BH, EC) | low | reject | La lectura pública es la de los aportes; los mensajes no ocultan el error |
| 15 | «Sin pruebas en el diff» (BH) | false | reject | El diff de código excluía los tests a propósito |
| 16 | Tope de 3 variantes por concepto (decisión del implementador: con más, las reglas superan 1000 evaluaciones) | low | reject | No está en el spec ni lo contradice; se comunica al usuario |

## Verification

**Commands:**
- Pruebas EditMode por lotes; `npm test` de reglas; captura de PC "editor".
