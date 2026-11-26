# DeVinci Kart - Cadeau (remplace les boîtes à objets) : cristal à facettes bleu DeVinci,
# anneau doré incliné et cœur lumineux. Modèle original, créé pour le projet.
# Lancer : Blender > Scripting > Ouvrir ce fichier > Run Script (ou : blender -b -P cadeau.py)
import bpy, bmesh, math
DST = r"C:\Users\harro\DeVinci Kart\Assets\Resources\Cadeaux\Cadeau.glb"

# Travaille dans une NOUVELLE scène : la scène ouverte n'est pas touchée.
if bpy.context.window:
    scene = bpy.data.scenes.new("Cadeau_DeVinciKart"); bpy.context.window.scene = scene
else:   # mode arrière-plan (blender -b) : on vide la scène de départ
    scene = bpy.context.scene
    for o in list(scene.objects): bpy.data.objects.remove(o, do_unlink=True)

def mat(name, color, metallic=0., rough=.4, emit=None, strength=0., alpha=1.):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = strength
    if alpha < 1:
        b.inputs["Alpha"].default_value = alpha
        try: m.blend_method = 'BLEND'
        except Exception: pass
    return m

crystal_mat = mat("Cadeau_Cristal", (0.10, 0.55, 1.0), metallic=.1, rough=.08, emit=(0.15, 0.6, 1.0), strength=1.2, alpha=.82)
gold_mat    = mat("Cadeau_Or", (1.0, 0.72, 0.18), metallic=1., rough=.25)
core_mat    = mat("Cadeau_Coeur", (1, 1, 1), emit=(1.0, 0.95, 0.7), strength=6.)
spark_mat   = mat("Cadeau_Eclat", (1, 1, 1), emit=(0.7, 0.95, 1.0), strength=4.)

def obj_from_bm(name, bm, material):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = False
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o)
    me.materials.append(material); return o

# 1. Cristal : double pyramide à 8 pans avec une ceinture (forme de gemme taillée)
bm = bmesh.new()
n = 8; top = bm.verts.new((0, 0, .62)); bot = bm.verts.new((0, 0, -.62))
up  = [bm.verts.new((.42*math.cos(2*math.pi*i/n), .42*math.sin(2*math.pi*i/n), .16)) for i in range(n)]
low = [bm.verts.new((.46*math.cos(2*math.pi*(i+.5)/n), .46*math.sin(2*math.pi*(i+.5)/n), -.04)) for i in range(n)]
for i in range(n):
    j = (i + 1) % n
    bm.faces.new((top, up[i], up[j]))
    bm.faces.new((up[i], low[i], up[j]))
    bm.faces.new((up[j], low[i], low[j]))
    bm.faces.new((low[i], bot, low[j]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
crystal = obj_from_bm("Cristal", bm, crystal_mat)

# 2. Cœur lumineux (petite sphère facettée)
bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=.17)
core = obj_from_bm("Coeur", bm, core_mat)

# 3. Anneau doré incliné
bpy.ops.mesh.primitive_torus_add(major_radius=.68, minor_radius=.045, major_segments=48, minor_segments=10)
ring = bpy.context.active_object; ring.name = "Anneau"; ring.data.materials.append(gold_mat)
ring.rotation_euler = (math.radians(70), math.radians(12), 0)

# 4. Quatre petits éclats autour
for k in range(4):
    a = k * math.pi / 2 + math.pi / 4
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=.06, location=(.78*math.cos(a), .78*math.sin(a), .25*math.sin(2*a)))
    s = bpy.context.active_object; s.name = f"Eclat_{k}"; s.data.materials.append(spark_mat)
    s.scale = (1, 1, 1.8)

# Tout sous un parent, centré à l'origine
root = bpy.data.objects.new("Cadeau", None); scene.collection.objects.link(root)
for o in list(scene.objects):
    if o is not root: o.parent = root

for o in scene.objects: o.select_set(True)
bpy.ops.export_scene.gltf(filepath=DST, export_format='GLB', use_selection=True, export_apply=True)
print("Cadeau exporté :", DST)
