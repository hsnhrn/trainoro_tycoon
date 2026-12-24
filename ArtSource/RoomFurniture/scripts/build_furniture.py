"""Blender -b -t 2 --python-exit-code 1 -P build_furniture.py
Builds, measures, checks and exports all nine ART-007 props. Run render_reviews.py
against the resulting blend for review images. Dimensions below use Blender XYZ.
"""
import json
import math
import sys
from pathlib import Path

import bpy
import bmesh
from mathutils import Matrix, Vector
from bpy_extras.io_utils import axis_conversion

ROOT = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT.parent / 'Annex/scripts'))
from build_annex import Build, COLORS, qa_check, export_asset

M, W, R, F, S = 'Metal', 'Wood', 'Rubber', 'LoungeFabric', 'Screen'
WHITE, C, G, T = 'White', 'CafeFabric', 'GymMat', 'ShowerTile'
IDENTITY = Matrix.Identity(4)


def transform(x, y, angle):
    return Matrix.Translation((x, y, 0)) @ Matrix.Rotation(angle, 4, 'Z')


class Furniture(Build):
    def __init__(self, name):
        super().__init__(name)
        self.landmarks = {}
        self.moving_parts = []

    def part(self, name, pivot):
        """Build a child in model coordinates, with its own rest pivot."""
        child = type(self)(name)
        child.landmarks = self.landmarks
        self.moving_parts.append((child, Vector(pivot)))
        return child

    def finish(self, origin=(0, 0, 0)):
        root = super().finish()
        origin = Vector(origin)
        root.location = origin
        offset = Matrix.Translation(-origin)
        for mesh in root.children:
            mesh.data.transform(offset)
        for builder, pivot in self.moving_parts:
            part = builder.finish(pivot)
            part.parent = root
            part.location = pivot - origin
        return root

    def pad(self, mat, x, y, z, width, depth, height, radius, tr=IDENTITY, mark=None):
        """Rounded rectangle with an eased top and bottom; z denotes top surface."""
        bm = self.bm(mat)
        rings = []
        lip = min(.012, height * .18, radius * .4)
        for inset, level in [(lip, z-height), (0, z-height+lip), (0, z-lip), (lip, z)]:
            ring = []
            for corner, (sx, sy) in enumerate([(1, 1), (-1, 1), (-1, -1), (1, -1)]):
                for i in range(3):
                    a = (corner + i/2) * math.pi/2
                    p = (x + sx*(width/2-radius) + (radius-inset)*math.cos(a),
                         y + sy*(depth/2-radius) + (radius-inset)*math.sin(a), level)
                    ring.append(bm.verts.new(tr @ Vector(p)))
            rings.append(ring)
        bm.faces.new(rings[0][::-1])
        for low, high in zip(rings, rings[1:]):
            for i in range(len(low)):
                j = (i+1) % len(low)
                bm.faces.new([low[i], low[j], high[j], high[i]])
        bm.faces.new(rings[-1])
        if mark:
            points = [v.co for ring in rings for v in ring]
            bounds = [[round(fn(p[i] for p in points), 4) for i in range(3)] for fn in (min,max)]
            lo, hi = bounds
            self.landmarks[mark] = dict(bounds_xyz=bounds, centre_x_depth_top=[
                round((lo[0]+hi[0])/2,4), round(-(lo[1]+hi[1])/2,4), hi[2]])

    def tube(self, mat, a, end, radius, end_radius=None, n=8):
        a, end = Vector(a), Vector(end)
        axis = end-a
        tr = Matrix.Translation((a+end)/2) @ axis.to_track_quat('Z','Y').to_matrix().to_4x4()
        self.cyl(mat,(0,0,0),radius,axis.length,n,r2=end_radius,tr=tr)

    def vessel(self, mat, x, y, bottom, height, radius, n=12, base_ratio=.72):
        # A continuous closed section with a recessed open well and a rim.
        bm = self.bm(mat)
        rings = []
        for r,z in [(base_ratio*radius,bottom),(radius,bottom+height),
                    (.83*radius,bottom+height),(.63*radius,bottom+height*.19)]:
            rings.append([bm.verts.new((x+r*math.cos(2*math.pi*i/n),
                                        y+r*math.sin(2*math.pi*i/n),z)) for i in range(n)])
        bm.faces.new(rings[0][::-1])
        for a,b in zip(rings,rings[1:]):
            for i in range(n):
                j=(i+1)%n
                bm.faces.new([a[i],a[j],b[j],b[i]])
        bm.faces.new(rings[-1])


