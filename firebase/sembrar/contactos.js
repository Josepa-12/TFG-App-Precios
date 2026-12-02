'use strict';
const { readFileSync } = require('node:fs');

// Sin Firebase ni efectos: validar toda la tabla antes de devolver cualquier escritura.
function validarContactos(texto, lugares) {
  let tabla;
  try { tabla = JSON.parse(texto); }
  catch (error) { throw new Error(`contactos.json: JSON inválido: ${error.message}`); }
  if (!tabla || Array.isArray(tabla) || typeof tabla !== 'object')
    throw new Error('contactos.json, línea 1: se esperaba un objeto { "id": "correo" }');
  const ids = new Set(lugares.lugares.map(lugar => lugar.id));
  // Localiza claves incluso si el JSON usa escapes Unicode.
  const claves = [...texto.matchAll(/"((?:[^"\\]|\\.)*)"\s*:/g)];
  const vistos = new Set();
  for (const clave of claves) {
    const id = JSON.parse(`"${clave[1]}"`);
    const linea = texto.slice(0, clave.index).split('\n').length;
    const fallo = mensaje => { throw new Error(`contactos.json, línea ${linea} (${id}): ${mensaje}`); };
    if (vistos.has(id)) fallo('id duplicado');
    vistos.add(id);
    if (!ids.has(id)) fallo('id desconocido en lugares.json');
    const email = tabla[id];
    if (typeof email !== 'string' || email.length > 254
        || !/^[A-Za-z0-9!#$%&'*+/=?^_`{|}~.-]+@[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?(?:\.[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?)+$/.test(email)
        || email.split('@')[0].length > 64 || email.startsWith('.')
        || email.includes('..') || email.includes('.@')) fallo('correo inválido');
  }
  return Object.entries(tabla).map(([id, email]) => ({ id, email: email.toLowerCase() }));
}

function leerContactos(rutaContactos, rutaLugares) {
  return validarContactos(readFileSync(rutaContactos, 'utf8'), JSON.parse(readFileSync(rutaLugares, 'utf8')));
}
module.exports = { validarContactos, leerContactos };
