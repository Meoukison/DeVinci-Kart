# DeVinci Kart - convertit les modèles d'objets de Modeles_Objets/ en .glb pour Unity.
# Lancé par Unity (menu DeVinci Kart > Objets) :  blender -b --factory-startup -P objets.py -- <dossier_source> <dossier_sortie>
import bpy, sys, os
from mathutils import Vector
args = sys.argv[sys.argv.index("--") + 1:]
SRC, DST = args[0], args[1]
NAMES = ["Mushroom", "Star", "GreenShell", "Banana", "GoldenMushroom"]
os.makedirs(DST, exist_ok=True)

def clear():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)

def load(path):
    ext = os.path.splitext(path)[1].lower()
    if ext == ".stl":
        try: bpy.ops.wm.stl_import(filepath=path)
        except AttributeError: bpy.ops.import_mesh.stl(filepath=path)
    elif ext == ".obj":
        try: bpy.ops.wm.obj_import(filepath=path)
        except AttributeError: bpy.ops.import_scene.obj(filepath=path)
    elif ext == ".fbx": bpy.ops.import_scene.fbx(filepath=path)
    elif ext in (".glb", ".gltf"): bpy.ops.import_scene.gltf(filepath=path)
    else: return False
    return True

done = []
for name in NAMES:
    files = [f for f in os.listdir(SRC) if os.path.splitext(f)[0].lower() == name.lower()]
    if not files: continue
    clear()
    if not load(os.path.join(SRC, files[0])): print("Format non pris en charge :", files[0]); continue
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if not meshes: continue
    # centre et taille 1 m (Unity remet à l'échelle de toute façon)
    pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center, size = (lo + hi) / 2, max(hi - lo)
    k = 1.0 / size if size > 0 else 1.0
    for o in meshes:
        if o.parent is None:
            o.location = (o.location - center) * k
            o.scale = o.scale * k
    # maillages imprimés souvent très denses : on allège au-delà de 40 000 faces
    for o in meshes:
        faces = len(o.data.polygons)
        if faces > 40000:
            mod = o.modifiers.new("Allege", 'DECIMATE'); mod.ratio = 40000 / faces
        for p in o.data.polygons: p.use_smooth = True
    bpy.ops.object.select_all(action='SELECT')
    out = os.path.join(DST, name + ".glb")
    bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_apply=True)
    done.append(name)
print("Objets convertis :", ", ".join(done) if done else "aucun (dossier vide ?)")