def mesh_children(root):
    return [obj for obj in root.children_recursive if obj.type == 'MESH']


def export_furniture(root, path):
    kwargs = dict(preset='unity', objects=[root.name], out=str(path), no_anim=True)
    if not any(obj.type == 'EMPTY' for obj in root.children):
        return export_asset.run(**kwargs)

    # Blender's FBX Apply Transform also transforms child empties recursively,
    # which offsets nested pivots. Convert every node's local basis and every
    # mesh once, then write the same Y-up FBX header without applying it again.
    basis = axis_conversion(to_forward='-Z', to_up='Y').to_4x4()
    inverse = basis.inverted()
    transforms = {obj: obj.matrix_basis.copy() for obj in [root,*root.children_recursive]}
    sources = {obj: obj.data for obj in mesh_children(root)}
    copies = {}
    try:
        for obj, transform in transforms.items():
            obj.matrix_basis = basis @ transform @ inverse
        for obj, source in sources.items():
            copies[obj] = source.copy()
            copies[obj].transform(basis)
            obj.data = copies[obj]
        bpy.context.view_layer.update()
        return export_asset.run(**kwargs, set=['use_space_transform=false','bake_space_transform=false'])
    finally:
        for obj, exported in copies.items():
            obj.data = sources[obj]
            bpy.data.meshes.remove(exported)
        for obj, transform in transforms.items():
            obj.matrix_basis = transform


# Café counter (ART-007 front counter). STAFF-004: it now stands at the front of a 2.0 m deep footprint, with a back
# bar and shelves at the back and a 1.05 m staff aisle between them (depth 0.25 to 1.30: walkable for people, who keep
# 0.25 m from obstacles), so wherever it is placed the barista has room. The counter itself is unchanged, moved 1.30 m forward.
COUNTER_SHIFT = -1.30


def cafe_counter(b):
    o = COUNTER_SHIFT
    b.pad(M,0,o-.335,.11,1.88,.59,.11,.025)
    b.pad(W,0,o-.332,.996,1.93,.648,.90,.023)
    for i in range(24):
        b.box(W,(-.92+i*.080,o-.659,.53),(.046,.015,.805))
    b.pad(WHITE,0,o-.35,1.05,2,.7,.061,.03,mark='countertop')
    # Espresso group with a steam wand and a cup resting in its drip tray.
    b.pad(M,-.60,o-.33,1.078,.43,.33,.032,.025)
    b.box(M,(-.6,o-.238,1.205),(.39,.13,.28),bevel=.016)
    b.pad(M,-.60,o-.32,1.35,.42,.29,.088,.022)
    b.cyl(M,(-.62,o-.387,1.25),.037,.041,12)
    b.tube(M,(-.6,o-.4,1.246),(-.535,o-.46,1.246),.009)
    b.tube(M,(-.445,o-.37,1.279),(-.426,o-.38,1.146),.007)
    b.vessel(WHITE,-.62,o-.39,1.076,.069,.035)
    for x in (-.22,-.125,-.03):
        b.vessel(WHITE,x,o-.30,1.047,.078,.038)
    # Glass vitrine. Metal uprights and rails outline the case at game scale.
    b.pad(M,.49,o-.35,1.084,.72,.36,.038,.019)
    for x in (.151,.829):
        for y in (-.192,-.508):
            b.box(M,(x,o+y,1.205),(.017,.017,.25))
    b.box('Glass',(.49,o-.510,1.204),(.664,.008,.245))
    for x in (.154,.826):
        b.box('Glass',(x,o-.35,1.204),(.009,.296,.238))
    b.pad('Glass',.49,o-.35,1.34,.707,.35,.012,.014)
    for y in (-.189,-.512):
        b.box(M,(.49,o+y,1.33),(.697,.023,.013))
    for x in (.29,.49,.69):
        for y in (-.267,-.421):
            b.pad(W,x,o+y,1.139,.145,.105,.058,.043)
    back_bar(b)


