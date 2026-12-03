"""ART-005 original low-poly exterior kit. No downloads or image generation.
Metres; base-centred pivots; front -Y. Racket grip end and shuttle cork tip at origin.
Run: blender -b -noaudio --threads 2 --python-exit-code 1 -P build_environment.py -- --mode build
Modes: build (geometry/export/QA/source), review, verify (independent FBX read-back).
Flushes and exits explicitly after synchronous file writes to avoid host audio teardown hangs.
"""
import argparse
import json
import math
import os
from pathlib import Path
import random
import sys
import traceback

import bpy
import bmesh
from mathutils import Matrix, Vector

BASE=Path(__file__).resolve().parents[1]
REVIEW=BASE/'review/art005'
ROOT=BASE.parents[1]
sys.path.insert(0,str(ROOT/'ArtSource/Equipment/scripts'))
sys.path.insert(0,'/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts')
import kit
import qa_check
import review_shots

COLOURS={
 'Metal':(.19,.21,.23,1),'White':(.92,.93,.91,1),'Rubber':(.045,.047,.05,1),
 'Net':(.045,.055,.063,1),'Wood':(.47,.31,.16,1),'Glass':(.48,.66,.72,.28),
 'Facade':(.61,.65,.68,1),'Roof':(.255,.265,.275,1),'Grass':(.285,.405,.205,1),
 'Asphalt':(.225,.231,.239,1),'Pavement':(.63,.619,.595,1),'Bark':(.29,.215,.145,1),
 'Leaves':(.21,.36,.13,1),'CarPaint':(.48,.54,.60,1),'CarGlass':(.042,.063,.078,1),
 'CourtGreen':(.17,.423,.325,1),'LampHead':(.94,.94,.86,1)}
kit.MATS.update(COLOURS)
SPEC={
 'Car_Hatchback':(1200,3),'Car_Saloon':(1200,3),'Car_Estate':(1200,3),
 'Tree_Deciduous_A':(400,2),'Tree_Deciduous_B':(400,2),'Tree_Conifer':(250,2),
 'Hedge_2m':(80,1),'LampPost':(250,2),'BikeRack':(300,2),'Bench_Outdoor':(300,2),
 'Canopy_Entrance':(300,3),'Sign_Club':(300,3),'GlassLink':(300,3),
 'Badminton_NetPosts':(300,3),'Badminton_Racket':(150,2),'Shuttle':(60,2)}
EXPECTED={
 **{n:['CarPaint','CarGlass','Metal'] for n in SPEC if n.startswith('Car_')},
 **{n:['Bark','Leaves'] for n in SPEC if n.startswith('Tree_')},
 'Hedge_2m':['Leaves'],'LampPost':['Metal','LampHead'],'BikeRack':['Metal'],
 'Bench_Outdoor':['Wood','Metal'],'Canopy_Entrance':['Roof','Metal'],
 'Sign_Club':['Roof','Metal'],'GlassLink':['Glass','Roof','Metal'],
 'Badminton_NetPosts':['Metal','Net','White'],'Badminton_Racket':['Metal','White'],
 'Shuttle':['White','Wood']}


def box(b,mat,c,s,bevel=0,**rot):
    if not bevel:
        b.box(mat,c,s,**rot); return
    bm=bmesh.new()
    bmesh.ops.create_cube(bm,size=1,matrix=Matrix.Diagonal((*s,1)))
    bmesh.ops.bevel(bm,geom=list(bm.edges),offset=bevel,segments=1,affect='EDGES')
    bmesh.ops.translate(bm,verts=list(bm.verts),vec=Vector(c))
    b.add_bm(mat,bm); bm.free()


def cylinder(b,mat,a,z,r,segments=6,r2=None):
    a,z=Vector(a),Vector(z)
    direction=z-a
    rotation=Vector((0,0,1)).rotation_difference(direction.normalized()).to_matrix().to_4x4()
    bm=bmesh.new()
    bmesh.ops.create_cone(bm,cap_ends=True,segments=segments,radius1=r,
        radius2=r if r2 is None else r2,depth=direction.length+.008,
        matrix=Matrix.Translation((a+z)/2)@rotation)
    b.add_bm(mat,bm); bm.free()


