# DeVinci Kart - pilotes IA : convertit les personnages de Modeles_Pilotes/ en .glb assis dans le kart.
# Lancé par Unity (menu DeVinci Kart > Rivaux IA > Reconvertir les pilotes avec Blender) :
#   blender -b --factory-startup -P pilotes.py -- <Modeles_Pilotes> <Assets/Resources/Pilotes> [Mario Luigi ...]
# Étapes : textures recâblées, maillage figé et fusionné, face vers -Y, pose assise (jambes / robe vers l'avant,
# bras vers le volant), mise à l'échelle et placement dans le repère du kart Keith (hanches en SEAT), export .glb.
import bpy, bmesh, os, sys, math
from mathutils import Vector, Matrix, Quaternion
M=""   # dossier Modeles_Pilotes, fixé en bas depuis la ligne de commande
def T(d,f): return os.path.join(M,d,"textures",f)
CHARS={
 "Mario":   dict(src="Mario/source/Mario.fbx", tex="Mario/textures"),
 "Luigi":   dict(src="Luigi/source/obj/model.dae.obj"),
 "Peach":   dict(src="Peach/scene.gltf"),
 "Daisy":   dict(src="Daisy/source/obj/daisy.obj", tex="Daisy/textures",
               map={"Eye Whites":"daisy_eyeball_alb.png","L Eye":"daisy_eyeball_alb.png","R Eye":"daisy_eyeball_alb.png","Face":"daisy_face_alb.png",
                    "Hair":"daisy_hair_alb.png","Lashes":"daisy_face_alb.png","Outfit":"daisy_wear_alb.png","Shoes":"daisy_wear_alb.png",
                    "Jewels":"daisy_wear_alb.png","Metal 1":"daisy_wear_alb.png","Metal 2":"daisy_wear_alb.png","Metal 3":"daisy_wear_alb.png","Skin":"pc04_body_alb.png"}),
 "Rosalina":dict(src="Rosalina/source/obj/rosalina.obj",
               tex="Rosalina/textures", map={"mat0":"chr_cin_rosalina_head_01_d.png","mat1":"chr_cin_rosalina_hairs_01_d.png","mat2":"chr_cin_rosalina_clothes_01_d.png"}),
 "BabyPeach":dict(src="BabyPeach/source/baby_peach.obj", tex="BabyPeach/textures",
               map={"Body__m_Body":"bbpeach_alb.png","Body__m_Eye":"bbpeacheye_alb.0.png","Pupil__m_PupilL":"bbpeacheye_alb.3.png","Pupil__m_PupilR":"bbpeacheye_alb.3.png"}),
 "Yoshi":   dict(src="Yoshi/scene.gltf"),
 "Wario":   dict(src="Wario/source/obj/model.dae.obj"),
 "Waluigi": dict(src="Waluigi/source/obj/model.dae.obj"),
}
def reset(): bpy.ops.wm.read_factory_settings(use_empty=True)
def load(name, mapping=None):
    c=CHARS[name]; p=os.path.join(M,c["src"]); e=os.path.splitext(p)[1].lower()
    if e==".obj": bpy.ops.wm.obj_import(filepath=p)
    elif e==".fbx": bpy.ops.import_scene.fbx(filepath=p)
    else: bpy.ops.import_scene.gltf(filepath=p)
    texdir=os.path.join(M,c.get("tex","")) if c.get("tex") else None
    # images manquantes : on les cherche par nom dans le dossier textures
    if texdir:
        for im in bpy.data.images:
            if im.source=='FILE' and not os.path.exists(bpy.path.abspath(im.filepath)):
                cand=os.path.join(texdir,os.path.basename(im.filepath.replace("\\","/")))
                if os.path.exists(cand): im.filepath=cand; im.reload()
    # Mario : moustache sans texture -> brun foncé
    for mat in bpy.data.materials:
        if mat.node_tree:
            for nd in list(mat.node_tree.nodes):
                if nd.type=='TEX_IMAGE' and nd.image and nd.image.source=='FILE' and not os.path.exists(bpy.path.abspath(nd.image.filepath)):
                    for l in list(nd.outputs[0].links):
                        if l.to_socket.name=='Base Color': l.to_socket.default_value=(0.12,0.06,0.03,1)
                    mat.node_tree.nodes.remove(nd)
    mp=mapping if mapping is not None else c.get("map",{})
    for mat in bpy.data.materials:
        f=mp.get(mat.name)
        if not f: continue
        mat.use_nodes=True; nt=mat.node_tree
        bsdf=next((n for n in nt.nodes if n.type=='BSDF_PRINCIPLED'),None) or nt.nodes.new("ShaderNodeBsdfPrincipled")
        tn=nt.nodes.new("ShaderNodeTexImage"); tn.image=bpy.data.images.load(os.path.join(texdir,f),check_existing=True)
        nt.links.new(tn.outputs["Color"],bsdf.inputs["Base Color"])
        nt.links.new(tn.outputs["Alpha"],bsdf.inputs["Alpha"]) if f.startswith("bbpeacheye") else None
    return [o for o in bpy.context.scene.objects if o.type=='MESH']
