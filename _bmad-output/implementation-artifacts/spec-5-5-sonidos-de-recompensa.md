---
title: 'Historia 5.5: sonidos de recompensa'
type: 'feature'
created: '2026-12-02'
status: 'done'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-5-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La llegada, la pregunta y las monedas son silenciosas (FR53, UX-DR21).

**Approach:** Puerto `ISonidos` con tres sonidos cortos que la app fabrica con notas simples (ondas senoidales con parciales y envolvente), elegidos por el usuario tras escucharlos (02/12). Suenan con el cambio visible de cada situación y solo si el móvil tiene sonido: sin burbuja ni ajuste propios, manda el modo silencio o vibración del móvil.

## Boundaries & Constraints

**Always:**
- **Sonidos** (`SintesisSonidos`, `AudioClip` en memoria al arrancar). Nota = frecuencia, inicio, duración, ganancia y parciales (múltiplo, ganancia relativa); subida de 8 ms; bajada exponencial hasta casi 0 al acabar la nota (los parciales, al 70 % de su duración); suma de notas con ganancia global 0,3, recortada a [-1, 1]:
  - **Llegada (B):** Sol4 392 Hz t 0 d 0,28 g 0,55; Do5 523,25 t 0,15 d 0,28; Mi5 659,25 t 0,30 d 0,34; parcial ×2 a 0,12 en las tres.
  - **Pregunta (B2):** Do5 t 0 d 0,22 g 0,5, parcial ×2 0,12; Fa5 698,46 t 0,13 d 0,32 g 0,5, parciales ×2 0,12 y ×2,76 0,08.
  - **Monedas (G):** Do6 1046,5, Mi6 1318,5, Sol6 1568 y Do7 2093, a la vez (t 0; 0,02; 0,04; 0,06), d 0,7; 0,65; 0,6; 0,55, g 0,28 (Do7 0,30), parciales ×2,76 0,15 y ×2 0,12.
- **Cuándo, con su cambio visible:** llegada al mostrarse «Has llegado» (2.9); pregunta al abrirse la hoja (4.3/4.4); monedas al mostrarse la pantalla de recompensa (4.11b). Cada una suena una vez por aparición, no al repintar.
- **Silencio:** si el móvil está en silencio o vibración (`AudioManager.getRingerMode() != RINGER_MODE_NORMAL`, por JNI), no suena nada; se mira al sonar. Sin ajuste, burbuja ni preferencia propios.
- PC, editor y captura: `SonidosNulos` (como `VozNula`).
- **Nunca única señal:** las tres situaciones ya tienen cambio visible y anuncio de TalkBack; una prueba lo comprueba.

**Never:** burbuja del altavoz, ajuste en Ajustes o en la nube (queda fuera de FR53 por decisión del usuario), música, vibración, ficheros de audio, tocar las reglas de Firestore.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Llegada | «Has llegado» se muestra | Suena llegada una vez |
| Pregunta | Se abre la hoja | Suena pregunta una vez |
| Monedas | Aparece la recompensa | Suena monedas una vez |
| Repintado | Cambia la hoja o la tarjeta sin aparecer de nuevo | No vuelve a sonar |
| Móvil en silencio o vibración | Cualquiera de las tres | No suena |
| Modo normal tras silencio | Se mira al sonar | Suena |
| Clips | Generar los tres | Duración esperada (≈ 0,64 s, 0,45 s y 0,76 s), muestras en [-1, 1], primera y última casi 0 |
| PC o editor | Cualquiera | `SonidosNulos`, sin error |

</frozen-after-approval>

## Code Map

- Nuevos: `Aplicacion/ISonidos.cs` (`Llegada/Pregunta/Monedas`, miembros por defecto vacíos), `Adaptadores/Sonidos/` (asmdef propio como `Voz`): `SintesisSonidos` (pura), `SonidosUnity` (`AudioSource`, recibe `Func<bool>` de móvil en silencio), `SonidosNulos`, `SilencioAndroid` (JNI).
- `Arranque/Arranque.cs` (como `CrearVoz`: Android real salvo captura) → `UI/PantallaMapa.cs` (parámetro opcional `ISonidos`; `AlLlegar`), `PantallaMapaPreguntas.cs` (`PintarPregunta`: al crear la hoja; `MostrarRecompensa`).
- Tests: `PruebasSonidos.cs` (síntesis, silencio, cuándo suena con un `ISonidos` falso, capas/asmdef).
- Planificación (lo edita Claude): quitar la burbuja de FR53, de la historia 5.5 y de UX-DR6.

## Tasks & Acceptance