def solid(b,mat,verts,faces):
    bm=bmesh.new(); vs=[bm.verts.new(v) for v in verts]
    for f in faces: bm.faces.new([vs[i] for i in f])
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    b.add_bm(mat,bm); bm.free()


def loft(b,mat,rings,cap=True):
    count=len(rings[0]); vs=[v for ring in rings for v in ring]
    faces=[]
    for j in range(len(rings)-1):
        for i in range(count):
            k=(i+1)%count
            faces.append((j*count+i,j*count+k,(j+1)*count+k,(j+1)*count+i))
    if cap:
        faces.extend([tuple(reversed(range(count))),tuple((len(rings)-1)*count+i for i in range(count))])
    solid(b,mat,vs,faces)


def annulus(b,mat,profile,segments=12,center=(0,0,0)):
    rings=[]
    for r,z in profile:
        rings.append([(center[0]+r*math.cos(i*math.tau/segments),center[1]+r*math.sin(i*math.tau/segments),center[2]+z) for i in range(segments)])
    loft(b,mat,rings+[rings[0]],cap=False)
    # loft's duplicated endpoint ring must be welded, not left as an artificial seam.
    bm=b.bms[mat]
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7)


def polyline_tube(b,mat,path,r=.018,sides=4):
    path=[Vector(v) for v in path]; rings=[]
    for i,c in enumerate(path):
        tangent=(path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized()
        u=Vector((1,0,0))
        if abs(tangent.dot(u))>.95: u=Vector((0,1,0))
        u=(u-tangent*u.dot(tangent)).normalized(); v=tangent.cross(u)
        rings.append([c+r*(u*math.cos(j*math.tau/sides)+v*math.sin(j*math.tau/sides)) for j in range(sides)])
    loft(b,mat,rings)


def car(b,style):
    length={'Hatchback':4.20,'Saloon':4.50,'Estate':4.62}[style]
    front=-length/2; rear=length/2
    # Continuous lower body with real open wheel arches cut into the side profile.
    profile=[(front,.31),(front,.67),(front+.20,.83),(-.92,.91),
             (.92,.91),(rear-.18,.83),(rear,.69),(rear,.31)]
    for cy in [1.32,-1.32]:
        for k in range(7):
            a=k*math.pi/6
            profile.append((cy+.40*math.cos(a),.31+.405*math.sin(a)))
    n=len(profile)
    vertices=[]
    for sign in [-1,1]:
        for y,z in profile:
            width=.9-.12*(max(0,abs(y)-(length/2-.30))/.30)
            vertices.append((sign*width,y,z))
    faces=[tuple(reversed(range(n))),tuple(n+i for i in range(n))]
    faces.extend((i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n))
    solid(b,'CarPaint',vertices,faces)
    if style=='Hatchback':
        outline=[(-.98,.86),(-.42,1.43),(.91,1.45),(1.72,.97),(1.72,.86)]
        roof_y,roof_l,roof_z=.24,1.30,1.443
    elif style=='Saloon':
        outline=[(-1.04,.86),(-.40,1.43),(.68,1.44),(1.42,.88)]
        roof_y,roof_l,roof_z=.14,1.08,1.438
    else:
        outline=[(-1.02,.86),(-.42,1.46),(1.61,1.49),(1.93,1.04),(1.93,.86)]
        roof_y,roof_l,roof_z=.60,1.99,1.483
    n=len(outline)
    vs=[]
    for sign in [-1,1]:
        for y,z in outline:
            width=.82-(z-.86)*.26
            vs.append((sign*width,y,z))
    faces=[tuple(reversed(range(n))),tuple(n+i for i in range(n))]
    faces.extend((i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n))
    solid(b,'CarGlass',vs,faces)
    box(b,'CarPaint',(0,roof_y,roof_z),(1.335,roof_l,.035),bevel=.012)
    # A and B pillars, belt-line and door handles; window panels stay recessed.
    for sign in [-1,1]:
        cylinder(b,'CarPaint',(sign*.819,-1.00,.88),(sign*.670,-.42,1.445),.029,segments=4)
        cylinder(b,'CarPaint',(sign*.808,.25,.90),(sign*.673,.25,1.445),.025,segments=4)
        cylinder(b,'CarPaint',(sign*.812,outline[-2][0],.89),(sign*.665,outline[2][0],outline[2][1]),.033,segments=4)
        box(b,'CarPaint',(sign*.843,.25,.885),(.036,2.65,.045))
        for y in [-.22,.93]: box(b,'Metal',(sign*.908,y,.80),(.025,.16,.028))
        # Original compact mirror pods; embedded at the windscreen sill.
        box(b,'CarPaint',(sign*.892,-.77,1.00),(.18,.22,.11),bevel=.025)
    for y in [-1.32,1.32]:
        for sign in [-1,1]:
            b.cyl('CarGlass',(sign*.84,y,.32),.32,.19,axis='X',segments=8)
            b.cyl('Metal',(sign*.940,y,.32),.19,.018,axis='X',segments=8)
            b.cyl('CarGlass',(sign*.951,y,.32),.083,.014,axis='X',segments=8)
    # Bumpers / grille and inset lamp housings, no plates, badges, text or logos.
    box(b,'CarGlass',(0,front-.006,.42),(1.36,.035,.16),bevel=.015)
    box(b,'CarPaint',(0,rear+.006,.43),(1.45,.035,.16),bevel=.015)
    for sign in [-1,1]:
        box(b,'Metal',(sign*.60,front-.014,.66),(.34,.035,.115),bevel=.012)
        box(b,'Metal',(sign*.62,rear+.014,.66),(.30,.035,.09),bevel=.010)


def tree(b,kind):
    rng=random.Random(510 if kind=='A' else 520)
    if kind=='A':
        crown=[(-.86,-.18,3.8,1.1,1.05,1.22),(.83,.10,3.9,1.05,1.15,1.20),
               (.1,-.82,4.0,1.15,1.05,1.3),(-.12,.80,4.15,1.18,1.15,1.3),
               (-.40,-.18,4.8,1.0,1.0,1.0),(.50,.20,4.8,1.0,1.05,1.04),
               (.0,.0,5.25,.84,.86,.92)]
        branch_ends=[(-.9,-.15,3.6),(.9,.15,3.65),(.0,.8,4.0)]
    else:
        crown=[(-.66,-.20,3.7,.90,.86,1.25),(.66,.16,3.9,.95,.9,1.4),
               (.0,-.61,4.35,.95,.83,1.3),(-.1,.65,4.55,.91,.85,1.3),
               (-.44,-.13,5.20,.85,.85,1.2),(.46,.20,5.3,.86,.8,1.1),
               (.0,.0,5.85,.68,.72,.9)]
        branch_ends=[(-.65,-.2,3.8),(.65,.2,4.0),(.0,.60,4.6)]
    cylinder(b,'Bark',(0,0,.004),(0,0,3.5),.15,segments=7,r2=.067)
    for end in branch_ends: cylinder(b,'Bark',(0,0,2.0),end,.058,segments=5,r2=.024)
    for x,y,z,sx,sy,sz in crown:
        bm=bmesh.new(); bmesh.ops.create_icosphere(bm,subdivisions=1,radius=1)
        for v in bm.verts:
            f=rng.uniform(.90,1.12)
            v.co=Vector((x+v.co.x*sx*f,y+v.co.y*sy*f,z+v.co.z*sz*f))
        b.add_bm('Leaves',bm);bm.free()


def conifer(b):
    cylinder(b,'Bark',(0,0,.004),(0,0,5.6),.13,segments=7,r2=.035)
    for i,(base,r,h) in enumerate([(1.1,1.45,2.2),(2.25,1.14,2.1),(3.45,.83,1.9),(4.65,.51,1.55)]):
        n=8; rings=[]
        for z,rad in [(base,r),(base+.30,r*.87),(base+h-.1,.035)]:
            rings.append([(rad*(1 if k%2==0 else .85)*math.cos((k+.22*i)*math.tau/n),
                           rad*(1 if k%2==0 else .85)*math.sin((k+.22*i)*math.tau/n),z+(0 if k%2==0 else .05)) for k in range(n)])
        loft(b,'Leaves',rings)


def hedge(b):
    # Same end section at +/-1 m; only the middle section is offset for clipped-leaf relief.
    section=[(-.36,0),(.36,0),(.42,.20),(.42,.91),(.30,1.1),(-.30,1.1),(-.42,.91),(-.42,.20)]
    rings=[]
    for i,x in enumerate([-1,0,1]):
        rings.append([(x,y+(0.025*math.sin(j*1.7) if i==1 else 0),z+(0.025*math.cos(j*2.1) if i==1 and z>.5 else 0)) for j,(y,z) in enumerate(section)])
    loft(b,'Leaves',rings)


def lamp(b):
    b.cyl('Metal',(0,0,.04),.14,.08,segments=8)
    cylinder(b,'Metal',(0,0,.05),(0,0,5.64),.066,segments=8,r2=.038)
    cylinder(b,'Metal',(0,0,5.58),(0,-.24,5.84),.038,segments=8)
    cylinder(b,'Metal',(0,-.20,5.83),(0,-.88,5.94),.034,segments=8)
    box(b,'Metal',(0,-.90,5.94),(.31,.72,.12),bevel=.025)
    box(b,'LampHead',(0,-.91,5.882),(.25,.60,.014))


def rack(b):
    for y in [-.30,.30]:box(b,'Metal',(0,y,.025),(2.40,.07,.05))
    for x in [-1.0,-.50,0,.50,1.0]:
        polyline_tube(b,'Metal',[(x,-.30,.025),(x,-.30,.64),(x,-.19,.80),
            (x,.19,.80),(x,.30,.64),(x,.30,.025)],r=.019,sides=4)


def bench(b):
    for i in range(5):box(b,'Wood',(0,-.19+i*.09,.437),(1.80,.078,.032))
    for z in [.58,.72,.86]:box(b,'Wood',(0,.26+.18*(z-.5),z),(1.80,.032,.105),rot_x=-math.atan(.18))
    for x in [-.67,.67]:
        for y in [-.18,.19]:box(b,'Metal',(x,y,.218),(.04,.04,.40))
        box(b,'Metal',(x,0,.404),(.045,.48,.046))
        cylinder(b,'Metal',(x,.19,.36),(x,.34,.92),.023,segments=4)
        for y in [-.18,.19]:box(b,'Metal',(x,y,.015),(.10,.09,.03))
        box(b,'Metal',(x,.015,.66),(.045,.47,.035))
        box(b,'Metal',(x,-.17,.54),(.035,.035,.25))


def canopy(b):
    box(b,'Roof',(0,0,2.83),(2.8,1.5,.14),bevel=.025)
    for x in [-1.23,1.23]:
        b.cyl('Metal',(x,-.57,.025),.095,.05,segments=8)
        cylinder(b,'Metal',(x,-.57,.03),(x,-.57,2.80),.042,segments=8)
    box(b,'Metal',(0,-.57,2.77),(2.55,.08,.08))
    box(b,'Metal',(0,-.725,2.77),(2.70,.022,.09))


def sign(b):
    # Front board face -0.10; frame -0.125. Unity text sits at -0.14.
    box(b,'Roof',(0,0,1.5),(3.54,.20,1.34))
    for x in [-1.4,1.4]:box(b,'Metal',(x,0,.46),(.15,.15,.92))
    for x in [-1.78,1.78]:box(b,'Metal',(x,0,1.5),(.04,.25,1.4))
    for z in [.82,2.18]:box(b,'Metal',(0,.004,z),(3.53,.25,.04))


def link(b):
    box(b,'Roof',(0,0,2.95),(3.0,1.3,.10))
    for x in [-1.47,1.47]:
        box(b,'Glass',(x,0,1.47),(.018,1.24,2.80))
        for y in [-.622,0,.622]:box(b,'Metal',(x,y,1.46),(.045,.045,2.92))
        for z in [.055,2.86]:box(b,'Metal',(x,0,z),(.05,1.28,.05))


def net(b):
    for x in [-3.05,3.05]:
        b.cyl('Metal',(x,0,.024),.18,.048,segments=8)
        cylinder(b,'Metal',(x,0,.03),(x,0,1.535),.025,segments=8)
    # A coarse geometric open weave reads as a net at game distance without alpha textures.
    # Textile ribbons are intentionally single surfaces; use a two-sided Net material.
    for i in range(39):
        x=-3.03+i*6.06/38; sag=.026*(1-(x/3.05)**2)
        solid(b,'Net',[(x-.005,0,.79),(x+.005,0,.79),(x+.005,0,1.525-sag),(x-.005,0,1.525-sag)],[(0,1,2,3)])
    for i in range(8):
        z=.80+i*.100
        solid(b,'Net',[(-3.03,.004,z-.004),(3.03,.004,z-.004),(3.03,.004,z+.004),(-3.03,.004,z+.004)],[(0,1,2,3)])
    # One continuous closed tape mesh, with a restrained 20 mm sag at the centre.
    rings=[[(x,-.014,z-.04),(x,.014,z-.04),(x,.014,z),(x,-.014,z)]
           for x,z in [(-3.06,1.55),(-1.52,1.53),(1.52,1.53),(3.06,1.55)]]
    loft(b,'White',rings)


def racket(b):
    b.cyl('White',(0,0,.0775),.0145,.155,segments=6)
    cylinder(b,'Metal',(0,0,.149),(0,0,.416),.0042,segments=6)
    center=Vector((0,0,.532)); rings=[]; n=12
    for i in range(n):
        a=i*math.tau/n; c=center+Vector((.102*math.cos(a),0,.134*math.sin(a)))
        radial=Vector((math.cos(a),0,math.sin(a)))
        rings.append([c+.0034*(radial*math.cos(j*math.tau/3)+Vector((0,1,0))*math.sin(j*math.tau/3)) for j in range(3)])
    # Closed loop, no caps, common first and last ring welded after construction.
    loft(b,'Metal',rings+[rings[0]],cap=False)
    bm=b.bms['Metal'];bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7)
    for sign in [-1,1]:cylinder(b,'Metal',(0,0,.36),(sign*.053,0,.418),.003,segments=4)
    vs=[(.102*math.cos(i*math.tau/n),0,.532+.134*math.sin(i*math.tau/n)) for i in range(n)]
    solid(b,'White',vs,[tuple(range(n))])  # requested single flat string-bed face


