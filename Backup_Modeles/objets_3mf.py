# Génère les .glb colorés des objets DeVinci Kart à partir du 3MF (repère Z-haut, mm).
import pickle, sys, os, numpy as np, trimesh
from trimesh.visual.material import PBRMaterial

src, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
d = pickle.load(open(src, 'rb'))

def to_gltf(V):
    # 3MF Z-haut -> glTF Y-haut ; l'avant du modèle (côté -Y en 3MF) part vers -Z glTF (face au pilote dans Unity)
    return np.c_[V[:, 0], V[:, 2], V[:, 1]]

def normalize(V):
    lo, hi = V.min(0), V.max(0)
    c = (lo + hi) / 2
    return (V - c) / (hi - lo).max()

def rgb(h):
    h = h.lstrip('#'); return [int(h[i:i+2], 16) / 255 for i in (0, 2, 4)]

def mat(name, color, metal=0.0, rough=0.5, emissive=None):
    return PBRMaterial(name=name, baseColorFactor=rgb(color) + [1.0], metallicFactor=metal,
                       roughnessFactor=rough, emissiveFactor=emissive, doubleSided=False)

def split(V, T, labels, mats):
    """Un maillage par couleur (sommets dupliqués par face : rendu facetté low-poly)."""
    parts = []
    for lab, m in mats.items():
        sel = T[labels == lab]
        if len(sel) == 0: continue
        tri = V[sel].reshape(-1, 3)
        faces = np.arange(len(tri)).reshape(-1, 3)
        mesh = trimesh.Trimesh(tri, faces, process=False)
        mesh.visual = trimesh.visual.TextureVisuals(material=m)
        parts.append((lab, mesh))
    return parts

def raycast(V, T, origin, direction):
    """Premier impact rayon / maillage (Möller–Trumbore vectorisé)."""
    a, b, c = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    e1, e2 = b - a, c - a
    p = np.cross(direction, e2); det = (e1 * p).sum(1)
    ok = np.abs(det) > 1e-12
    inv = np.where(ok, 1 / np.where(ok, det, 1), 0)
    s = origin - a; u = (s * p).sum(1) * inv
    q = np.cross(s, e1); v = (direction * q).sum(1) * inv
    t = (e2 * q).sum(1) * inv
    hit = ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0)
    if not hit.any(): return None, None
    i = np.argmin(np.where(hit, t, np.inf))
    n = np.cross(e1[i], e2[i]); n /= np.linalg.norm(n)
    if np.dot(n, direction) > 0: n = -n
    return origin + direction * t[i], n

def eye(V, T, x, y, size, m, depth=-1.0):
    """Œil noir (ellipsoïde) posé sur la surface, vu depuis l'avant (-Z)."""
    o = np.array([x, y, -5.0]); hit, n = raycast(V, T, o, np.array([0, 0, 1.0]))
    if hit is None: return None
    e = trimesh.creation.icosphere(subdivisions=2, radius=1.0)
    e.apply_scale([size * .42, size, size * .3])
    e.apply_translation(hit + n * size * .05)
    e.visual = trimesh.visual.TextureVisuals(material=m)
    return e

def face_data(V, T):
    tri = V[T]; cen = tri.mean(1)
    n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
    return cen, n

def export(name, parts, extra=()):
    sc = trimesh.Scene()
    for lab, m in parts: sc.add_geometry(m, node_name=f"{name}_{lab}", geom_name=f"{name}_{lab}")
    for i, e in enumerate(extra):
        if e is not None: sc.add_geometry(e, node_name=f"{name}_oeil{i}", geom_name=f"{name}_oeil{i}")
    path = os.path.join(out, name + ".glb")
    sc.export(path, include_normals=True)
    print(name, sum(len(m.faces) for _, m in parts), "faces ->", path)

BLACK = mat("Noir", "#111111", rough=.15)

def mushroom(V, T, cap, spot, stem, under, name, metal=0.0, crown=None, stem_r=.62, stem_h=.42):
    cen, n = face_data(V, T)
    y = cen[:, 1]; r = np.hypot(cen[:, 0], cen[:, 2])
    ymin, ymax = V[:, 1].min(), V[:, 1].max(); h = (y - ymin) / (ymax - ymin)
    rmax = np.hypot(V[:, 0], V[:, 2]).max()
    lab = np.full(len(T), 'chapeau', dtype=object)
    # pied : bas et étroit ; dessous du chapeau : faces tournées vers le bas
    stem_mask = (r < stem_r * rmax) & (h < stem_h) & (n[:, 1] > -.35)
    lab[stem_mask] = 'pied'
    lab[(~stem_mask) & (n[:, 1] < -.35)] = 'dessous'
    # taches : directions depuis le centre du chapeau
    cc = np.array([0, ymin + .62 * (ymax - ymin), 0])
    dirs = cen - cc; dirs /= np.linalg.norm(dirs, axis=1, keepdims=True)
    spots = [(0, 1, 0, .38), (0, .35, -1, .42), (1, .3, .15, .40), (-1, .3, .15, .40), (0, .3, 1, .40)]
    for sx, sy, sz, ang in spots:
        s = np.array([sx, sy, sz], float); s /= np.linalg.norm(s)
        lab[(lab == 'chapeau') & (dirs @ s > np.cos(ang))] = 'tache'
    mats = {'chapeau': cap, 'tache': spot, 'pied': stem, 'dessous': under}
    if crown is not None:
        lab[(h > .86) & (r < .35 * rmax)] = 'couronne'
        mats['couronne'] = crown
    parts = split(V, T, lab, mats)
    sy = ymin + .2 * (ymax - ymin); sx = .2 * rmax
    eyes = [eye(V, T, -sx, sy, .085, BLACK), eye(V, T, sx, sy, .085, BLACK)]
    export(name, parts, eyes)

