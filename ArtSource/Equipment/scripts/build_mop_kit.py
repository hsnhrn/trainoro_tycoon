"""Model and export the CHAR-008 cleaning kit with a single packed palette per prop."""
import math
import tempfile
from pathlib import Path
import sys

sys.dont_write_bytecode = True
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
QA = Path.home()/".claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts"
REVIEW = ROOT/"review/CHAR-008"
MOP_GRIP = .96                # From pad underside along the handle.
MOP_LENGTH = 1.30
MOP_TILT = math.radians(22)
PALETTE = {
    "aluminium": (.66,.70,.73), "rubber": (.044,.064,.069),
    "turquoise": (.045,.32,.35), "microfibre": (.52,.69,.71),
    "seam": (.15,.38,.42), "yellow": (.87,.565,.055),
    "dark_yellow": (.64,.37,.025), "interior": (.72,.43,.037),
    "wheel": (.063,.071,.074), "hub": (.34,.37,.38),
}


def octagon(w, d, z, c=.017):
    x,y = w/2,d/2
    return [(x-c,-y,z),(x,-y+c,z),(x,y-c,z),(x-c,y,z),
            (-x+c,y,z),(-x,y-c,z),(-x,-y+c,z),(-x+c,-y,z)]


class Mesh:
    def __init__(self):
        self.bm = bmesh.new()
        self.color = self.bm.faces.layers.int.new("palette_index")

    def loft(self, rings, color, *, caps=True, offset=(0,0,0), inner=None):
        rows = [[self.bm.verts.new(Vector(p)+Vector(offset)) for p in ring] for ring in rings]
        index = list(PALETTE).index(color)
        for j,(a,b) in enumerate(zip(rows,rows[1:])):
            shade = list(PALETTE).index(inner) if inner and j >= len(rows)-3 else index
            for i in range(len(a)):
                k = (i+1)%len(a)
                face = self.bm.faces.new((a[i],a[k],b[k],b[i]))
                face[self.color] = shade
        if caps:
            self.bm.faces.new(tuple(reversed(rows[0])))[self.color] = index
            self.bm.faces.new(rows[-1])[self.color] = index

    def box(self, pos, size, color, corner=.009):
        w,d,h = size
        self.loft([octagon(w,d,z,min(corner,w*.23,d*.23)) for z in (-h/2,h/2)], color, offset=pos)

    def cylinder(self, start, end, radius, color, n=10):
        p,q = Vector(start),Vector(end)
        rotation = (q-p).normalized().to_track_quat("Z","Y")
        circle = [rotation@Vector((radius*math.cos(2*math.pi*i/n),radius*math.sin(2*math.pi*i/n),0))
                  for i in range(n)]
        self.loft([[axis+v for v in circle] for axis in (p,q)],color)

    def object(self, name):
        bmesh.ops.recalc_face_normals(self.bm, faces=list(self.bm.faces))
        bmesh.ops.triangulate(self.bm, faces=list(self.bm.faces))
        uv = self.bm.loops.layers.uv.new("Atlas")
        size = 256
        pixels = np.ones((size,size,4),dtype=np.float32)
        colors = list(PALETTE.values())
        for i,face in enumerate(self.bm.faces):
            x,y = 8*(i%32),8*(i//32)
            pixels[y:y+8,x:x+8,:3] = colors[face[self.color]]
            for loop,(u,v) in zip(face.loops,((1,1),(7,1),(1,7))):
                loop[uv].uv = ((x+u)/size,(y+v)/size)
        mesh = bpy.data.meshes.new(name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        obj = bpy.data.objects.new(name,mesh)
        bpy.context.collection.objects.link(obj)
        image = bpy.data.images.new(name+" Colour",width=size,height=size,alpha=False)
        image.pixels.foreach_set(pixels.ravel())
        image.filepath_raw = name+"_Colour.png"
        image.pack()
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = image
        mat.node_tree.links.new(tex.outputs["Color"],mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
        mat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .64
        mat.node_tree.nodes.active = tex
        mesh.materials.append(mat)
        return obj


def mop():
    m = Mesh()
    # Rest asset is vertical. The right-hand pivot is above the pad.
    z = -MOP_GRIP
    m.loft([octagon(w,d,z+h,.022) for w,d,h in
            ((.386,.111,0),(.400,.120,.007),(.394,.113,.016))], "microfibre")
    m.box((0,0,z+.022),(.361,.084,.013),"turquoise")
    for x in (-.136,.136):
        m.box((x,0,z+.029),(.041,.060,.005),"seam")
    bottom = Vector((0,0,z))
    pad_rotation = Matrix.Rotation(MOP_TILT,3,"X")
    for v in m.bm.verts:
        v.co = bottom + pad_rotation @ (v.co-bottom)
    m.cylinder((0,0,z+.024),(0,0,z+.067),.027,"turquoise")
    m.cylinder((0,0,z+.056),(0,0,z+MOP_LENGTH),.0105,"aluminium",12)
    m.cylinder((0,0,-.066),(0,0,.066),.014,"rubber",12)
    m.cylinder((0,0,z+MOP_LENGTH-.078),(0,0,z+MOP_LENGTH+.006),.013,"turquoise",12)
    return m.object("Mop")


def bucket():
    m = Mesh()
    # Outer wall, rolled rim, inner wall and basin are one hollow shell.
    rings = [octagon(w,d,z,c) for w,d,z,c in (
        (.360,.236,.062,.025),(.404,.267,.100,.029),(.450,.300,.277,.033),
        (.450,.300,.298,.033),(.411,.261,.298,.026),
        (.400,.250,.273,.024),(.343,.204,.097,.022))]
    m.loft(rings,"yellow",inner="interior")
    for x in (-.160,.160):
        for y in (-.104,.104):
            m.cylinder((x,y,.039),(x,y,.080),.016,"hub",8)
            m.cylinder((x-.013,y,.032),(x+.013,y,.032),.032,"wheel",12)
    # Detachable wringer: open throat, sloped press plate and carry handle.
    m.loft([octagon(w,d,z,.014) for w,d,z in (
        (.151,.190,.220),(.171,.243,.291),(.174,.249,.354),
        (.149,.222,.354),(.140,.210,.331),(.121,.177,.240))],
        "dark_yellow",offset=(.123,0,0),inner="interior")
    for y in (-.073,-.025,.025,.073):
        m.box((.126,y,.250),(.139,.012,.016),"yellow",.002)
    m.cylinder((.160,.102,.313),(.192,.102,.423),.009,"hub",8)
    m.cylinder((.160,-.102,.313),(.192,-.102,.423),.009,"hub",8)
    m.cylinder((.192,-.102,.423),(.192,.102,.423),.022,"rubber",10)
    return m.object("MopBucket")


def build():
    import json
    sys.path.insert(0,str(QA))
    import qa_check
    stats = {}
    for make,budget in ((mop,400),(bucket,700)):
        bpy.ops.wm.read_homefile(use_empty=True)
        obj = make()
        name = obj.name
        bpy.context.view_layer.update()
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.context.preferences.filepaths.save_version = 0
        blend = ROOT/f"{name}.blend"
        fbx = ROOT/"export"/f"{name}.fbx"
        bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True)
        bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={"MESH"},
            apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",axis_up="Y",
            bake_anim=False,mesh_smooth_type="FACE",path_mode="COPY",embed_textures=True)
        qa = qa_check.run(objects=[name],profile="game",max_tris=budget)
        qa.update(dimensions_m=list(obj.dimensions), materials=len(obj.data.materials),
                  blend_bytes=blend.stat().st_size, fbx_bytes=fbx.stat().st_size)
        stats[name] = qa
    REVIEW.mkdir(exist_ok=True,parents=True)
    (REVIEW/"qa.json").write_text(json.dumps(stats,indent=2)+"\n")
    if not all(q["pass"] for q in stats.values()):
        raise RuntimeError(stats)


def render():
    sys.path.insert(0,str(ROOT.parent/"Characters/scripts"))
    from render_workwear import assemble, plane
    from render_sportswear import setup, shot

    REVIEW.mkdir(exist_ok=True,parents=True)
    for name in ("Mop","MopBucket"):
        bpy.ops.wm.open_mainfile(filepath=str(ROOT/f"{name}.blend"))
        obj = bpy.data.objects[name]
        if name=="Mop":
            obj.rotation_euler.x=-MOP_TILT
            obj.location.z=MOP_GRIP*math.cos(MOP_TILT)
        plane()
        sc,cam=setup()
        sc.render.resolution_x=sc.render.resolution_y=480
        sc.cycles.samples=14
        views=[((.8,-2.8,1.3),(0,0,.53),1.44), ((2.8,0,1.1),(0,0,.54),1.45),
               ((1.85,-2.8,1.55),(0,-.17,.54),1.43)] if name=="Mop" else [
               ((0,-1.7,.68),(0,0,.23),.63),((1.7,0,.71),(0,0,.23),.62),
               ((1.2,-1.7,1.25),(0,0,.21),.67)]
        with tempfile.TemporaryDirectory(prefix="char008-props-",dir=REVIEW) as directory:
            files = [Path(directory)/f"{i}.png" for i in range(len(views))]
            for path,view in zip(files,views):
                shot(sc,cam,path,*view)
            assemble(files,REVIEW/f"{name}.png",rows=1)


if __name__ == "__main__":
    import os
    import traceback
    try:
        if "--render" in sys.argv:
            render()
        else:
            build()
    except Exception:
        traceback.print_exc()
        sys.stdout.flush()
        sys.stderr.flush()
        os._exit(1)
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(0)