def bounds(ms):
    pts=[o.matrix_world@Vector(c) for o in ms for c in o.bound_box]
    return Vector([min(q[i] for q in pts) for i in range(3)]),Vector([max(q[i] for q in pts) for i in range(3)])

EYEUV='EyePupil'
def vbounds(me):
    vs=[v.co for v in me.vertices]
    return Vector([min(v[i] for v in vs) for i in range(3)]),Vector([max(v[i] for v in vs) for i in range(3)])
def prepare(name):
    reset(); ms=load(name)
    for o in list(bpy.context.scene.objects):
        if o.type=='MESH' and (name=="Yoshi" and o.name in("Object_5","Object_6","Icosphere") or name=="BabyPeach" and o.name.startswith("Pupil")):
            bpy.data.objects.remove(o,do_unlink=True)
    ms=[o for o in bpy.context.scene.objects if o.type=='MESH']
    # applique armatures / parents -> maillages statiques en espace monde
    dg=bpy.context.evaluated_depsgraph_get()
    newms=[]
    for o in ms:
        me=bpy.data.meshes.new_from_object(o.evaluated_get(dg),preserve_all_data_layers=True,depsgraph=dg)
        me.transform(o.matrix_world)
        # un seul jeu d'UV nommé pareil partout, sinon la fusion mélange les canaux
        if me.uv_layers:
            keep=me.uv_layers.active_index if me.uv_layers.active else 0
            if "EyePupil" in me.uv_layers: keep=list(me.uv_layers.keys()).index(EYEUV)
            for i in reversed(range(len(me.uv_layers))):
                if i!=keep: me.uv_layers.remove(me.uv_layers[i])
            me.uv_layers[0].name="UVMap"
        n=bpy.data.objects.new(o.name+"_s",me); bpy.context.scene.collection.objects.link(n); newms.append(n)
    for o in list(bpy.context.scene.objects):
        if o not in newms: bpy.data.objects.remove(o,do_unlink=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in newms: o.select_set(True)
    bpy.context.view_layer.objects.active=newms[0]
    if len(newms)>1: bpy.ops.object.join()
    ob=bpy.context.view_layer.objects.active; me=ob.data
    if name=="Rosalina": me.transform(Matrix.Rotation(math.radians(-90),4,'X')); me.update()
    if name=="Yoshi":
        bm=bmesh.new(); bm.from_mesh(me)
        kill=[v for v in bm.verts if v.co.y<4.2 and v.co.z< 7.6 and v.co.z>-6]
        bmesh.ops.delete(bm,geom=kill,context='VERTS'); bm.to_mesh(me); bm.free()
    lo,hi=vbounds(me); h=hi.z-lo.z
    me.transform(Matrix.Translation(Vector((-(lo.x+hi.x)/2,-(lo.y+hi.y)/2,-lo.z))))
    me.transform(Matrix.Scale(1/h,4))
    if name=="BabyPeach":
        # UV des yeux perdus à la conversion : projection de face sur la texture du visage
        mi=[i for i,s in enumerate(ob.material_slots) if s.material and s.material.name=="Body__m_Eye"][0]
        polys=[p for p in me.polygons if p.material_index==mi]
        vs={vi for p in polys for vi in p.vertices}
        xs=[me.vertices[v].co.x for v in vs]; zs=[me.vertices[v].co.z for v in vs]
        x0,x1,z0,z1=min(xs),max(xs),min(zs),max(zs)
        uv=me.uv_layers.active.data
        for p in polys:
            for li in p.loop_indices:
                co=me.vertices[me.loops[li].vertex_index].co
                uv[li].uv=((co.x-x0)/(x1-x0),(co.z-z0)/(z1-z0))
    if name=="Mario":
        m=bpy.data.materials["MarioEye"]; m.use_nodes=True; nt=m.node_tree
        b=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
        tn=nt.nodes.new("ShaderNodeTexImage"); tn.image=bpy.data.images.load(M+"Mario/textures/MarioEyePreview_Alb.png")
        nt.links.new(tn.outputs["Color"],b.inputs["Base Color"]); nt.links.new(tn.outputs["Alpha"],b.inputs["Alpha"])
        for m in me.materials:
            if m and m.name=="MarioFaceHair":
                b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value=(0.06,0.03,0.015,1)
    me.update(); bpy.context.view_layer.update()
    return ob

# hip / épaule / demi-largeur du torse (fractions de la hauteur debout), sommet de la tête assis (m), robe ?
P={
 "Mario":    dict(hip=.36,sh=.50,xs=.19,top=1.30,dress=False),
 "Luigi":    dict(hip=.42,sh=.47,xs=.15,top=1.38,dress=False),
 "Peach":    dict(hip=.55,sh=.67,xs=.15,top=1.40,dress=True,dx=.6,fw=.35),
 "Daisy":    dict(hip=.40,sh=.53,xs=.17,top=1.36,dress=True,zlo=.36,zhi=.60),
 "Rosalina": dict(hip=.55,sh=.68,xs=.12,top=1.56,dress=True,dx=.45,fw=.3),
 "BabyPeach":dict(hip=.22,sh=.35,xs=.18,top=1.27,dress=False,zlo=.26,zhi=.41),
 "Yoshi":    dict(hip=.30,sh=.47,xs=.19,top=1.32,dress=False),
 "Wario":    dict(hip=.30,sh=.52,xs=.32,top=1.28,dress=False,zlo=.36,zhi=.66),
 "Waluigi":  dict(hip=.47,sh=.67,xs=.11,top=1.50,dress=False),
}
SEAT=Vector((0,0.22,0.50))     # articulation des hanches dans le kart
WHEEL=Vector((0,-0.42,0.76))   # centre du volant
def ss(a,b,x):
    t=min(1,max(0,(x-a)/(b-a))); return t*t*(3-2*t)
def pose(name, ob):
    p=P[name]; me=ob.data
    hip,sh,xs=p["hip"],p["sh"],p["xs"]
    zlo=p.get("zlo",sh-0.13); zhi=p.get("zhi",sh+0.09)
    H=(p["top"]-SEAT.z)/(1-hip)
    vs=me.vertices
    arm={1:[],-1:[]}
    for v in vs:
        c=v.co
        if abs(c.x)>xs and (zlo<c.z<zhi or (abs(c.x)>xs+p.get('far',0.1) and hip<c.z<zhi+0.15)): arm[1 if c.x>0 else -1].append(v.index)
    rot={}
    for s_,idx in arm.items():
        if not idx: continue
        piv=Vector((s_*xs,0,sh))
        dmax=max(abs(vs[i].co.x)-xs for i in idx)
        far=[vs[i].co for i in idx if abs(vs[i].co.x)-xs>0.6*dmax]
        cen=sum(far,Vector())/len(far)
        cur=(cen-piv).normalized()
        grip=Vector((s_*0.20,WHEEL.y,WHEEL.z))
        n=(grip-SEAT)/H+Vector((0,0,hip))
        tgt=(n-piv).normalized()
        rot[s_]=(piv,cur.rotation_difference(tgt))
    armset={i:s_ for s_,idx in arm.items() for i in idx}
    for v in vs:
        c=v.co.copy()
        if v.index in armset and armset[v.index] in rot:
            s_=armset[v.index]; piv,q=rot[s_]
            w=ss(0,0.05,abs(c.x)-xs)
            rel=c-piv; rel.rotate(Quaternion().slerp(q,w)); c=piv+rel
        elif c.z<hip:
            t=hip-c.z
            if p["dress"]:
                k=p.get("dx",0.7)
                c=Vector((c.x*k, c.y*0.5 - t*p.get("fw",0.45) - 0.02, hip - t*0.28))
            else:
                w=ss(0,0.06,t); a=-math.pi/2*w
                rel=Vector((0,c.y,c.z-hip)); rel.rotate(Quaternion((1,0,0),a)); c=Vector((c.x,rel.y,rel.z+hip))
        v.co=c
    me.update()
def place(name, ob):
    p=P[name]; H=(p["top"]-SEAT.z)/(1-p["hip"])
    me=ob.data
    me.transform(Matrix.Translation(Vector((0,0,-p["hip"]))))
    me.transform(Matrix.Scale(H,4))
    me.transform(Matrix.Translation(SEAT))
    me.update(); return H

# ---------------------------------------------------------------- conversion
def export_all(out, names):
    os.makedirs(out,exist_ok=True); done=[]
    for n in names:
        ob=prepare(n); pose(n,ob); place(n,ob)
        ob.name=n; ob.data.name=n
        f=len(ob.data.polygons)
        if f>20000:
            m=ob.modifiers.new("dec",'DECIMATE'); m.ratio=16000/f
            bpy.context.view_layer.objects.active=ob; bpy.ops.object.modifier_apply(modifier="dec")
        if not ob.data.has_custom_normals:
            for pl in ob.data.polygons: pl.use_smooth=True
        for im in bpy.data.images:
            if im.source=='FILE' and im.has_data and max(im.size)>1024:
                k=1024/max(im.size); im.scale(int(im.size[0]*k),int(im.size[1]*k))
        for m in ob.data.materials:
            b=next((x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED'),None) if m and m.node_tree else None
            if b:
                for l in list(b.inputs['Metallic'].links): m.node_tree.links.remove(l)
                b.inputs['Metallic'].default_value=0
        bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
        bpy.ops.export_scene.gltf(filepath=os.path.join(out,n+".glb"),export_format='GLB',use_selection=True,export_apply=True)
        done.append(n)
    print("Pilotes convertis :", ", ".join(done) if done else "aucun")

if __name__=="__main__":
    args=sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
    M=os.path.join(args[0],"")
    export_all(args[1], args[2:] or list(P))
