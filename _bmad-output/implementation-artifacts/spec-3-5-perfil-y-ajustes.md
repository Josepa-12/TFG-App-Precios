---
title: 'Historia 3.5, parte 1: perfil, cerrar sesión y borrar la cuenta'
type: 'feature'
created: '2026-11-25'
status: 'done'
baseline_commit: '0794e4bd01c0168fdaf992e148874e8784c6ab31'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/spec-3-4b-elegir-el-tipo-de-cuenta-en-pantalla.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** El avatar de la cápsula no hace nada útil; no hay forma de cerrar sesión ni de borrar la cuenta (FR42, UX-DR16).

**Approach:** El avatar abre el perfil: sin cuenta, invitación a entrar; con cuenta, cabecera y sección «Cuenta» con «Cerrar sesión» y «Borrar cuenta» en dos pasos. **Decidido (usuario, 25/11/2026):** la 3.5 se parte en dos (esta = perfil y cuenta; los Ajustes, en la 3.5b de `deferred-work`); maqueta aprobada https://claude.ai/artifact/5dtyM5cXeVxthSGPwVLjUS; antes de borrar se confirma **siempre** con la cuenta; el avatar muestra la **foto de Google** si la cuenta la tiene (cápsula y perfil; si no, la inicial). Elegir una foto propia va aparte (`deferred-work`).

## Boundaries & Constraints

**Always:**
- **Perfil** (pantalla completa, «‹ Perfil»): sin cuenta, avatar genérico, «Entra para guardar tu progreso», frase y «Entrar o crear cuenta» (abre la hoja de cuenta de la 3.3). Con cuenta: avatar con la inicial, nombre, correo y «Cuenta de cliente»/«Cuenta de negocio»; hueco reservado (sin dibujar) para nivel y reputación; entradas registrables (`EntradaPerfil`: sección, orden, icono, texto, acción) para que otras épicas añadan las suyas sin tocar el perfil; sección «Cuenta» con «Cerrar sesión» y «Borrar cuenta» (en rojo).
- **Cerrar sesión:** hoja «¿Cerrar sesión?» con la frase de la maqueta, «Cerrar sesión» y «Cancelar». Al confirmar: uso sin cuenta, avatar genérico y se limpia la copia local de Firestore (`ClearPersistenceAsync` tras `TerminateAsync`; si falla, al menos la sesión cerrada).
- **Borrar cuenta:** paso 1 «Borrar tu cuenta» (se borra: cuenta, tipo, progreso, favoritos y ajustes en la nube; no se borra: los precios aportados, anónimos), «Continuar» y «Cancelar». Paso 2 «¿Seguro que quieres borrarla?», «No se puede deshacer», confirmar con la cuenta (Google: elegir la cuenta; correo: campo de contraseña) y «Borrar mi cuenta» en rojo. Orden: volver a autenticar → borrar `usuarios/<uid>` (y las subcolecciones conocidas, hoy ninguna) → borrar el usuario de Auth → uso sin cuenta.
- Errores con texto claro y reintento; sin conexión: «Necesitas conexión para borrar la cuenta». Atrás: de un paso al anterior y del perfil al mapa.
- TalkBack: modal exclusiva, foco al título, botones con nombre; 48 dp; 200 % sin cortes; claro y oscuro.

**Never:** tienda, actividad, insignias ni ajustes (llegan con sus historias); dejar el documento borrado con la cuenta viva si la reautenticación falla.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior |
|----------|--------------|---------------------------|
| Avatar sin cuenta | Toque | Perfil con la invitación; el botón abre la hoja de cuenta |
| Avatar con cuenta | Toque | Nombre, correo, tipo y sección Cuenta |
| Foto de Google | Cuenta de Google con foto | La foto en la cápsula y en el perfil; sin foto, sin conexión o si falla la descarga, la inicial |
| Cerrar sesión | Confirmar | Uso sin cuenta; avatar genérico |
| Borrar paso 1 | «Borrar cuenta» | Qué se borra y qué no |
| Borrar paso 2 | Confirmar con la cuenta | Documento y cuenta borrados; uso sin cuenta |
| Contraseña mala o Google cancelado | Paso 2 | Error o vuelta al paso 2; nada borrado |
| Sin conexión al borrar | Sin red | «Necesitas conexión para borrar la cuenta»; nada borrado |

</frozen-after-approval>

## Code Map

