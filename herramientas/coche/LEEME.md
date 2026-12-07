# Render del coche

Desde la raíz del repositorio, en PowerShell:

```powershell
& 'C:/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe' -b herramientas/coche/CochePriceMap.blend --python herramientas/coche/renderizar.py
```

El script `renderizar.py` usa Blender y su numpy, sin PIL.
Lee la copia del modelo y no la guarda. El único temporal es `.fotograma.png` en
esta carpeta, que se elimina tras cada vista.

Resultado: `unity/PriceMap/Assets/UI/Resources/CocheAtlas.png`, 3072 × 1536 RGBA,
72 rumbos cada 5°, en filas de 12 desde arriba. Rumbo 0 hacia arriba, 90 a la derecha.
Cada celda mide 256 × 256; el borde claro y la sombra ya están en la imagen.
Mantener el `.meta`: sin compresión, sin mipmaps, sin escalado NPOT, máximo 4096.
La textura ocupa aproximadamente 18 MiB en memoria sin compresión.