def shuttle(b):
    # Rounded cork tip and eight separate closed feather blades, with daylight between.
    # Tetrahedral feather laminae preserve a hollow, fanned silhouette within 60 triangles.
    n=6
    vs=[(0,0,0)]
    vs += [(.009*math.cos(i*math.tau/n),.009*math.sin(i*math.tau/n),.004) for i in range(n)]
    vs += [(.012*math.cos(i*math.tau/n),.012*math.sin(i*math.tau/n),.024) for i in range(n)]
    fs=[]
    for i in range(n):
        k=(i+1)%n
        fs += [(0,1+k,1+i),(1+i,1+k,1+n+k,1+n+i)]
    fs.append(tuple(1+n+i for i in range(n)))
    solid(b,'Wood',vs,fs)
    for i in range(8):
        a=(i+.5)*math.tau/8
        vs=[(.010*math.cos(a),.010*math.sin(a),.020),
            (.031*math.cos(a-.30),.031*math.sin(a-.30),.081),
            (.031*math.cos(a+.30),.031*math.sin(a+.30),.081),
            (.032*math.cos(a),.032*math.sin(a),.085)]
        solid(b,'White',vs,[(0,1,2),(0,3,1),(0,2,3),(1,3,2)])


BUILDERS={
 'Car_Hatchback':lambda b:car(b,'Hatchback'),'Car_Saloon':lambda b:car(b,'Saloon'),
 'Car_Estate':lambda b:car(b,'Estate'),'Tree_Deciduous_A':lambda b:tree(b,'A'),
 'Tree_Deciduous_B':lambda b:tree(b,'B'),'Tree_Conifer':conifer,'Hedge_2m':hedge,
 'LampPost':lamp,'BikeRack':rack,'Bench_Outdoor':bench,'Canopy_Entrance':canopy,
 'Sign_Club':sign,'GlassLink':link,'Badminton_NetPosts':net,'Badminton_Racket':racket,'Shuttle':shuttle}


