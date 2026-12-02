# Firebase de PriceMap

PriceMap no tiene servidor propio: usa Firebase en el plan gratuito (Spark), solo **Authentication** (Google, y correo y contraseña) y **Cloud Firestore**. Las reglas de esta carpeta son lo que protege los datos.

## Qué hay

- `firestore.rules`: reglas de seguridad. Solo se abren `usuarios/<uid>`, sus subcolecciones con nombre (`favoritos`, `visitas`, `aportes`) y los aportes públicos descritos abajo. Ya no existe el comodín: los permisos se suman y permitiría saltarse la inmutabilidad (AD-6). Las subcolecciones desconocidas y anidadas quedan denegadas.
  - **Tipo de cuenta (historia 3.4).** `usuarios/<uid>` se crea con `tipo` (`cliente` o `negocio`) y `creado` (la hora del servidor); un cliente, con `monedas` y `xp` a 0 (o sin ellos); un negocio, sin `monedas` ni `xp`. Al actualizar no pueden cambiar `tipo` ni `creado`; `monedas` y `xp` solo suben con una recompensa (4.11) y las monedas solo bajan con una compra de la tienda; los demás campos sí. `esCliente()` y `esNegocio()` leen el tipo de quien pide, para las reglas de las épicas 4 y 7.
  - **Visitas (4.1):** `usuarios/<uid>/visitas/<lugarId>_<AAAAMMDD>`, privadas del dueño. Solo un cliente las crea, con `lugarId`, `creado` (hora del servidor), `aporteHecho: false` y `estado` (`nueva`, `pendiente`, `respondida` o `descartada`), sin `aporteId`. La fecha del id es UTC: hoy, o ayer solo antes de las 03:00 UTC. Solo pueden cambiar el estado y el consumo autorizado.
  - **Aportes (4.1):** `lugares/<lugarId>/aportes/<aporteId>` es público incluso sin sesión; `usuarios/<uid>/aportes/<aporteId>` solo lo lee su dueño. Comparten un id aleatorio de exactamente 20 alfanuméricos (`^[A-Za-z0-9]{20}$`). El público contiene exclusivamente `lugarId`, `conceptoId`, `forma`, `creado` y los importes; nunca uid, visita ni otro dato del autor. La copia privada añade solo `visitaId`. Los identificadores de lugar y concepto cumplen `^[a-z0-9-]{1,60}$`; no se exige un documento de lugar porque viven en el JSON de la app.
  - **Valores:** `fijo` lleva solo `importeCent`; `rango`, `minCent` y `maxCent` mayor que el mínimo; `desde`, `minCent` y `maxCent: null`. Los céntimos son enteros positivos de hasta 10.000.000 (100.000 €). `creado` es la hora del servidor. No se admiten campos extra ni modificaciones posteriores.
  - **Un aporte por visita (decisión 3):** el lote crea público y copia privada idénticos (salvo `visitaId`) y actualiza la visita con `{aporteHecho: true, aporteId}`. Ambas copias deben ser nuevas. La visita propia debe pertenecer al mismo lugar, tener menos de 7 días y estar sin gastar antes del lote. `getAfter(visita).aporteId` debe coincidir con el aporte: dos parejas no pueden gastar una misma visita. Después no cambian ni `aporteHecho` ni `aporteId`. Un lote sincronizado tras los 7 días se rechaza; la 4.9 gestionará ese caso.
  - **Borrar cuenta (decisión 2):** solo el dueño puede borrar visitas y copias privadas, y únicamente cuando `usuarios/<uid>` ya no existe. El aporte público nunca se borra. La 4.2 debe ampliar `ServicioCuentas.DocumentosDe` y borrar el documento del usuario antes de esas subcolecciones; Unity no se modifica en la 4.1. Monedas y XP siguen bloqueados hasta la 4.11.
  - **Tienda (5.1):** una compra cambia solo `monedas` (resta el precio exacto del catálogo, sin bajar de 0) y añade una clave nueva a `compras` (id → hora del servidor); `compras` solo crece y no se crea con el usuario, ni `equipados`. `equipados` es un mapa con `posicion` y `ruta`, cada una con la clásica o un id de su tipo que esté en `compras`. Solo un cliente. El catálogo se repite en `compraValida` y `equipadosValidos` (lo comprueba `PruebasTienda`).
  - **Resquicio conocido (decisión 4):** el dueño puede borrar su documento (historia 3.5, RGPD) y recrearlo con otro tipo, perdiendo monedas, XP y compras. También puede borrar el documento y la visita y recrearlos para volver a aportar. Se acepta: un cliente trucado ya puede fingir la visita; lo frenarán la 4.10 y la reputación. Las reglas no verifican físicamente la llegada. Si algún día se necesita impedir la recreación, hará falta un registro aparte que no se pueda borrar.
- `firebase.json`: dónde están las reglas y cómo arranca el emulador.
- `.firebaserc`: el proyecto de Firebase (`pricemap-98f78`).
- `pruebas/`: pruebas de las reglas con el emulador de Firestore.
- `descargar-sdk.ps1`: descarga el SDK de Firebase para Unity.

## Descargar el SDK de Unity

La app usa el Firebase Unity SDK 14.1.0 (Auth y Firestore) y EDM4U 1.2.190 (sus dependencias de Android). Son unos 80 MB en archivos `.tgz` y no se suben. **Antes de abrir el proyecto de Unity por primera vez**, en la raíz del repositorio:

```
powershell -NoProfile -ExecutionPolicy Bypass -File firebase/descargar-sdk.ps1
```

