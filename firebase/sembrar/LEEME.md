# Sembrar los contactos públicos

Node >= 24.12. Desde esta carpeta, ejecutar `npm ci`.
`contactos.json` empieza vacío (`{}`). Rellenar a mano con el correo público
comprobado en la web del establecimiento o en OpenStreetMap, una entrada por línea:

```json
{
  "id-del-lugar": "Info@Local.es"
}
```

Sustituir el id del ejemplo por uno de `lugares[].id` en
`unity/PriceMap/Assets/Datos/Resources/lugares.json`. No se modifica ese archivo.
El script valida toda la tabla antes de escribir: ids existentes, sin duplicados,
correos con dominio válido, sin espacios. Los errores de entrada indican la línea.
Guarda el correo en minúsculas mediante `set({email})`, sin campos adicionales.
Repetirlo deja los mismos documentos. Una tabla vacía no escribe nada.
No elimina contactos existentes que se hayan retirado de la tabla: para retirar uno,
el administrador debe borrar su documento en la consola. Los locales que nunca se
han sembrado quedan sin contacto y requieren aprobación manual.

## Emulador (PowerShell)

Arrancar el emulador desde `firebase/pruebas`:
`npx firebase emulators:start --config ../firebase.json --project demo-pricemap --only firestore`.
En otra terminal, desde esta carpeta:

```powershell
$env:FIRESTORE_EMULATOR_HOST = '127.0.0.1:8080'
$env:GCLOUD_PROJECT = 'demo-pricemap'
npm start
```

También se admite `node sembrar.js C:\ruta\contactos-prueba.json`.
Las rutas predeterminadas no dependen de la carpeta de ejecución.

## Proyecto real (administrador)

Guardar la clave de cuenta de servicio **fuera del repositorio**. Nunca añadir
credenciales a git ni a `contactos.json`. Se usan credenciales predeterminadas de
Google (ADC); el administrador necesita permiso de escritura en Firestore.

```powershell
Remove-Item Env:FIRESTORE_EMULATOR_HOST -ErrorAction SilentlyContinue
$env:GCLOUD_PROJECT = 'pricemap-98f78'
$env:GOOGLE_APPLICATION_CREDENTIALS = 'C:\credenciales\administrador.json'
npm start
```

Revisar el proyecto y la tabla antes de ejecutar. Un fallo de validación no escribe
nada; un fallo de red puede dejar lotes ya escritos (hasta 500 por lote). Se puede
repetir tras corregirlo. El Admin SDK no está sujeto a las reglas de la app.

## Pruebas

Después de `npm ci` aquí y en `../pruebas`, ejecutar `npm test` en `../pruebas`.
Incluye validación y dos ejecuciones reales del sembrado contra `demo-pricemap`, además
de comprobar que una tabla inválida no cambia los contactos.
