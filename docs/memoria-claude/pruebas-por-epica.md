---
name: pruebas-por-epica
description: "durante una épica solo se ejecutan las pruebas de esa épica; la suite entera, APK y captura completa al cerrar la épica"
metadata:
  node_type: memory
  type: feedback
  originSessionId: b43aee49-eade-4f6e-a0c0-465c50347732
  modified: 2026-11-25T11:45:10.679Z
---

Durante una épica, cada historia ejecuta solo las pruebas EditMode de esa épica (`-testFilter` con sus clases), y lo mismo los subagentes de implementación y arreglos. La suite entera (~1.870), la APK y la captura completa de PC se hacen al cerrar la épica. `npm test` de reglas solo si se toca `firebase/`.

**Why:** el usuario (25/11/2026) vio que cada historia gastaba muchos tokens y tiempo repitiendo pruebas de cosas probadas decenas de veces.

**How to apply:** escribirlo en la sección Verification de cada spec («solo `-testFilter` de la épica; nada de suite entera, APK ni captura completa salvo al cerrar la épica») para que los subagentes no la lancen; la captura de la historia sigue siendo necesaria para la página de capturas ([[captura-al-cerrar-historia]]). No es saltarse pasos de BMAD ([[bmad-sin-saltar-pasos]]): las revisiones siguen todas.
