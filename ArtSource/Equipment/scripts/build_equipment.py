"""ART-002b: hall equipment for Trainoro TTC, same footprints as the blockout (gameplay unchanged).

Barrier (1.5 x 0.75 m court separator), Bench (2.2 m, seat 0.44 m), BallBasket (0.9 m multiball stand),
ScorerDesk (umpire desk + flip scoreboard), Lounge (3.5 x 1 m sofa + TV). Each is a root empty with one child
mesh per material (<Model>_<Material>), pivot at the footprint centre on the floor, long side along +X.
Facing: Blender +Y = the item's back (Unity +Z after export); people sit / read facing -Y.
Run: blender -b --factory-startup -P build_equipment.py -- --save <blend>
"""
import bpy, math, sys, os, json
from mathutils import Vector, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import Builder  # noqa: E402


def barrier(b):
    """Folding court barrier: black frame, navy fabric panel with a white print band, two T-feet.
    Three materials only (Rubber, Barrier, White) like the blockout: a hall has ~65 of these (draw calls on mobile)."""
    L, H = 1.5, 0.75
    tube = 0.02
    b.box("Rubber", (0, 0, H - tube / 2), (L - 0.02, tube, tube))               # top rail
    for s in (-1, 1):
        b.box("Rubber", (s * (L / 2 - 0.012 - tube / 2), 0, 0.38), (tube, tube, 0.70))  # posts: in the foot bracket, under the rail
        b.box("Rubber", (s * (L / 2 - 0.15), 0, 0.012), (0.045, 0.34, 0.024))   # T-foot
        b.box("Rubber", (s * (L / 2 - 0.15), 0, 0.03), (0.025, 0.025, 0.014))     # foot bracket
    b.box("Barrier", (0, 0, (H - tube + 0.06) / 2), (L - 0.02 - 2 * tube - 0.002, 0.008, H - tube - 0.06 - 0.002))  # fabric
    b.box("White", (0, 0, H - 0.13), (L - 0.02 - 2 * tube - 0.04, 0.012, 0.045))  # print band (proud of the fabric)


def bench(b):
    """Spectator bench: three wooden slats on two metal trestles."""
    L = 2.2
    for i, y in enumerate((-0.12, 0.0, 0.12)):
        b.box("Wood", (0, y, 0.43), (L, 0.105, 0.028))
    for s in (-1, 1):
        x = s * (L / 2 - 0.25)
        b.box("Metal", (x, 0, 0.405), (0.04, 0.36, 0.022))                      # cross support under the slats
        for sy in (-1, 1):
            b.box("Metal", (x, sy * 0.15, 0.2), (0.035, 0.035, 0.37))            # legs
            b.box("Rubber", (x, sy * 0.15, 0.007), (0.045, 0.045, 0.014))
        b.box("Metal", (x, 0, 0.1), (0.025, 0.3 - 0.035, 0.025))                # foot rail
    b.box("Metal", (0, 0, 0.12), (L - 0.5 - 0.035, 0.025, 0.025))               # long stretcher


def basket(b):
    """Multiball basket: open wire bowl (ring + sloping ribs) with balls, on a pole, three-leg base with castors."""
    bowl_z, r, depth = 0.80, 0.23, 0.12
    for i in range(16):                                                          # rim: ring of short bars (open top)
        a = (i + 0.5) / 16 * math.tau
        seg = 2 * r * math.sin(math.pi / 16) + 0.004
        b.box("Metal", (math.cos(a) * r, math.sin(a) * r, bowl_z + (0.0006 if i % 2 else 0.0)), (0.012, seg, 0.012), rot_z=a)  # staggered: overlapping ends never coplanar
    slope = math.atan2(depth, r - 0.06)
    for i in range(10):                                                          # ribs from the rim down to the base plate
        a = i / 10 * math.tau
        mid_r = (r + 0.06) / 2
        length = math.hypot(r - 0.06, depth)
        b.box("Metal", (math.cos(a) * mid_r, math.sin(a) * mid_r, bowl_z - depth / 2), (length, 0.008, 0.008), rot_z=a, rot_y=-slope)  # outer end up at the rim, inner end down at the plate
    b.cyl("Metal", (0, 0, bowl_z - depth - 0.0065), 0.07, 0.01, segments=10)     # base plate, 1.5 mm under the rib ends
    b.cyl("Metal", (0, 0, 0.36), 0.014, 0.64)                                    # pole
    for i in range(3):
        a = i / 3 * math.tau
        c = Vector((math.cos(a) * 0.16, math.sin(a) * 0.16, 0.06))
        b.box("Metal", c, (0.3, 0.025, 0.02), rot_z=a)
        b.cyl("Rubber", (math.cos(a) * 0.3, math.sin(a) * 0.3, 0.025), 0.025, 0.02, axis='X', segments=8)
    for i in range(30):                                                          # balls (40 mm) heaped in the bowl
        layer = i // 10
        a = i * 2.39996
        rr = (0.05 + 0.13 * ((i % 10) / 10)) * (1.0 - 0.25 * layer)
        z = bowl_z - depth + 0.033 + layer * 0.035 + rr * 0.35
        b.sphere("Ball", (math.cos(a) * rr, math.sin(a) * rr, z), 0.02, subdiv=1)