- `Scripts/UI/PantallaMapa.cs` -- `TocarAvatar` (hoy toast «Has entrado como…», l. ~465) → abrir el perfil; patrón de modal completa en `AbrirTipoCuenta`/`CerrarTipoCuenta` y `Atras()`; `ModalUbicacionAbierta`. `HojaBuscador.PonerSesion/ZonaAvatar`.
- `Scripts/UI/PantallaTipoCuenta.cs`, `HojaCuenta.cs`, `FormularioCuenta.cs` (campo de contraseña con «Ver», teclado) -- moldes de pantalla, textos, `ControlLector`, `PonerZonaSegura`.
- `Scripts/Aplicacion/ICuentas.cs` (`Salir`), `ServicioCuentas.cs` (dueño de la cuenta; añadir cerrar y borrar), `IAlmacen.cs` (añadir `Borrar(ruta)` y limpiar la copia local), `UsuarioCuenta` (saber si es de Google o de correo).
- `Scripts/Adaptadores/Firebase/CuentasFirebase.cs`, `IAccesoAuth`/`AccesoAuth` (`ReauthenticateAsync` con credencial de Google —`ISelectorGoogle.Pedir`— o de correo; `DeleteAsync`; códigos con `CodigosAuth`), `AlmacenFirestore`/`IAccesoFirestore`/`AccesoFirestore` (`DeleteAsync`, `TerminateAsync`+`ClearPersistenceAsync`), `CuentasFalsas`, `AlmacenEnMemoria`.
- `firebase/firestore.rules` -- borrar lo propio ya está permitido (3.4); sin cambios.
- Foto: `UsuarioCuenta` gana la URL de la foto (`FirebaseUser.PhotoUrl`, en `AccesoAuth.Leido`); descarga tras un puerto de Aplicación por `Adaptadores/Red/ClienteHttp` (único sitio de red de los adaptadores; en Android, `PuenteRed`), en memoria, una vez por sesión; la UI solo pinta la textura. Nunca al registro.

## Tasks & Acceptance

**Execution:**
- [x] Puertos y servicio: cerrar sesión (con limpieza local) y borrar (reautenticar → documento → Auth), con errores y cancelación.
- [x] Adaptadores de Firebase y falsos.
- [x] Foto de Google en el avatar de la cápsula y del perfil, con la inicial de reserva.
- [x] `PantallaPerfil` + `EntradaPerfil` + hojas de cerrar sesión y borrar (dos pasos) según la maqueta; en `PantallaMapa`.
- [x] Textos `es-ES`, TalkBack, pruebas (matriz con falsos y panel del móvil) y capturas `perfil(-oscuro)`, `perfil-sin-cuenta`, `perfil-cerrar`, `perfil-borrar-1`, `perfil-borrar-2` y `perfil-200`.

**Acceptance Criteria:**
- Dada la reautenticación fallida o cancelada, cuando se intenta borrar, entonces no se ha borrado nada.
- Dadas las pruebas de la épica 3, cuando se ejecutan, entonces pasan todas.

## Implementation Notes

