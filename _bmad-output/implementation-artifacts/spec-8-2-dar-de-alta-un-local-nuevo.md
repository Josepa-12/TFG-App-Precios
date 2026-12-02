---
title: 'Historia 8.2: dar de alta un local nuevo'
type: 'feature'
created: '2026-11-18'
status: 'draft'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md#Épica 8'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-8-1b-servicio-de-propiedad-y-correo-verificado.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Un negocio que no está en los datos base no puede aparecer en el mapa (FR44, AD-11).

**Approach:** Formulario de alta para cuentas de negocio. Un lote escribe `lugares/<id de alta>`, `propiedad/<id>` pendiente (8.1) y su espejo `usuarios/<uid>/locales/<id>` (8.1b). `ServicioLugares` mezcla los dados de alta con los empaquetados; salen en el mapa con el logo de su tipo y sin precio.

## Boundaries & Constraints

**Always:**
- **Formulario:**
  - Nombre: 3–60 caracteres.
  - Tipo: uno de los 29 que ya existen en los datos (`IconosLugar`), agrupados por plantilla (Servicio local 10, Hostelería 8, Ocio 11). Sin tipos nuevos.
  - Ubicación: buscador de dirección (2.3), «Usar mi posición» y punto del mapa (ver pregunta 2).
  - Dirección (texto, de Photon o escrita).
  - Correo del local (formato válido).
  - Errores junto a cada campo; nada se borra al fallar (NFR-6 en espíritu).
- **Documento** `lugares/<id>`: `{nombre, tipo, plantilla, lat, lon, direccion, email, dueno: uid, creado}`. Reglas: solo `esNegocio()`, `dueno == uid`, campos exactos, `plantilla` coherente con `tipo` (lista en las reglas), coordenadas dentro de un rectángulo de Sanlúcar con margen, y tope de altas por cuenta (pregunta 1). Lectura con sesión; sin editar ni borrar desde la app.
- **Lote de alta** (`IAlmacen.EscribirLote`): el lugar, `propiedad/<id>` en estado `pendiente` y el espejo `locales`. El correo escrito por el propio dueño no prueba nada: la propiedad queda pendiente hasta la aprobación manual.
- **Mapa:** además de los JSON, un lector de `lugares` de Firestore (listener, ids de alta) mezclado en `ServicioLugares`; visibles para todos con el logo de su tipo y sin precio. En la ficha, «Pendiente de verificar» mientras la propiedad esté pendiente (8.1c ya enseña «Tu solicitud está en revisión» al dueño).
- **Sin conexión:** el alta se encola y ya se ve en el mapa del dueño (como los aportes).

**Never:** sin editar ni borrar lugares de los datos base, sin fotos, sin tipos nuevos.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Alta | Negocio, «Bar Pepe», Bar, posición actual, correo | Lote escrito; marcador en el mapa del dueño y de todos |
| Nombre corto | «Ba» | Error junto al campo |
| Correo mal | «pepe@» | Error junto al campo |
| Fuera de zona | Coordenadas de Madrid | «La ubicación tiene que estar en Sanlúcar» |
| Tope de altas | Cuenta que ya alcanzó el tope | «Ya diste de alta un local» |
| Cliente | Cuenta de cliente | Sin acceso al alta |
| Ficha | Lugar de alta pendiente | «Pendiente de verificar» |
| Regla tipo-plantilla | `tipo: Bar`, `plantilla: ocio` | Denegado |
| Sin conexión | Alta sin red | Se encola y se ve ya en el mapa del dueño |

</frozen-after-approval>

## Open Questions