def scorer_desk(b):
    """Umpire desk 0.7 x 0.4 m at 0.7 m with a flip scoreboard facing the court (-Y)."""
    b.box("Wood", (0, 0, 0.7), (0.7, 0.4, 0.03))
    for x in (-0.3, 0.3):
        for y in (-0.15, 0.15):
            b.box("Metal", (x, y, 0.3495), (0.03, 0.03, 0.675))                  # leg stands on its foot (no shared faces)
            b.box("Rubber", (x, y, 0.006), (0.04, 0.04, 0.012))
    b.box("Metal", (0, 0.15, 0.2), (0.6, 0.02, 0.02))                           # back stretcher
    tilt = math.radians(-15)
    board = Matrix.Translation((0, 0.04, 0.716)) @ Matrix.Rotation(tilt, 4, 'X')
    def on_board(mat, local, size):
        b.box(mat, board @ Vector(local), size, rot_x=tilt)                     # tilted back 15° like a real flip board
    on_board("Rubber", (0, 0, 0.13), (0.42, 0.04, 0.26))                         # body
    on_board("White", (-0.1, -0.024, 0.14), (0.15, 0.006, 0.18))                 # player A card, 1 mm proud of the body
    on_board("Banner", (0.1, -0.024, 0.14), (0.15, 0.006, 0.18))                 # player B card
    on_board("Metal", (0, -0.026, 0.25), (0.38, 0.008, 0.012))                   # ring binder bar


def lounge(b):
    """Waiting lounge 3.5 x 1 m: sofa (seat on the centre line, back at +Y) and a TV on a stand at the +X end."""
    b.box("LoungeFabric", (-0.15, -0.03, 0.21), (2.6, 0.72, 0.4))                # seat base
    for i in range(3):                                                           # seat cushions
        b.box("LoungeFabric", (-0.15 + (i - 1) * 0.86, -0.06, 0.447), (0.84, 0.62, 0.07))  # 2 mm above the base
    b.box("LoungeFabric", (-0.15, 0.37, 0.55), (2.59, 0.18, 0.5))                # back (5 mm in from the base's sides)
    for x in (-1.5, 1.2):
        b.box("LoungeFabric", (x, 0.02, 0.322), (0.16, 0.83, 0.62))              # arms stand on the glides, 5 mm past the seat front
        for y in (-0.3, 0.35):
            b.box("Metal", (x, y, 0.006), (0.05, 0.05, 0.012))                   # feet (floor glides)
    b.box("Metal", (1.62, 0.2, 0.02), (0.3, 0.3, 0.04))                          # TV foot
    b.box("Metal", (1.62, 0.2, 0.47), (0.05, 0.05, 0.86))                        # TV pole
    tv = Matrix.Translation((1.62, 0.2, 1.0)) @ Matrix.Rotation(math.radians(25), 4, 'Z')
    b.box("Rubber", tv @ Vector((0, 0, 0)), (0.7, 0.05, 0.42), rot_z=math.radians(25))     # TV bezel
    b.box("Screen", tv @ Vector((0, -0.028, 0)), (0.64, 0.006, 0.36), rot_z=math.radians(25))  # screen facing -Y


MODELS = [("Barrier", barrier), ("Bench", bench), ("BallBasket", basket), ("ScorerDesk", scorer_desk), ("Lounge", lounge)]


def run(save="", **_):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    out = {}
    for name, fn in MODELS:
        bld = Builder()
        fn(bld)
        root, parts = bld.finish(name)
        out[name] = {"parts": [o.name for o in parts], "tris": sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in parts)}
    if save:
        bpy.ops.wm.save_as_mainfile(filepath=save)
        out["saved"] = save
    return out


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    kw = {argv[i][2:].replace("-", "_"): argv[i + 1] for i in range(0, len(argv) - 1) if argv[i].startswith("--")}
    print("@@JSON@@" + json.dumps(run(**kw)))