- Aplicación: `ICuentas.Confirmar(contrasena, ct)`/`Borrar(ct)`; `UsuarioCuenta` con `ConGoogle` y `Foto` (solo https); `ErroresCuenta.OtraCuenta`; `IAlmacen.Borrar(ruta)`/`OlvidarCopia()`; puerto `IDescargaFotos`. `ServicioCuentas`: `CerrarSesion` (Salir y luego `OlvidarCopia`, que si falla solo se registra), `BorrarCuenta` (confirmar → `DocumentosDe(uid)` con plazo `EsperaBorrado` 20 s → Auth; `Borrando`, `BorradoSinVuelta`, `ErrorBorrado`, `FallosBorrado`, `CancelarBorrado`, eventos `BorradoCambiado`/`CuentaBorrada`), `Foto` (bytes, una vez por sesión) y `FotoCambiada`.
- Adaptadores: `AccesoAuth` (`ReauthenticateAsync` con credencial de Google o `EmailAuthProvider`, `DeleteAsync`, `ConGoogle` por `ProviderData` «google.com», `PhotoUrl`), `CodigosAuth.DeConfirmar` (UserMismatch → OtraCuenta); `AccesoFirestore` (`DeleteAsync`, `TerminateAsync`+`ClearPersistenceAsync` y vuelve a poner los ajustes de la copia); falsos (`CuentasFalsas.ResponderConfirmar/ResponderBorrar`, `AlmacenEnMemoria.Borrados/CopiasOlvidadas/ResponderBorrar`). Foto: asmdef nuevo `Adaptadores/Fotos` (`DescargaFotosWeb`, pide `=s256-c`, 2 MB, 10 s) por `ClienteHttp` con `PeticionHttp.Binaria` (`RespuestaHttp.Datos`; en Android, `PuenteRed.datos`).
- UI: `PantallaPerfil` (vistas Perfil, CerrarSesion, Borrar, Confirmar; `EntradaPerfil` con `DeLaCuenta`; `FilaPerfil`), `PantallaMapaPerfil.cs` (parcial de `PantallaMapa`: `AbrirPerfil/CerrarPerfil`, `RegistrarEntradaPerfil`, toasts «Has cerrado la sesión»/«Tu cuenta se ha borrado», foto decodificada una vez en los dos avatares), hueco `hueco-perfil` bajo `hueco-cuenta`, glifos `Salir/Papelera/Aviso`, tokens `--color-peligro(-tinta/-suave)`, 29 textos `perfil.*`. El avatar abre siempre el perfil (ya no el toast «Has entrado como…»); «Entrar o crear cuenta» quita el perfil y abre la hoja. Los correos llevan un espacio de ancho cero tras la @ y los puntos para partirse al 200 %.
- Tras la revisión: si, ya borrando, falla la cuenta, vence el plazo del documento o cambia la sesión, se vuelve a escribir `usuarios/<uid>` con su tipo (`Restaurar`, misma forma que `Elegir`); `CerrarSesion` no quita la copia si `Salir` no ha cerrado la sesión; `AccesoFirestore.OlvidarCopia` solo repone los ajustes si se paró la instancia; fuera `cuenta.comoquien`.
- Decidido aquí: tras cerrar sesión o borrar se vuelve al mapa con un toast (no se queda el perfil sin cuenta); la sección «Ajustes de la app» de la maqueta sin cuenta no se pinta (llega con la 3.5b).
- Verificado (25/11/2026): pruebas de la épica 3 + `PruebasPerfil` 423/423; además `PruebasFiltro|PantallaMapa|GestosEnPanel|Compartir|Red|Capas|Textos|Buscador|Contraste` sin fallos; build de PC y captura `-solo Perfil,Cuenta,TipoDeCuenta` (30 imágenes, «mal 0» en todas). Sin probar en un móvil (Google de verdad, Firestore `ClearPersistence`, foto real).

## Spec Change Log

## Review Triage Log

Revisión 1 (25/11/2026; ciego, casos límite, huecos de verificación).