def back_bar(b):
    """STAFF-004: the back bar against the wall: cupboards, a worktop with a grinder, two shelves of cups and jars."""
    b.box(M,(0,-.12,.05),(1.90,.21,.10))
    b.box(W,(0,-.125,.48),(1.96,.24,.76))
    for x in (-.735,-.245,.245,.735):
        b.box(W,(x,-.249,.48),(.46,.010,.62))
        b.box(M,(x+(.17 if x<0 else -.17),-.258,.70),(.016,.012,.10))
    b.box(WHITE,(0,-.13,.88),(2.0,.26,.04))
    # Grinder with a glass bean hopper, cups, a milk jug.
    b.box(M,(-.55,-.12,1.03),(.17,.17,.26))
    b.vessel('Glass',-.55,-.12,1.16,.12,.065,8)
    for x in (-.25,-.15):
        b.vessel(WHITE,x,-.12,.90,.07,.04,8)
    b.vessel(M,.10,-.12,.90,.13,.045,8)
    # Shelf uprights stand on the worktop at the wall; two shelves span between them.
    for x in (-.965,.965):
        b.box(M,(x,-.03,1.45),(.03,.03,1.10))
    for z in (1.285,1.685):
        b.box(W,(0,-.11,z),(1.90,.20,.03))
    for i in range(4):
        b.vessel(WHITE,-.60+i*.40,-.11,1.30,.075,.038,8)
    for i in range(3):
        b.vessel('Glass',-.50+i*.50,-.11,1.70,.16,.05,8)


def cafe_table(b):
    b.pad(W,0,-.72,.75,.73,.73,.045,.12,mark='tabletop')
    b.cyl(M,(0,-.72,.021),.21,.042,24,r2=.175)
    b.tube(M,(0,-.72,.032),(0,-.72,.717),.041)
    for idx,(x,y,angle) in enumerate([(0,-.12,0),(0,-1.32,math.pi),
                                      (-.6,-.72,math.pi/2),(.6,-.72,-math.pi/2)]):
        tr=transform(x,y,angle)
        b.pad(C,0,0,.45,.35,.24,.052,.044,tr,'chair_'+str(idx+1))
        for side in (-1,1):
            for fore in (-1,1):
                # Feet tuck under the cushion and leave the seat front clear.
                start=(side*.144,fore*.093,.014)
                end=(side*.119,fore*.072,.413)
                b.tube(M,tr@Vector(start),tr@Vector(end),.012,n=8)
                b.cyl(R,(start[0],start[1],.012),.015,.024,10,tr=tr)
            b.tube(M,tr@Vector((side*.127,.069,.41)),tr@Vector((side*.127,.10 if idx==0 else .13,.696)),.011,n=8)
        offset=.10 if idx==0 else .132
        b.box(W,(0,offset,.646),(.35,.035,.15),tr,bevel=.013)