def prep(k):
    V, T = d[k]
    return normalize(to_gltf(V)), T[:, [0, 2, 1]]   # changement de repère = miroir : on inverse l'ordre des sommets

# ---------- Champignon (20)
V, T = prep('20')
mushroom(V, T, mat("Rouge", "#E3261C", rough=.35), mat("Blanc", "#FFF8EE", rough=.35),
         mat("Creme", "#F2DDB4", rough=.6), mat("Creme_dessous", "#E8CFA0", rough=.7), "Mushroom", stem_r=.75, stem_h=.37)

# ---------- Champignon doré (17) -> emplacement IceFlower (devient GoldenMushroom côté jeu)
V, T = prep('17')
gold = mat("Or", "#F2B705", metal=.7, rough=.28)
mushroom(V, T, gold, mat("Or_clair", "#FFE36B", metal=.5, rough=.25),
         mat("Creme", "#F2DDB4", rough=.6), mat("Or_dessous", "#C98F06", metal=.5, rough=.4), "GoldenMushroom", stem_r=.75, stem_h=.31,
         crown=mat("Couronne", "#FFD23A", metal=.85, rough=.18))

# ---------- Banane (14)
V, T = prep('14')
cen, n = face_data(V, T)
h = (cen[:, 1] - V[:, 1].min()) / np.ptp(V[:, 1]); r = np.hypot(cen[:, 0], cen[:, 2]); rmax = r.max()
lab = np.full(len(T), 'peau', dtype=object)
lab[(n[:, 1] > .55) & (h < .35)] = 'interieur'
lab[r > .88 * rmax] = 'bout'
lab[h > .86] = 'tige'
export("Banana", split(V, T, lab, {'peau': mat("Jaune", "#F7D23E", rough=.45), 'interieur': mat("Jaune_pale", "#FBEBA0", rough=.6),
                                   'bout': mat("Brun", "#5A3A1A", rough=.7), 'tige': mat("Brun_tige", "#6B4A22", rough=.7)}))

# ---------- Carapace verte (18)
V, T = prep('18')
cen, n = face_data(V, T)
r = np.hypot(cen[:, 0], cen[:, 2]); rmax = np.hypot(V[:, 0], V[:, 2]).max()
y = cen[:, 1]
# hauteur du bourrelet = hauteur moyenne des faces les plus éloignées de l'axe
rim_y = y[r > .9 * rmax].mean()
rim_band = (r > .80 * rmax) & (np.abs(y - rim_y) < .09)
lab = np.where(y > rim_y, 'dome', 'dessous').astype(object)
lab[rim_band] = 'bord'
export("GreenShell", split(V, T, lab, {'dome': mat("Vert", "#1FAE3A", rough=.25), 'bord': mat("Blanc", "#FFFFFF", rough=.3),
                                        'dessous': mat("Creme", "#F6E7A8", rough=.5)}))

# ---------- Étoile (22) : à plat dans le fichier, on la redresse face au pilote, une pointe en haut
V, T = d['22']
V = V - (V.min(0) + V.max(0)) / 2
# pointe la plus éloignée dans le plan XY -> vers +Z (haut) avant passage en glTF
xy = V[:, :2]; far = xy[np.argmax(np.linalg.norm(xy, axis=1))]
a = np.arctan2(far[1], far[0])
R = np.array([[np.cos(-a), -np.sin(-a)], [np.sin(-a), np.cos(-a)]])
xy = xy @ R.T                      # pointe sur +X
# plan de l'étoile (X,Y) -> (glTF X, glTF Y) ; épaisseur (Z 3MF) -> profondeur glTF Z
Vg = np.c_[xy[:, 1], xy[:, 0], V[:, 2]]
Vg = normalize(Vg); Tg = T[:, [0, 2, 1]]
# vérifie l'orientation des faces (volume positif)
m = trimesh.Trimesh(Vg, Tg, process=False)
if m.volume < 0: Tg = Tg[:, [0, 2, 1]]
lab = np.full(len(Tg), 'etoile', dtype=object)
parts = split(Vg, Tg, lab, {'etoile': mat("Jaune_etoile", "#FFD21F", metal=.2, rough=.25, emissive=[.25, .18, 0])})
eyes = [eye(Vg, Tg, -.06, .04, .07, BLACK), eye(Vg, Tg, .06, .04, .07, BLACK)]
export("Star", parts, eyes)

# contrôle d'orientation des autres modèles
for k in ['20', '17', '14', '18']:
    Vk, Tk = prep(k); mk = trimesh.Trimesh(Vk, Tk, process=False); print(k, 'volume', round(mk.volume, 4))