| # | Hallazgo | Veredicto | Ruta | Evidencia |
|---|----------|-----------|------|-----------|
| 1 | Falla Auth tras borrar `usuarios/<uid>`: cuenta viva sin tipo, vuelve «¿Cómo vas a usar…?» (ciego, casos límite, huecos) | medium | patch | `ServicioCuentas.Borrar` borra el documento y luego Auth sin restaurar nada; arreglo: volver a escribir el tipo conocido antes de dar el error, con prueba. |
| 2 | Plazo de 20 s agotado: el borrado queda en la cola de Firestore y ocurre luego (ciego, casos límite) | medium | patch | `ConPlazo` solo deja de esperar; misma restauración (escritura en cola tras el borrado) deja el documento al volver la red. |
| 3 | La escucha del tipo pone `Eligiendo` con el documento borrado mientras se borra (ciego) | low | rechazado | Transitorio: el perfil está delante y el tipo espera; el caso duradero es el 1, ya arreglado. |
| 4 | `Salir` falla (se traga la excepción) y aun así se quita la copia con la sesión abierta (casos límite, ciego) | low | patch | `CuentasFirebase.Salir` captura y `CerrarSesion` sigue; guarda trivial `if (Usuario != null) return`. |
| 5 | `cerrandoSesion` se pone a false antes de que llegue el cambio (casos límite) | false | rechazado | `Salir` → `Leer()` invoca `Cambiado` en el mismo hilo y al momento (`CuentasFirebase.cs:167`). |
| 6 | `OlvidarCopia` sin orden con un nuevo inicio de sesión (casos límite, ciego) | low | rechazado | Entrar otra vez pasa por el selector de Google o el formulario (segundos); terminar y limpiar tarda menos; arreglo no trivial. |
| 7 | `finally` de `AccesoFirestore.OlvidarCopia` toca los ajustes aunque `TerminateAsync` falle y tapa el error (casos límite, ciego) | low | patch | Ajustes solo si se terminó (bandera). |
| 8 | `DefaultInstance` tras terminar es la misma instancia (casos límite) | maybe-false (low) | rechazado | El SDK de Unity crea otra tras `TerminateAsync`; se vería en el móvil; solo low. |
| 9 | Límite de 2 MB tras leer todo; `PuenteRed` guarda texto y bytes de cada respuesta (casos límite, ciego) | low | rechazado | Fotos de Google de pocos KB y peticiones liberadas al acabar; arreglo no trivial. |
| 10 | Volver al paso 2 con la confirmación cancelada aún en curso ignora «Borrar» (casos límite) | low | rechazado | Ventana de milisegundos tras cancelar el selector; arreglo añade estado. |
| 11 | La sesión cambia entre borrar el documento y borrar Auth (casos límite, huecos) | low | patch | Comprobar el uid antes de `cuentas.Borrar`, línea trivial; y prueba de cambio de sesión al confirmar. |
| 12 | `OlvidarPerfil` destruye la textura que usa la cápsula (casos límite) | false | rechazado | Solo se llama al destruir `PantallaMapa` (`PantallaMapa.cs:698`), con el buscador también fuera. |
| 13 | No se limpia la credencial de Credential Manager al salir (ciego) | low | rechazado | `PuenteCuenta` no usa selección automática; el selector se enseña siempre. |
| 14 | Con correo y sin recordar la contraseña no hay «¿Olvidaste…?» en el paso 2 (ciego) | low | rechazado | Se puede salir y usar el de la entrada; no lo pide la intención. |
| 15 | La foto no se reintenta en la sesión (ciego) | false | rechazado | La intención dice «una vez por sesión». |
| 16 | La captura de PC no enseña una foto (ciego) | low | rechazado | Ya anotado para el móvil; se añade a `deferred-work`. |
| 17 | `DocumentosDe` no cubre lo que añadirá la 3.6 (ciego) | maybe-false (medium) | defer | Hoy no hay subcolecciones; la 3.6 debe añadirlas a `DocumentosDe`. |
| 18 | Memoria del TFG, CLAUDE.md y `deferred-work` sin actualizar (ciego) | false | rechazado | Se hace al presentar y al cerrar (paso 5); CLAUDE.md ya tocado. |
| 19 | Clave `CuentaComoQuien` y su texto quedan sin uso (ciego) | low | patch | Borrado directo si nada más la usa. |
| 20 | CTS sin `Dispose`; `GeometryChangedEvent` en cada texto (ciego) | low | rechazado | Mismo patrón que `HojaCuenta.cs:124`; pocas instancias. |
| 21 | `ConPlazo` sin prueba del borrado que llega antes del plazo (huecos) | medium | patch | Todas las pruebas usan tareas ya acabadas; añadir la pendiente que acaba bien. |
| 22 | Falla Auth tras el documento sin prueba (huecos) | medium | patch | Junto al 1. |
| 23 | `AlmacenFirestore.Borrar/OlvidarCopia` sin prueba; campos del falso sin usar (huecos) | medium | patch | `PruebasFirebase.cs:187-191`. |
| 24 | La prueba «NoSeQueda» no comprueba que la contraseña se vacíe (huecos) | medium | patch | Añadir `Contrasena.value == ""` tras atrás, cancelar y fallo. |
| 25 | Atrás con el borrado ya sin vuelta, sin prueba en la pantalla (huecos) | medium | patch | Solo el servicio lo prueba. |
| 26 | Descarga de la foto por `ClienteHttp` solo comprobada leyendo el código (huecos) | maybe-false (medium) | defer | Necesita red o un servidor local; se prueba en el móvil. |
| 27 | `Igual` con `ConGoogle`/`Foto` sin prueba (huecos) | low | patch | Una prueba pequeña en Firebase. |

## Verification

**Commands:**
- Solo las pruebas de la épica 3 (pruebas por épica, CLAUDE.md): `-testFilter "PruebasCuentas|PruebasTipoCuenta|PruebasBienvenida|PruebasFirebase|PruebasArranque|PruebasPerfil"`; nada de suite entera ni APK (eso, al cerrar la épica).
- `CompilarPcPruebas` y captura con `-solo` de sus grupos (los nuevos del perfil); sin errores ni cortes.