def bike(b):
    for y in (-.052,-.948):
        b.tube(M,(-.23,y,.046),(.23,y,.046),.034)
        for side in (-1,1):
            b.pad(R,side*.213,y,.065,.074,.104,.065,.02)
    b.tube(M,(0,-.055,.052),(0,-.949,.054),.033)
    b.tube(M,(0,-.105,.075),(0,-.408,.425),.035)
    b.tube(M,(0,-.40,.41),(0,-.251,.82),.028)
    b.pad(R,0,-.25,.85,.25,.275,.058,.08,mark='saddle')
    # Flywheel, axle caps and asymmetric opposed cranks.
    b.tube(M,(-.061,-.665,.314),(.061,-.665,.314),.235,n=32)
    for side in (-1,1):
        b.tube(R,(side*.055,-.665,.314),(side*.074,-.665,.314),.182,n=24)
        b.tube(M,(side*.070,-.665,.314),(side*.082,-.665,.314),.065,n=16)
    b.tube(M,(0,-.39,.42),(0,-.66,.319),.073)
    b.tube(M,(0,-.89,.055),(0,-.668,.335),.037)
    b.tube(M,(0,-.66,.33),(0,-.764,1.066),.033)
    crank = b.part('ExerciseBike_Crank', (0,-.405,.398))
    crank.tube(M,(-.119,-.405,.398),(.119,-.405,.398),.028)
    for side in (-1,1):
        y=-.405+side*.117
        z=.398+side*.055
        crank.tube(M,(side*.114,-.405,.398),(side*.114,y,z),.015)
        pedal = crank.part('ExerciseBike_PedalL' if side > 0 else 'ExerciseBike_PedalR',
                          (side*.156,y,z))
        pedal.pad(R,side*.156,y,z+.016,.102,.091,.031,.013)
        b.tube(M,(side*.006,-.76,1.033),(side*.192,-.75,1.049),.016)
        b.tube(R,(side*.192,-.75,1.049),(side*.19,-.632,1.107),.022)
    tr=Matrix.Translation((0,-.765,1.088)) @ Matrix.Rotation(-.36,4,'X')
    b.pad(M,0,0,.042,.19,.15,.082,.026,tr)
    b.pad(S,0,0,.044,.154,.109,.008,.014,tr)


def bench(b):
    b.pad(F,0,-.70,.45,.34,1.20,.081,.046,mark='bench_pad')
    for y in (-.18,-1.17):
        b.pad(R,0,y,.048,.48,.115,.048,.021)
        b.box(M,(0,y,.212),(.075,.075,.341),bevel=.007)
    b.box(M,(0,-.68,.353),(.09,1.10,.062),bevel=.008)
    for side in (-1,1):
        x=side*.47
        b.pad(M,x,-.234,.053,.115,.465,.053,.02)
        b.box(M,(x,-.115,.612),(.062,.066,1.13),bevel=.005)
        b.box(M,(x,-.158,1.059),(.069,.1,.041),bevel=.005)
        b.box(M,(x,-.193,1.085),(.063,.021,.062),bevel=.004)
    b.box(M,(0,-.112,.24),(.945,.063,.057),bevel=.005)
    bar = b.part('WeightBench_Bar', (0,-.155,1.093))
    bar.tube(M,(-.7,-.155,1.093),(.7,-.155,1.093),.017,n=16)
    for side in (-1,1):
        for x,r,thick in [(.547,.155,.037),(.598,.13,.04),(.644,.052,.024)]:
            bar.tube(R if x<.62 else M,(side*(x-thick/2),-.155,1.093),
                   (side*(x+thick/2),-.155,1.093),r,n=24)


def cup(b):
    b.vessel('CupTeal', 0, 0, -.0465, .093, .032, n=16, base_ratio=1)


def dumbbell(b):
    b.cyl('DumbbellSteel', (0,0,0), .013, .126, 16)
    for sign in (-1,1):
        b.cyl('DumbbellRubber', (0,0,sign*.077), .052, .039, 16)


def gym_mat(b):
    b.pad(G,0,-.90,.03,.90,1.80,.03,.061)
    # Shallow moulded grip ribs at both ends.
    for sign in (-1,1):
        for i in range(6):
            b.box(G,(0,-.9+sign*(.828-i*.031),.029),(.74,.012,.008),bevel=.002)


