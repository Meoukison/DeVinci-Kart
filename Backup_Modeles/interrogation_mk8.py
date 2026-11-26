import sys, numpy as np, trimesh
from matplotlib.textpath import TextPath
from matplotlib.font_manager import FontProperties
from shapely.geometry import Polygon
from shapely.ops import unary_union
from trimesh.visual.material import PBRMaterial
tp = TextPath((0, 0), "?", size=1, prop=FontProperties(family="DejaVu Sans", weight="bold"))

def flatten(path, steps=14):
    out, cur, V, C, i = [], [], path.vertices, path.codes, 0
    while i < len(C):
        c = C[i]
        if c == 1:
            if len(cur) > 3: out.append(cur)
            cur = [V[i]]; i += 1
        elif c == 2: cur.append(V[i]); i += 1
        elif c == 3:
            p0, p1, p2 = cur[-1], V[i], V[i + 1]
            for t in np.linspace(0, 1, steps)[1:]: cur.append((1-t)**2*p0 + 2*(1-t)*t*p1 + t*t*p2)
            i += 2
        elif c == 4:
            p0, p1, p2, p3 = cur[-1], V[i], V[i + 1], V[i + 2]
            for t in np.linspace(0, 1, steps)[1:]: cur.append((1-t)**3*p0 + 3*(1-t)**2*t*p1 + 3*(1-t)*t*t*p2 + t**3*p3)
            i += 3
        else: i += 1
    if len(cur) > 3: out.append(cur)
    return [np.array(o) for o in out]
polys = [Polygon(p) for p in flatten(tp)]
shape = unary_union([p.buffer(0) for p in polys])
geoms = list(shape.geoms) if hasattr(shape, 'geoms') else [shape]
meshes = []
for g in geoms:
    g = g.simplify(0.0015)
    m = trimesh.creation.extrude_polygon(g, height=0.22)
    meshes.append(m)
m = trimesh.util.concatenate(meshes)
lo, hi = m.bounds; m.apply_translation(-(lo + hi) / 2); m.apply_scale(1 / (hi - lo)[1])   # hauteur = 1
m.visual = trimesh.visual.TextureVisuals(material=PBRMaterial(name="Interrogation", baseColorFactor=[1, 1, 1, 1]))
print(len(geoms), "parties", len(m.faces), "faces", m.bounds.round(3).tolist(), "volume", round(m.volume, 4))
sc = trimesh.Scene(); sc.add_geometry(m, node_name="Interrogation", geom_name="Interrogation")
sc.export(sys.argv[1], include_normals=True)