**Execution:**
- [ ] `SintesisSonidos` y prueba de la matriz (clips) -- tres sonidos de arriba -- misma síntesis que escuchó el usuario
- [ ] `ISonidos`, `SonidosUnity`, `SonidosNulos`, `SilencioAndroid`, `Arranque` -- puerto y adaptadores -- silencio del móvil respetado
- [ ] `PantallaMapa`, `PantallaMapaPreguntas` -- disparar los tres sonidos con su cambio visible, una vez -- FR53
- [ ] `PruebasSonidos.cs` -- cada fila de la matriz con un `ISonidos` falso

**Acceptance Criteria:**
- Dada la suite filtrada de la épica 5 (+ `PruebasSonidos|PruebasCapas`), cuando se ejecuta, entonces cada fila de la matriz pasa.
- Dado el APK, cuando se compila, entonces no falla (JNI solo en Android).

## Implementation Notes

- Monedas: el clip dura 0,76 s = última nota (0,70 s) + cola de 0,06 s (`SintesisSonidos.ColaMonedas`).
- Arreglado lo que dejó a medias la primera pasada: sonidos duplicados en `AlLlegar`, `Pregunta` y `MostrarRecompensa`; Java en `Plugins/Android/` (`com.pricemap.sonido.PuenteSilencio`, antes duplicado y falso); síntesis sin parciales y Mi5 de 0,28 s en vez de 0,34 s; el silencio no estaba conectado en `Arranque`; `Dispose` en el editor.
- Pruebas: `PruebasSonidos` (+ `Sonidos_*` en `PruebasLlegada` y `PruebasPreguntasEnPanel`). 283/283 filtradas, APK bien.

## Spec Change Log

## Review Triage Log

Revisión de `a23f729` con cuatro capas (Blind Hunter, Edge Case Hunter, Verification Gap, Acceptance Auditor), 02/12.

| # | Hallazgo (capa) | Veredicto | Evidencia / ruta |
|---|----------------|-----------|------------------|
| 1 | `ISonidos` sin miembros por defecto, como pide el Code Map (auditor) | patch, hecho | `ISonidos.cs`; prueba `Puerto_MiembrosPorDefectoVacios` |
| 2 | La prueba del silencio solo contaba llamadas, no si suena (gap, auditor, blind) | patch, hecho | `SonidosUnity(Action<AudioClip>, …)`; `Unity_Silencio_NoReproduce_YTrasVolverANormalSi` |
| 3 | Ninguna prueba comprueba que `Componer` pase los sonidos a la pantalla (gap) | patch, hecho | `PantallaMapa.Sonidos`; `PruebasArranque.LaPantallaRecibeLosSonidos` |
| 4 | Nombre de prueba que prometía el caso sin sonidos (auditor) | patch, hecho | `Sonidos_Recompensa_SuenaMonedasUnaVez` |
| 5 | Suena con el móvil bloqueado en `AlSegundoPlano` y a la vez que la voz «Has llegado» (edge, blind) | defer: se decide al oírlo | lista de pruebas en el móvil |
| 6 | La llegada suena antes del `return` de `empezandoNavegacion` (edge, gap, auditor) | reject: la vista sale en el mismo fotograma | `PantallaMapa.AlLlegar` |
| 7 | «No molestar» y volumen multimedia a 0 no se miran (edge, blind) | reject: el spec fija `getRingerMode`; Android ya atenúa lo que no se oye | spec, «Silencio» |
| 8 | `Dispose` y `DontDestroyOnLoad` no se usan; `AudioListener` sin cámara (edge, blind) | reject: viven toda la sesión; la escena tiene su `AudioListener` y apagar la cámara no lo apaga | `Arranque.CrearSonidos` |
| 9 | JNI solo se prueba leyendo texto (gap) | defer: solo se ejecuta en Android | prueba en el móvil |
| 10 | Pruebas frágiles por tolerancias y valores del spec; asmdef sin `PriceMap.Dominio` (blind) | reject: valores del spec; `ISonidos` no usa el Dominio | — |

Pruebas: 238/238 filtradas (`PruebasSonidos|PruebasCapas|PruebasArranque|PruebasLlegada|PruebasPreguntasEnPanel`).

## Verification

**Commands:**
- `-testFilter "PruebasSonidos|PruebasCapas|PruebasArranque|PruebasTienda|PruebasRecompensa|PruebasCuentas|PruebasAportes|PruebasNavegacion|PruebasLlegada"` -- expected: todas en verde
- Compilar el APK (`CompilarApk`) -- expected: sin errores

**Manual checks:**
- En el móvil, con y sin modo silencio: oír los tres sonidos.
