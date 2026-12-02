'use strict';
const { resolve } = require('node:path');
const { leerContactos } = require('./contactos');

async function sembrar(rutaContactos = resolve(__dirname, 'contactos.json')) {
  const contactos = leerContactos(rutaContactos,
    resolve(__dirname, '../../unity/PriceMap/Assets/Datos/Resources/lugares.json'));
  if (!contactos.length) return 0;
  const { initializeApp, applicationDefault, deleteApp } = require('firebase-admin/app');
  const { getFirestore } = require('firebase-admin/firestore');
  const projectId = process.env.GCLOUD_PROJECT || process.env.GOOGLE_CLOUD_PROJECT;
  if (!projectId) throw new Error('Define GCLOUD_PROJECT con el proyecto de destino.');
  const app = initializeApp(process.env.FIRESTORE_EMULATOR_HOST
    ? { projectId } : { projectId, credential: applicationDefault() });
  try {
    const db = getFirestore(app);
    for (let inicio = 0; inicio < contactos.length; inicio += 500) {
      const lote = db.batch();
      for (const { id, email } of contactos.slice(inicio, inicio + 500))
        lote.set(db.collection('contactosLugares').doc(id), { email });
      await lote.commit();
    }
    return contactos.length;
  } finally { await deleteApp(app); }
}
if (require.main === module) sembrar(process.argv[2]).then(
  cantidad => console.log(`Contactos sembrados: ${cantidad}`),
  error => { console.error(error.message); process.exitCode = 1; });
module.exports = { sembrar };