1. **¿Cuántos locales puede dar de alta una cuenta de negocio?** A) Uno (recomendado para el TFG: simple y corta abusos; el contador `altas` en `usuarios/<uid>` sube en el lote y las reglas lo limitan). B) Varios, con un tope pequeño (por ejemplo 5: sirve a quien tiene varios locales, pero hace falta decidir el número). La 8.1 ya permite reclamar varios locales existentes.
2. **¿Cómo se elige dónde está el local?** A) Reutilizar lo que ya hay: buscador de dirección (2.3), «Usar mi posición» y colocar el punto en el mapa principal con el punto libre de la 2.5 (recomendado: sin mapa nuevo dentro del formulario). B) Un minimapa dentro del formulario con chincheta arrastrable (más trabajo y un segundo mapa que mantener).
3. **¿Se parte?** Lógica (lote, reglas, mezcla en `ServicioLugares`, validación) y pantalla (formulario, entrada en el perfil, etiqueta «Pendiente de verificar», maqueta antes) juntas son unos 2.200 tokens. Propongo partir en 8.2a y 8.2b, como la 8.1; se pregunta con la cuenta exacta al aprobar.

## Code Map

- **Hallazgos de la revisión del 03/12 (antes de empezar):**
  - **Id del alta:** las reglas de toda la app (`identificadorValido`: `^[a-z0-9-]{1,60}$`) rechazan `alta:<autoId>` (el `:` y las mayúsculas de un autoId de Firestore). Decisión de Claude (no visible para el usuario, se anota en el Spec Change Log): id `alta-` + 20 caracteres en minúscula y dígitos, generado por la app como los ids de aportes. Así valen sin tocar `propiedad`, aportes, avisos, vigilados ni valoraciones. Corregir también AD-11 en la arquitectura.
  - **Sin regla de `lugares/<id>`:** hoy solo hay subcolecciones; hay que abrir el documento (lectura con sesión, creación con lote cruzado `getAfter` de `propiedad` y `locales`).
  - **`IRepositorioLugares.Cargar()` es síncrono** y `ServicioLugares` carga una vez: hace falta una vía para sumar lugares después (p. ej. `ServicioLugares.AgregarAltas` con evento) y que `CapaMarcadores`, el buscador y `Buscar(id)` los vean.
  - **Datos reales:** 124 lugares entre lat 36,749–36,809 y lon −6,397–−6,323; el rectángulo de las reglas se propone en 36,70–36,86 y −6,46–−6,25.
- Modelos a copiar: `ServicioNegocio`/`NegocioFirestore` (lote y espejo), `Aplicacion/ServicioAvisos` (resultado), `UI/HojaReclamar`/`PantallaMapaNegocio` (hoja modal y hueco), `UI/PantallaPerfil` (entrada «Dar de alta mi local» solo para negocio), punto libre 2.5 (`ChinchetaPunto`, `FichaLugar.AbrirPunto`), buscador 2.3 (`BuscadorDirecciones`).
- Nuevos: `Dominio/ReglaAlta` (validación y tipo→plantilla), `Aplicacion/ServicioAltas`, `Adaptadores/Firebase/LugaresFirestore`, `UI/PantallaAlta` y su parcial en `PantallaMapa`.
- `firebase/firestore.rules` y `firebase/pruebas/altas.test.js` (añadir a `npm test`); tests `PruebasAlta.cs`.

## Tasks & Acceptance

**Execution:**
- [ ] `ReglaAlta` (pura) y pruebas -- validación y tipo→plantilla
- [ ] Reglas de `lugares/<id>`, `usuarios/<uid>.altas` si hay tope, y pruebas
- [ ] `ServicioAltas`/`LugaresFirestore` y mezcla en `ServicioLugares` -- lote, lectura y mapa
- [ ] Pantalla de alta, entrada en el perfil y etiqueta «Pendiente de verificar» -- con maqueta antes

**Acceptance Criteria:**
- Dada la suite EditMode y la de reglas, cuando se ejecutan, entonces cada fila de la matriz pasa.

## Spec Change Log

## Review Triage Log

## Verification

**Commands:**
- Pruebas EditMode con filtro estrecho; `npm test` de reglas (PowerShell); captura de PC «Alta».