def clear():
    for ob in list(bpy.data.objects):bpy.data.objects.remove(ob,do_unlink=True)
    bpy.context.scene.unit_settings.system='METRIC'
    bpy.context.scene.unit_settings.scale_length=1
    bpy.context.preferences.filepaths.save_version=0


def export(root,parts):
    bpy.ops.object.select_all(action='DESELECT')
    for ob in [root]+parts:ob.select_set(True)
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(filepath=str(BASE/'export'/f'{root.name}.fbx'),use_selection=True,
        object_types={'EMPTY','MESH'},global_scale=1,apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
        bake_space_transform=False,use_mesh_modifiers=True,mesh_smooth_type='FACE',
        add_leaf_bones=False,bake_anim=False,path_mode='AUTO',use_custom_props=True)


def finish(b,name):
    for bm in b.bms.values():
        if bm.faces:
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
            bmesh.ops.triangulate(bm,faces=list(bm.faces))
    root,parts=b.finish(name)
    for ob in parts:
        mat=ob.data.materials[0]
        mat.diffuse_color=COLOURS[mat.name]
        shader=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        shader.inputs['Alpha'].default_value=COLOURS[mat.name][3]
        if mat.name=='Glass': mat.surface_render_method='DITHERED'
        shader.inputs['Roughness'].default_value=.28 if mat.name in ['CarPaint','CarGlass','Glass'] else .65
        shader.inputs['Metallic'].default_value=.65 if mat.name=='Metal' else (.3 if mat.name=='CarPaint' else 0)
        mat.use_backface_culling=False
        if mat.name in ['CarGlass','Glass']:
            for p in ob.data.polygons:p.use_smooth=False
    # Shared kit grouping, followed by unique per-model UVs, no lightmap overlaps.
    bpy.ops.object.select_all(action='DESELECT')
    for ob in parts:ob.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.015,scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    root['front_axis']='Blender -Y'
    root['source']='ART-005; original procedural geometry; no external assets'
    return root,parts