def treatment(b):
    for x in (-.69,.69):
        b.pad(M,x,-.35,.054,.15,.58,.054,.028)
        for side in (-1,1):
            b.tube(M,(x,-.35+side*.23,.042),(x*.89,-.35+side*.18,.532),.027)
    b.box(M,(0,-.35,.294),(1.34,.065,.069),bevel=.009)
    for x in (-.65,.65):
        b.tube(M,(x,-.55,.29),(x,-.15,.29),.024)
    b.pad(W,0,-.35,.543,1.79,.647,.054,.048)
    b.pad(F,.2175,-.35,.62,1.465,.7,.086,.041,mark='main_pad')
    b.pad(F,-.7375,-.35,.62,.425,.70,.086,.041)
    b.pad(WHITE,-.748,-.35,.677,.236,.51,.061,.064,mark='pillow')


def office(b):
    b.pad(W,0,-.35,.74,1.4,.70,.043,.033,mark='desktop')
    for x in (-.622,.622):
        for y in (-.074,-.619):
            b.box(M,(x,y,.353),(.044,.045,.706),bevel=.005)
        b.box(M,(x,-.35,.679),(.060,.565,.043))
    b.box(M,(0,-.079,.626),(1.253,.031,.081),bevel=.005)
    b.pad(M,.15,-.232,.757,.235,.161,.021,.023)
    b.box(M,(.15,-.224,.85),(.044,.033,.195),bevel=.006)
    b.box(M,(.15,-.237,.997),(.502,.04,.306),bevel=.009)
    b.box(S,(.15,-.259,1.0),(.474,.009,.268),bevel=.003)
    b.pad(M,.13,-.482,.757,.348,.112,.02,.014)
    for i in range(3):
        b.pad(WHITE,-.414,-.405,.744+i*.004,.22,.278,.007,.006,
              transform(0,0,.029*i))
    # Five-star swivel base with wheels tucked underneath each spoke.
    b.tube(M,(0,-1,.075),(0,-1,.427),.036)
    for i in range(5):
        a=2*math.pi*i/5
        x,y=.218*math.cos(a),-1+.218*math.sin(a)
        b.tube(M,(.01*math.cos(a),-1+.01*math.sin(a),.119),(x,y,.062),.021)
        b.tube(S,(x-.016,y,.033),(x+.016,y,.033),.033,n=16)
    b.pad(S,0,-1,.45,.444,.408,.062,.07,mark='office_seat')
    b.tube(M,(0,-1.13,.402),(0,-1.221,.699),.025)
    b.box(S,(0,-1.221,.703),(.423,.056,.282),bevel=.024)


def shelf(b):
    for x in (-.48,.48):
        for y in (-.021,-.399):
            b.box(M,(x,y,1),(.04,.04,2),bevel=.003)
    for z in (.12,.68,1.27,1.945):
        b.pad(M,0,-.21,z,.965,.42,.034,.012)
    for x,y,z,w,d,h in [(-.238,-.215,.12,.362,.31,.303),(.194,-.21,.12,.425,.326,.348),
                           (.225,-.219,1.27,.361,.29,.258)]:
        b.box(W,(x,y,z+h/2-.002),(w,d,h),bevel=.006)
        b.box(W,(x,y,z+h),(w+.014,d+.015,.033),bevel=.004)
        b.box(M,(x,y-d/2-.003,z+h*.72),(.095,.009,.023),bevel=.003)
    # Ball pail with a dense crown of regulation-size practice balls.
    x,y=-.219,-.217
    b.vessel(F,x,y,.677,.251,.139,20)
    b.cyl(WHITE,(x,y,.893),.117,.04,20)
    for i in range(-2,3):
        for j in range(-2,3):
            dx=.041*(i+.5*(j%2))
            dy=.036*j
            if math.hypot(dx,dy)>.106: continue
            bm=b.bm(WHITE)
            bmesh.ops.create_icosphere(bm,subdivisions=1,radius=.022,
                matrix=Matrix.Translation((x+dx,y+dy,.916+.009*(1-math.hypot(dx,dy)/.11))))
    # Spare blades standing in a short rack, handles upward.
    b.pad(W,.216,-.207,.781,.355,.193,.105,.019)
    for x in (.128,.295):
        b.tube(F,(x,-.210,.847),(x,-.224,.847),.08,n=20)
        b.box(W,(x,-.217,.962),(.032,.023,.124),bevel=.008)
    for i in range(3):
        b.tube(F,(-.397,-.195,1.309+i*.075),(-.026,-.195,1.309+i*.075),.040,n=12)