Los deja en `unity/PriceMap/Packages/Firebase` (allí los busca `Packages/manifest.json`) y comprueba su huella SHA-256. Sin ellos, Unity no abre el proyecto: dice `com.google.firebase.app: The file […\Packages\Firebase\…tgz…] cannot be found` (y lo mismo con los otros tres). Para cambiar de versión hay que cambiar a la vez `manifest.json` y la versión y la huella del script (`PruebasFirebase` compara las versiones; la huella la comprueba el script al bajarlos).

Al compilar la APK, EDM4U escribe las dependencias de Android en `Assets/Plugins/Android/mainTemplate.gradle` y `settingsTemplate.gradle`, y copia las bibliotecas del SDK a `Assets/GeneratedLocalRepo` (no se sube). Esos dos `.gradle` sí se suben; al cambiar de versión de Unity hay que volver a crearlos (Player Settings → Publishing Settings). Los ajustes de EDM4U, sin ventanas, están en `ProjectSettings/GvhProjectSettings.xml`. El SDK trae también Analytics: `PrivacidadFirebaseAndroid` lo deja desactivado y le quita los permisos de publicidad.

## Probar las reglas

Hace falta Node (24.12 o posterior) y Java 21 o posterior.

```
cd firebase/pruebas
npm ci
npm test
```

- La primera vez se descarga el emulador, así que hace falta internet.
- Las pruebas usan un proyecto ficticio (`demo-pricemap`): no hay que iniciar sesión y nunca tocan el proyecto real.
- Los avisos `PERMISSION_DENIED` son normales: son las escrituras que deben denegarse. Lo que cuenta es el resumen final: `fail 0` y, además, `pass` igual a `tests` y mayor que 1 (con `fail 0` a secas puede que no se haya ejecutado ninguna).
- El emulador usa el puerto 8080. Si está ocupado, cierra lo que lo use o cambia el puerto en `firebase.json`.

## Publicar las reglas

Cambiar `firestore.rules` no cambia nada en Firebase hasta que se publica. Antes, pasa las pruebas. Después, de una de estas dos formas:

- **En la consola:** [console.firebase.google.com](https://console.firebase.google.com) → proyecto `pricemap-98f78` → Firestore → Reglas → pegar el contenido de `firestore.rules` → Publicar.
- **Con la línea de comandos**, desde `firebase/pruebas` (después de `npm ci`):

```
npx firebase login
npx firebase deploy --config ../firebase.json --project pricemap-98f78 --only firestore:rules
```

## `google-services.json` va aparte

El repositorio es público, así que la configuración de la app no se sube (está en `.gitignore`). Para montar el proyecto, descárgala de la consola (Configuración del proyecto → Tus apps → app Android `com.pricemap.app`) y déjala en `unity/PriceMap/Assets/google-services.json`. Lo que se genera a partir de ella tampoco se sube. Sin ella, la app compila y funciona, pero sin cuenta ni servidor.

La clave de API que lleva el archivo también va dentro de cada APK: no es secreta, y lo que protege los datos son las reglas. Aun así, conviene limitarla en Google Cloud (APIs y servicios → Credenciales) a la app `com.pricemap.app` con su huella SHA-1.

Si se firma la app con otra clave (otro ordenador u otro almacén de claves), hay que añadir su huella SHA-1 en esa misma página y volver a descargar el archivo, o la entrada con Google no funcionará.

## Entrar con Google o con correo

En la consola de Firebase, Authentication → Método de acceso, el proveedor **Google** debe estar activado, y en la app Android debe estar la huella SHA-1 con la que se firma la APK. Si falta la huella, Google rechaza la entrada y la app dice «No se pudo iniciar sesión». Si la clave de API está limitada y falla con «Requests from this Android client application are blocked», hay que quitar ese límite.

Para entrar con correo, en esa misma página debe estar activado **Correo electrónico/contraseña** (sin el enlace por correo); si no, la app dice que no se pudo entrar o crear la cuenta. Las contraseñas las guarda Firebase. Conviene dejar activada la protección contra la enumeración de correos (Authentication → Configuración), para que no se sepa qué correos tienen cuenta. Si se pone una política de contraseñas más estricta que 8 caracteres, hay que cambiar el texto de la app.

## Contactos y reclamaciones (8.1a)

El administrador mantiene `sembrar/contactos.json` y ejecuta el script descrito en
[sembrar/LEEME.md](sembrar/LEEME.md). Instalar sus dependencias con
`npm ci --prefix ../sembrar` desde `pruebas` antes de ejecutar la suite ampliada.
La app solo puede obtener un contacto concreto con sesión; no puede listar ni
escribir `contactosLugares`.

Las reclamaciones viven en `propiedad/<lugarId>` con exactamente `uid`, `estado`
(`pendiente` o `verificada`) y `creado` (hora del servidor al crear). Solo un negocio
puede reclamar; la verificación exige correo de Auth verificado y coincidente con
el contacto público, ignorando las mayúsculas del correo de Auth. Solo el dueño
puede promocionar pendiente a verificada, conservando uid y creado, o borrar la
reclamación (incluso después de borrar su perfil). Con sesión se permite obtener
una reclamación concreta, pero nunca listar la colección.

Para aprobación manual: consola Firebase → proyecto → Firestore → Datos →
`propiedad` → id del lugar. Comprobar por medios externos que el solicitante (`uid`)
es el dueño y cambiar únicamente `estado` de `pendiente` a `verificada`, conservando
`uid` y `creado`. No hace falta inventar un contacto público. La consola usa los
permisos del administrador. Las pantallas, el enlace de verificación y el borrado
desde la app corresponden a 8.1b. Publicar las reglas sigue siendo un paso aparte.
