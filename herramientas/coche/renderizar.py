"""Blender -b CochePriceMap.blend --python renderizar.py. No guarda el modelo.
Atlas RGBA: 12 columnas x 6 filas, 256 px por rumbo; filas desde arriba.
"""
import bpy, math, mathutils, numpy as np, pathlib, struct, zlib

raiz = pathlib.Path(__file__).resolve().parents[2]
salida = raiz / 'unity/PriceMap/Assets/UI/Resources/CocheAtlas.png'
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.samples = 16
sc.render.film_transparent = True
sc.render.resolution_x = sc.render.resolution_y = 256
sc.render.resolution_percentage = 100
sc.view_settings.view_transform = 'Standard'
w = sc.world or bpy.data.worlds.new('mundo'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (1,1,1,1)
w.node_tree.nodes['Background'].inputs[1].default_value = .5
for o in sc.objects:
    if o.type == 'LIGHT': o.hide_render = True
sol = bpy.data.lights.new('sol', 'SUN'); sol.energy = 2.8
obj = bpy.data.objects.new('sol', sol); sc.collection.objects.link(obj)
obj.rotation_euler = (math.radians(30), math.radians(-30), 0)
centro = mathutils.Vector((0,.325,.2))
piv = bpy.data.objects.new('pivote', None); sc.collection.objects.link(piv); piv.location = centro
bpy.context.view_layer.update()
for o in list(sc.objects):
    if o.type == 'MESH' and o.parent is None:
        o.parent = piv; o.matrix_parent_inverse = piv.matrix_world.inverted()
cam = bpy.data.cameras.new('camara'); cam.type = 'ORTHO'; cam.ortho_scale = 5.1
co = bpy.data.objects.new('camara', cam); sc.collection.objects.link(co); sc.camera = co
co.location = centro + mathutils.Vector((0,-math.sqrt(.5),math.sqrt(.5))) * 20
co.rotation_euler = (math.radians(45),0,0)
atlas = np.zeros((1536,3072,4), dtype=np.uint8)
y,x = np.mgrid[:256,:256]
largo = 256 * .847
radio = .56 * largo
distancia = np.sqrt(((x-128)/radio)**2 + ((y-138)/(radio*.72))**2)
sombra = .4 * np.maximum(0, 1-distancia)
for i in range(72):
    piv.rotation_euler = (0,0,math.radians(180-5*i))
    # Render Result no expone píxeles en todas las versiones: PNG temporal dentro del repositorio.
    temporal = raiz / 'herramientas/coche/.fotograma.png'
    sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
    sc.render.filepath = str(temporal); bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(str(temporal), check_existing=False)
    rgba = np.array(im.pixels[:], dtype=np.float32).reshape(256,256,4)[::-1].copy()
    bpy.data.images.remove(im); temporal.unlink()
    alfa = rgba[:,:,3]
    borde = alfa.copy()
    for dy in range(-3,4):
        for dx in range(-3,4):
            if dx*dx+dy*dy <= 9: borde = np.maximum(borde, np.roll(alfa,(dy,dx),(0,1)))
    a = borde + sombra*(1-borde)
    rgb = np.ones_like(rgba[:,:,:3]) * borde[:,:,None]
    rgb = rgba[:,:,:3]*alfa[:,:,None] + rgb*(1-alfa[:,:,None])
    rgb /= np.maximum(a[:,:,None], 1e-8)
    frame = np.concatenate((rgb,a[:,:,None]),axis=2)
    atlas[(i//12)*256:(i//12+1)*256,(i%12)*256:(i%12+1)*256] = np.clip(frame*255+.5,0,255).astype(np.uint8)
def chunk(tipo, datos):
    return struct.pack('>I',len(datos))+tipo+datos+struct.pack('>I',zlib.crc32(tipo+datos))
salida.parent.mkdir(parents=True,exist_ok=True)
raw = b''.join(b'\0'+fila.tobytes() for fila in atlas)
salida.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',3072,1536,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b''))