def shower(b):
    b.pad(WHITE,0,-.45,.073,.90,.9,.073,.026)
    # Recessed grout bed and individual large-format tile faces.
    b.box(M,(0,-.022,1.081),(.9,.044,2.038))
    for side in (-1,1):
        b.box(M,(side*.433,-.467,1.08),(.034,.845,2.039))
    for row in range(6):
        z=.075+(row+.5)*.337
        for col in range(2):
            b.box(T,((col-.5)*.417,-.045,z),(.412,.012,.332))
            for side in (-1,1):
                b.box(T,(side*.415,-(.052+(col+.5)*.417),z),(.012,.412,.332))
    b.pad(WHITE,0,-.865,.098,.829,.06,.03,.012)
    b.cyl(M,(.225,-.67,.074),.049,.011,12)
    for i in (-1,0,1):
        b.box(R,(.225,-.67+.013*i,.080),(.061,.005,.004))
    for z in (1.01,1.79):
        b.tube(M,(0,-.048,z),(0,-.094,z),.027)
    b.tube(M,(0,-.089,.998),(0,-.089,1.907),.012)
    b.tube(M,(0,-.089,1.901),(0,-.24,1.935),.014)
    b.tube(M,(0,-.24,1.939),(0,-.24,1.891),.014)
    b.cyl(M,(0,-.24,1.882),.091,.033,16,r2=.04)
    b.tube(M,(-.108,-.095,1.008),(.111,-.095,1.008),.024)
    b.tube(M,(-.083,-.048,1.008),(-.083,-.096,1.008),.02)
    b.tube(M,(.082,-.048,1.008),(.082,-.096,1.008),.02)


MODELS = {
    'CafeCounter': (cafe_counter,(2,2.0,2.0)), 'CafeTable': (cafe_table,(1.5,1.5,.75)),
    'ExerciseBike': (bike,(.5,1,1.15)), 'WeightBench': (bench,(1.4,1.3,1.25)),
    'GymMat': (gym_mat,(.9,1.8,.03)), 'TreatmentBed': (treatment,(1.9,.7,.66)),
    'OfficeDesk': (office,(1.4,1.25,1.15)), 'StorageShelf': (shelf,(1,.42,2)),
    'ShowerStall': (shower,(.9,.9,2.1))}


HELD_PROPS = {'Cup': (cup,150), 'Dumbbell': (dumbbell,200)}
HELD_COLORS = dict(CupTeal=(.19,.62,.60,1), DumbbellRubber=(.056,.076,.085,1),
                   DumbbellSteel=(.39,.45,.46,1))


def held_materials():
    for name, colour in HELD_COLORS.items():
        if not bpy.data.materials.get(name):
            mat = bpy.data.materials.new(name)
            mat.diffuse_color = colour
            mat.use_nodes = True
            mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value = colour


def materials():
    palette = dict(COLORS, CafeFabric=(.54,.199,.101,1), GymMat=(.038,.169,.181,1),
                   ShowerTile=(.69,.81,.80,1))
    for name in (M,W,R,F,S,WHITE,C,G,T,'Glass'):
        colour=palette[name]
        m=bpy.data.materials.new(name)
        m.diffuse_color=colour
        m.use_nodes=True
        bs=m.node_tree.nodes.get('Principled BSDF')
        bs.inputs['Base Color'].default_value=colour
        bs.inputs['Metallic'].default_value=.8 if name==M else 0
        bs.inputs['Roughness'].default_value=.27 if name==M else .65
        if name=='Glass':
            bs.inputs['Alpha'].default_value=colour[3]