def metrics(root,parts):
    bpy.context.view_layer.update()
    points=[ob.matrix_world@v.co for ob in parts for v in ob.data.vertices]
    lo=[min(p[i] for p in points) for i in range(3)]
    hi=[max(p[i] for p in points) for i in range(3)]
    tris={ob.name:len(ob.data.polygons) for ob in parts}
    return dict(triangles=sum(tris.values()),triangle_counts=tris,
        materials=sorted(ob.data.materials[0].name for ob in parts),
        vertices=sum(len(ob.data.vertices) for ob in parts),bounds_min_m=lo,bounds_max_m=hi,
        dimensions_m=[hi[i]-lo[i] for i in range(3)],
        fbx_bytes=(BASE/'export'/f'{root.name}.fbx').stat().st_size)


def build():
    clear(); reports={}; checks={}
    for i,(name,fn) in enumerate(BUILDERS.items()):
        b=kit.Builder();fn(b);root,parts=finish(b,name)
        export(root,parts)
        m=metrics(root,parts); limit,materials=SPEC[name]
        assert m['triangles']<=limit,(name,m['triangles'],limit)
        assert len(parts)<=materials,(name,len(parts),materials)
        assert set(m['materials'])==set(EXPECTED[name]),(name,m['materials'])
        assert abs(m['bounds_min_m'][2])<1e-4,(name,'ground pivot',m['bounds_min_m'])
        q=qa_check.run(objects=[ob.name for ob in parts],profile='game')
        checks[name]=q;m['qa_pass']=q['pass'];reports[name]=m
        (REVIEW/'qa.json').write_text(json.dumps(checks,indent=2))
        (REVIEW/'metrics.json').write_text(json.dumps(reports,indent=2))
        print('MODEL '+name+' '+json.dumps(m),flush=True)
        print('QA '+name+' '+json.dumps(dict(passed=q['pass'],errors=q['errors'],warnings=q['warnings'])),flush=True)
        # Separate collections in a useful source layout; exports/QA ran at root origin.
        coll=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(coll)
        for ob in [root]+parts:
            for current in list(ob.users_collection):current.objects.unlink(ob)
            coll.objects.link(ob)
        root.location=((i%4)*9,(i//4)*10,0)
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Environment.blend'))
    summary={n:dict(pass_=q['pass'],errors=q['errors'],warnings=q['warnings']) for n,q in checks.items()}
    (REVIEW/'qa_summary.json').write_text(json.dumps(summary,indent=2))
    # Allow reports/source to be inspected on failures, while returning a failing process code.
    assert all(q['pass'] for q in checks.values()),'Required QA failed; see qa.json'


def open_source():
    bpy.ops.wm.open_mainfile(filepath=str(BASE/'Environment.blend'))
    return {n:(bpy.data.objects[n],list(bpy.data.objects[n].children)) for n in SPEC}


def reviews():
    models=open_source();sc=bpy.context.scene
    sc.render.engine='BLENDER_WORKBENCH'
    sc.world.color=(.16,.19,.23)
    sh=sc.display.shading;sh.background_type='WORLD';sh.light='STUDIO'
    sh.studio_light='paint.sl';sh.show_shadows=True;sh.show_specular_highlight=True
    sh.show_cavity=True;sh.cavity_type='BOTH';sh.color_type='MATERIAL'
    sc.view_settings.view_transform='AgX'
    review_shots.DIRS.update(front=(0,-1,.12),right=(1,0,.12),three_quarter=(1,-1,.65))
    output={}
    for name,(root,parts) in models.items():
        output[name]=review_shots.run(objects=[ob.name for ob in parts],out=str(REVIEW/(name+'.png')),
                                      views=['front','right','three_quarter'],mode='material',res=512)
        print('REVIEW '+name,flush=True)
    site_review(models)
    (REVIEW/'reviews.json').write_text(json.dumps(output,indent=2))


def site_review(models):
    sc=bpy.context.scene
    for ob in sc.objects:ob.hide_render=True
    # Use a compact real-scale selection of site props rather than changing the Unity scene.
    layout={'Car_Hatchback':((-2.5,0,0),0),'Car_Estate':((0,0,0),0),
            'Tree_Deciduous_A':((3.8,1.8,0),0),'LampPost':((-4.3,2.7,0),0),
            'Sign_Club':((-.1,3.8,0),0),'Hedge_2m':((4.8,2.0,0),math.pi/2),
            'BikeRack':((-3.2,4.5,0),0),'Bench_Outdoor':((4.8,4.4,0),0)}
    for name,(position,yaw) in layout.items():
        root,parts=models[name];root.location=position;root.rotation_euler.z=yaw
        for ob in parts:ob.hide_render=False
    # Per-instance colours only for this review; exported cars all share tintable CarPaint.
    for name,col in [('Car_Hatchback',(.13,.25,.43,1)),('Car_Estate',(.57,.60,.60,1))]:
        ob=next(o for o in models[name][1] if o.name.endswith('_CarPaint'))
        mat=ob.data.materials[0].copy();mat.diffuse_color=col;ob.data.materials[0]=mat
    b=kit.Builder()
    box(b,'Asphalt',(0,.8,-.055),(13,13,.10))
    box(b,'Pavement',(0,4.9,-.001),(13,3.0,.10))
    box(b,'Grass',(4.9,1.5,-.001),(2.5,3.5,.10))
    for x in [-3.75,-1.25,1.25]:box(b,'White',(x,-.1,.005),(.065,5,.008))
    box(b,'White',(-1.25,2.40,.005),(5.05,.065,.008))
    _,parts=b.finish('ReviewSite')
    for ob in parts:ob.hide_render=False;ob.data.materials[0].diffuse_color=COLOURS[ob.data.materials[0].name]
    # Camera is exactly 15 m from its aim, 45 degrees down.
    cd=bpy.data.cameras.new('SiteReviewCamera');cam=bpy.data.objects.new('SiteReviewCamera',cd)
    sc.collection.objects.link(cam);sc.camera=cam
    aim=Vector((0,1.4,2.0));offset=Vector((.6,-1,math.sqrt(1.36))).normalized()*15
    cam.location=aim+offset;cam.rotation_euler=(-offset).to_track_quat('-Z','Y').to_euler()
    cd.lens=32;cd.clip_end=200
    sc.render.resolution_x=1500;sc.render.resolution_y=1100;sc.render.resolution_percentage=100
    sc.render.image_settings.file_format='PNG';sc.render.filepath=str(REVIEW/'site_overhead.png')
    sc.display.shading.color_type='MATERIAL';sc.display.shading.show_cavity=True
    sc.display.shading.show_shadows=True
    bpy.ops.render.render(write_still=True)
    (REVIEW/'site_camera.json').write_text(json.dumps(dict(distance_m=15,pitch_degrees=45,
        aim_m=list(aim),camera_m=list(cam.location),lens_mm=32),indent=2))


def verify():
    reports={};original=json.loads((REVIEW/'metrics.json').read_text())
    for name in SPEC:
        clear()
        # Remove stale materials so names reflect exactly what each FBX contains.
        for mat in list(bpy.data.materials):bpy.data.materials.remove(mat)
        bpy.ops.import_scene.fbx(filepath=str(BASE/'export'/f'{name}.fbx'))
        root=bpy.data.objects[name];parts=list(root.children)
        assert root.type=='EMPTY' and root.parent is None and root.location.length<1e-5
        assert {ob.name for ob in parts}=={name+'_'+m for m in EXPECTED[name]}
        assert len(bpy.context.scene.objects)==1+len(parts)
        assert all(ob.type=='MESH' and len(ob.material_slots)==1 and
                   ob.data.materials[0].name==ob.name[len(name)+1:] for ob in parts)
        assert all(abs(v-1)<1e-5 for ob in [root]+parts for v in ob.scale)
        m=metrics(root,parts)
        assert m['triangles']==original[name]['triangles']
        assert max(abs(a-b) for a,b in zip(m['dimensions_m'],original[name]['dimensions_m']))<1e-4
        reports[name]=dict(passed=True,triangles=m['triangles'],children=sorted(ob.name for ob in parts),
                           dimensions_m=m['dimensions_m'])
        print('VERIFIED '+name,flush=True)
    (REVIEW/'fbx_roundtrip.json').write_text(json.dumps(reports,indent=2))


if __name__=='__main__':
    argv=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    parser=argparse.ArgumentParser();parser.add_argument('--mode',choices=['build','review','verify'],default='build')
    args=parser.parse_args(argv);code=0
    try:
        REVIEW.mkdir(parents=True,exist_ok=True);(BASE/'export').mkdir(parents=True,exist_ok=True)
        {'build':build,'review':reviews,'verify':verify}[args.mode]()
    except BaseException:
        traceback.print_exc();code=1
    finally:
        print('ART005_PROCESS_EXIT '+str(code),flush=True)
        sys.stdout.flush();sys.stderr.flush();os._exit(code)
