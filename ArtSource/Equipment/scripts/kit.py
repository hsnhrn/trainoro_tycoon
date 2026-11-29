"""Shared helpers for Trainoro equipment models (M6): one bmesh per material, box UVs, project material names.
Parts become one object per material named <Model>_<Material>; the Unity builder maps them to shared materials."""
import bpy, bmesh, math
from mathutils import Vector, Matrix

MATS = {  # preview colours only; Unity uses the project's material assets with the same names
    "TableTop": (0.06, 0.2, 0.48, 1.0),
    "White": (0.95, 0.95, 0.95, 1.0),
    "Metal": (0.16, 0.16, 0.17, 1.0),
    "Rubber": (0.05, 0.05, 0.055, 1.0),
    "Net": (0.04, 0.05, 0.09, 1.0),
    "Barrier": (0.05, 0.1, 0.26, 1.0),
    "Wood": (0.62, 0.43, 0.26, 1.0),
    "Ball": (1.0, 0.5, 0.06, 1.0),
    "Banner": (0.7, 0.07, 0.09, 1.0),
    "LoungeFabric": (0.12, 0.42, 0.45, 1.0),
    "Screen": (0.05, 0.08, 0.12, 1.0),
}

def material(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = MATS[name]
    bsdf.inputs["Roughness"].default_value = 0.6 if name != "Metal" else 0.4
    bsdf.inputs["Metallic"].default_value = 0.8 if name == "Metal" else 0.0
    return m

def box_uv(bm, scale=1.0):
    """Box-projected UVs (1 UV unit = 1 m): enough for tiling detail textures; Unity generates lightmap UVs."""
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        u, v = [(1, 2), (0, 2), (0, 1)][ax]
        for loop in f.loops:
            co = loop.vert.co
            loop[uv].uv = (co[u] * scale, co[v] * scale)

class Builder:
    """Collects geometry per material into one bmesh each, then makes one object per material."""
    def __init__(self):
        self.bms = {k: bmesh.new() for k in MATS}

    def box(self, mat, center, size, rot_z=0.0, rot_y=0.0, rot_x=0.0):
        bm = self.bms[mat]
        m = (Matrix.Translation(center) @ Matrix.Rotation(rot_z, 4, 'Z') @ Matrix.Rotation(rot_y, 4, 'Y')
             @ Matrix.Rotation(rot_x, 4, 'X') @ Matrix.Diagonal((*size, 1.0)))
        bmesh.ops.create_cube(bm, size=1.0, matrix=m)

    def cyl(self, mat, center, radius, depth, axis='Z', segments=12):
        bm = self.bms[mat]
        rot = {'Z': Matrix.Identity(4), 'X': Matrix.Rotation(math.radians(90), 4, 'Y'), 'Y': Matrix.Rotation(math.radians(90), 4, 'X')}[axis]
        m = Matrix.Translation(center) @ rot
        bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=depth, matrix=m)

    def sphere(self, mat, center, radius, subdiv=1):
        bmesh.ops.create_icosphere(self.bms[mat], subdivisions=subdiv, radius=radius, matrix=Matrix.Translation(center))

    def add_bm(self, mat, other):
        tmp = bpy.data.meshes.new("tmp")
        other.to_mesh(tmp)
        self.bms[mat].from_mesh(tmp)
        bpy.data.meshes.remove(tmp)

    def finish(self, root_name):
        root = bpy.data.objects.new(root_name, None)
        bpy.context.scene.collection.objects.link(root)
        parts = []
        for mat, bm in self.bms.items():
            if len(bm.faces) == 0:
                bm.free(); continue
            # No remove_doubles: it welded touching primitives at shared corners (non-manifold, mixed winding).
            # No recalc_face_normals: every primitive is created facing outward, and the top slab pieces are open
            # shells (lines cut out), where recalculation can flip them inward (seen in Unity: black table tops).
            box_uv(bm)
            me = bpy.data.meshes.new(f"{root_name}_{mat}")
            bm.to_mesh(me); bm.free()
            me.materials.append(material(mat))
            for p in me.polygons: p.use_smooth = False
            ob = bpy.data.objects.new(f"{root_name}_{mat}", me)
            bpy.context.scene.collection.objects.link(ob)
            ob.parent = root
            parts.append(ob)
        return root, parts