def main():
    (ROOT/'review').mkdir(exist_ok=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    materials()
    scene=bpy.context.scene
    scene.unit_settings.system='METRIC'
    report={}
    for i,(name,(make,goal)) in enumerate(MODELS.items()):
        b=Furniture(name)
        make(b)
        root=b.finish()
        parts=mesh_children(root)
        result=qa_check.run(objects=[o.name for o in parts],profile='game')
        bpy.context.view_layer.update()
        pts=[o.matrix_world @ v.co for o in parts for v in o.data.vertices]
        lo,hi=[[round(fn(p[k] for p in pts),5) for k in range(3)] for fn in (min,max)]
        dims=[round(h-l,5) for l,h in zip(lo,hi)]
        tris=sum(len(o.data.polygons) for o in parts)
        material_names=sorted({o.data.materials[0].name for o in parts})
        path=ROOT/'export'/f'{name}.fbx'
        assert export_furniture(root,path)['ok']
        if name=='CafeTable':
            for index in range(1,5):
                seat=b.landmarks['chair_'+str(index)]
                a,c=seat['bounds_xyz']
                axis=1 if index<=2 else 0
                seat['forward_edge_from_centre_m']=round((c[axis]-a[axis])/2,4)
        if name=='TreatmentBed':
            a,c=b.landmarks['main_pad']['bounds_xyz']
            b.landmarks['front_edge_at_model_midpoint_x_depth_top']=[0,-a[1],c[2]]
        report[name]=dict(dimensions_m=dims,bounds_xyz=[lo,hi],triangles=tris,
            materials=material_names,fbx_bytes=path.stat().st_size,
            landmarks_m=b.landmarks,qa_pass=result['pass'],errors=result['errors'],
            warnings=result['warnings'],boundary_edges=sum(o['boundary_edges'] for o in result['objects'].values()),
            nonmanifold_edges=sum(o['nonmanifold_edges'] for o in result['objects'].values()))
        print('CHECK',name,dims,tris,result['errors'],flush=True)
        report[name]['within_limits'] = (all(abs(d-g)<=.05001 for d,g in zip(dims,goal))
            and lo[2]>=0 and abs(lo[0]+hi[0])<.001 and abs(hi[1])<.003
            and tris <= (1200 if name=='ShowerStall' else 2500)
            and len(material_names)<=4)
        # Arrange only in the working scene; FBXs above each have an identity root.
        root.location=((i%3-1)*2.65,(1-i//3)*2.8,0)
    held_materials()
    for i, (name, (make, budget)) in enumerate(HELD_PROPS.items()):
        builder = Furniture(name)
        make(builder)
        root = builder.finish()
        parts = mesh_children(root)
        result = qa_check.run(objects=[obj.name for obj in parts], profile='game')
        assert result['pass'] and sum(len(obj.data.polygons) for obj in parts) <= budget, result
        assert export_furniture(root,ROOT/'export'/f'{name}.fbx')['ok']
        root.location=((i+1)*.2, -4.55, .08)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'RoomFurniture.blend'))
    total=sum(item['triangles'] for item in report.values())
    (ROOT/'review/qa.json').write_text(json.dumps(dict(total_triangles=total,models=report),indent=2)+'\n')
    assert total<=14000 and all(r['within_limits'] and r['qa_pass'] and not r['boundary_edges'] and
                                not r['nonmanifold_edges'] for r in report.values())


def run_and_exit(action):
    # Portable Blender's audio/add-on teardown can stall in background mode.
    import os
    import traceback
    code=0
    try:
        action()
    except Exception:
        traceback.print_exc()
        code=1
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(code)


if __name__=='__main__':
    run_and_exit(main)
