"""ART-002: realistic table tennis tables (ITTF dimensions) for Trainoro TTC.

Builds four variants — Club (4 legs + apron), Training (rollaway frames + wheels), Competition (steel
T-bases), Mini (1.8 x 0.9 m) — each as one root empty with one child mesh per material (TableTop, White,
Metal, Rubber, Net) so the Unity builder can merge by material and keep the top colourable.
Pivot: footprint centre on the floor, long side along +X. 1 unit = 1 m.
Run: blender -b --factory-startup -P build_tables.py -- --save <blend> --export-dir <dir>
"""
import bpy, bmesh, math, sys, os, json
from mathutils import Vector, Matrix

TOP_Z = 0.76
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import Builder, material, box_uv, MATS  # noqa: E402

def top_slab(b, length, width, thick=0.025, edge=0.02, centre=0.010):
    """Top with the white edge lines and centre line cut into the surface (coplanar faces, no z-fighting).
    PLAY-002: the real centre line is 3 mm, less than a pixel on a phone; 10 mm stays visible."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((0, 0, TOP_Z - thick / 2)) @ Matrix.Diagonal((length, width, thick, 1)))
    hl, hw = length / 2, width / 2
    cuts = [((hl - edge, 0, 0), (1, 0, 0)), ((-hl + edge, 0, 0), (1, 0, 0)),
            ((0, hw - edge, 0), (0, 1, 0)), ((0, -hw + edge, 0), (0, 1, 0)),
            ((0, centre / 2, 0), (0, 1, 0)), ((0, -centre / 2, 0), (0, 1, 0))]
    for co, no in cuts:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
    white = bmesh.new(); blue = bmesh.new()
    top_faces, other = [], []
    for f in bm.faces:
        c = f.calc_center_median()
        is_top = f.normal.z > 0.9
        line = is_top and (abs(c.x) > hl - edge or abs(c.y) > hw - edge or abs(c.y) < centre / 2)
        (top_faces if line else other).append(f)
    # split: copy bm twice and delete the other set in each
    for target, keep in ((white, set(top_faces)), (blue, set(other))):
        tmp = bpy.data.meshes.new("t"); bm.to_mesh(tmp)
        target.from_mesh(tmp); bpy.data.meshes.remove(tmp)
        target.faces.ensure_lookup_table()
        keep_centres = {tuple(round(v, 5) for v in f.calc_center_median()) for f in keep}
        dead = [f for f in target.faces if tuple(round(v, 5) for v in f.calc_center_median()) not in keep_centres]
        bmesh.ops.delete(target, geom=dead, context='FACES')
    bm.free()
    b.add_bm("White", white); b.add_bm("TableTop", blue)
    white.free(); blue.free()

def net_assembly(b, width):
    """15.25 cm net, extending 15.25 cm past each side; posts with clamps on the table edge."""
    over, h = 0.1525, 0.1525
    span = width + 2 * over - 0.02          # ends inside the posts (no coplanar end faces)
    lift = 0.002                            # net hangs 2 mm above the top: no faces on the playing surface
    b.box("Net", (0, 0, TOP_Z + lift + (h - lift) / 2), (0.004, span, h - lift))
    b.box("White", (0, 0, TOP_Z + h - 0.006), (0.008, span - 0.004, 0.016))  # top tape, 2 mm above the net, ends inside it
    for s in (-1, 1):
        y = s * (width / 2 + over)
        b.cyl("Metal", (0, y, TOP_Z + h / 2 + 0.002), 0.011, h + 0.024)  # post tops 4 mm above the net
        b.box("Metal", (0, s * (width / 2 + over / 2 + 0.001), TOP_Z - 0.014), (0.03, over - 0.002, 0.019))  # arm, 1 mm off the edge
        b.box("Metal", (0, s * (width / 2 - 0.02), TOP_Z - 0.051), (0.05, 0.06, 0.05))       # clamp under the slab

def apron(b, length, width, inset=0.12):
    hl, hw = length / 2 - inset, width / 2 - inset
    z = TOP_Z - 0.026 - 0.03   # 1 mm below the slab
    for s in (-1, 1):
        b.box("Metal", (0, s * hw, z), (2 * hl, 0.03, 0.06))
        b.box("Metal", (s * hl, 0, z), (0.03, 2 * hw, 0.06))
        b.box("Metal", (s * 0.03, 0, z), (0.03, 2 * hw, 0.06))  # middle split (two halves)

def legs_club(b, length, width, inset=0.18, size=0.045):
    hl, hw = length / 2 - inset, width / 2 - inset
    hgt = TOP_Z - 0.025 - 0.06
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box("Metal", (sx * hl, sy * hw, hgt / 2 + 0.02), (size, size, hgt - 0.02))
            b.box("Rubber", (sx * hl, sy * hw, 0.01), (size + 0.02, size + 0.02, 0.02))
        b.box("Metal", (sx * hl, 0, 0.18), (0.025, 2 * hw, 0.03))   # low crossbar for stiffness

def frames_training(b, length, width):
    """Rollaway: per half a tubular frame, wheels at the outer end, centre support legs."""
    hgt = TOP_Z - 0.025 - 0.06
    for sx in (-1, 1):
        xo, xi = sx * (length / 2 - 0.25), sx * 0.35
        for sy in (-1, 1):
            y = sy * (width / 2 - 0.2)
            b.cyl("Metal", (xo, y, hgt / 2 + 0.05), 0.02, hgt - 0.1)
            b.cyl("Rubber", (xo, y, 0.05), 0.05, 0.04, axis='Y')                        # wheel
            b.box("Metal", (xo, y, 0.09), (0.04, 0.05, 0.03))                          # fork
            b.cyl("Metal", ((xo + xi) / 2, y, 0.35), 0.016, abs(xo - xi) * 1.15, axis='X')  # strut
            b.cyl("Metal", (xi, y, hgt / 2 + 0.01), 0.018, hgt - 0.02)                  # inner leg
            b.box("Rubber", (xi, y, 0.01), (0.05, 0.05, 0.02))
        b.cyl("Metal", (xo, 0, 0.42), 0.018, width - 0.4, axis='Y')

def bases_competition(b, length, width):
    """Heavy steel T-bases under each half with a wide foot and braces."""
    hgt = TOP_Z - 0.025 - 0.06
    for sx in (-1, 1):
        x = sx * 0.62
        b.box("Metal", (x, 0, hgt / 2 + 0.05), (0.09, 0.42, hgt - 0.1))           # column
        b.box("Rubber", (x, 0, 0.004), (0.13, width - 0.13, 0.008))               # floor strip
        b.box("Metal", (x, 0, 0.0435), (0.12, width - 0.15, 0.071))               # foot on the strip
        for sy in (-1, 1):
            b.box("Metal", (x, sy * 0.38, 0.25), (0.05, 0.05, 0.36))              # upright brace
        b.box("Metal", (x, 0, hgt - 0.02), (0.06, width - 0.3, 0.05))             # top beam

def build(name, length, width, style):
    b = Builder()
    top_slab(b, length, width)
    net_assembly(b, width)
    apron(b, length, width)
    if style == "club": legs_club(b, length, width)
    elif style == "training": frames_training(b, length, width)
    elif style == "competition": bases_competition(b, length, width)
    elif style == "mini": legs_club(b, length, width, inset=0.12, size=0.035)
    return b.finish(name)

def run(save="", export_dir="", **_):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    out = {}
    variants = [("Table_Club", 2.74, 1.525, "club"), ("Table_Training", 2.74, 1.525, "training"),
                ("Table_Competition", 2.74, 1.525, "competition"), ("Table_Mini", 1.8, 0.9, "mini")]
    for i, (name, l, w, style) in enumerate(variants):
        root, parts = build(name, l, w, style)
        tris = sum(sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in parts)
        out[name] = {"parts": [ob.name for ob in parts], "tris": tris}
    if save:
        bpy.ops.wm.save_as_mainfile(filepath=save)
        out["saved"] = save
    return out

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    kw = {}
    for i, a in enumerate(argv):
        if a.startswith("--") and i + 1 < len(argv): kw[a[2:].replace("-", "_")] = argv[i + 1]
    print("@@JSON@@" + json.dumps(run(**kw)))
