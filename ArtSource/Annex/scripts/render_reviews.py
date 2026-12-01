"""Sequential low-memory Cycles reviews. Invoked by build_annex.py --render-only.
Preview geometry is temporary and is never saved into Annex.blend or FBXs.
"""
import bpy,math,json,sys
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'scripts'))
from build_annex import Build,NAMES
roots={n:bpy.data.objects[n] for n in NAMES}
summary=json.loads((ROOT/'review/summary.json').read_text())
sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=8;sc.cycles.use_denoising=True;sc.cycles.transparent_max_bounces=32
sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=560;sc.render.resolution_y=560;sc.render.resolution_percentage=100
sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.48,.53,.60,1);sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.65
sc.view_settings.view_transform='AgX'
cd=bpy.data.cameras.new('ReviewCamera');cam=bpy.data.objects.new('ReviewCamera',cd);sc.collection.objects.link(cam);sc.camera=cam;cd.type='ORTHO'
lamps=[]
for pos,power,size in [((-3,-5,8),1100,6),((4,3,7),850,5)]:
    ld=bpy.data.lights.new('Softbox','AREA');ld.energy=power;ld.shape='DISK';ld.size=size;o=bpy.data.objects.new(ld.name,ld);sc.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler();lamps.append(o)
def show(names):
    for n,r in roots.items():
        for c in r.children:c.hide_render=n not in names
manifest=[]
def shot(name,pos,target,scale,transparent=False):
    cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cd.ortho_scale=scale
    sc.render.film_transparent=transparent;sc.render.filepath=str(ROOT/'review'/f'{name}.png');bpy.ops.render.render(write_still=True);manifest.append(name+'.png');print('REVIEW_DONE '+name,flush=True)
extras=[]
def keep(r):
    extras.extend(list(r.children));extras.append(r);return r

def clear():
    for o in extras:
        if o.name in bpy.data.objects:bpy.data.objects.remove(o,do_unlink=True)
    extras.clear()
for n in NAMES:
    if '--range' in sys.argv:
        a,z=map(int,sys.argv[sys.argv.index('--range')+1].split(':'))
        if n not in NAMES[a:z]:continue
    if '--tests-only' in sys.argv or '--seats-only' in sys.argv or '--assembly-only' in sys.argv:continue
    if '--remaining' in sys.argv and n not in ('Sign_Changing','DoorMat'):continue
    if '--revision' in sys.argv and n not in ('Annex_Corner','Annex_Entrance','Annex_Partition_Door','NoticeBoard','PlantPot'):continue
    show([n]);s=summary['models'][n];lo,hi=s['bounds'];target=(0,(lo[1]+hi[1])/2,(lo[2]+hi[2])/2);size=max(s['dimensions'])*1.24
    if n=='CoatRail':size=2
    shot(n+'_front',(0,-9,target[2]),target,size)
    shot(n+'_three_quarter',(-5,-8,target[2]+5),target,size*1.12)
    shot(n+'_outside',(0,9,target[2]),target,size,transparent=n.startswith('Annex_'))
if '--models-only' in sys.argv:
    print('MODEL_RENDER_BATCH_COMPLETE',flush=True)
    import os;sys.stdout.flush();sys.stderr.flush();os._exit(0)
show([])
# Actual 3x3 material tests, not merely image mosaics.
for mat,texture in [('AnnexFloor','AnnexFloor'),('Wood','Wood'),('Wall','Wall_Block'),('Plant','Plant'),('Signs','Signs')]:
    if '--revision' in sys.argv or '--seats-only' in sys.argv or '--assembly-only' in sys.argv:continue
    b=Build('Seam');b.quad(mat,[(-3,-3,0),(3,-3,0),(3,3,0),(-3,3,0)],[(0,0),(3,0),(3,3),(0,3)]);keep(b.finish())
    shot('T_'+texture+'_3x3_render',(0,0,10),(0,0,0),6.1);clear()
# Seats with explicit dimensions in side elevation; measurements rather than a different rig.
def label(text,loc,size=.065):
    d=bpy.data.curves.new('Measurement','FONT');d.body=text;d.size=size;d.align_x='CENTER';o=bpy.data.objects.new('Measurement',d);sc.collection.objects.link(o);o.location=loc;o.rotation_euler=cam.rotation_euler;d.materials.append(bpy.data.materials['White']);extras.append(o);return o
for n,edge in [('WaitingChairs',.19),('ChangingBench',.20)]:
    if '--revision' in sys.argv or '--assembly-only' in sys.argv:continue
    show([n]);b=Build('Dimensions')
    # Lines in plane next to seat so they stay visible from the side.
    b.rod('Banner',(-1,-.48,0),(-1,-.48,.45),.006)
    for z in (0,.45):b.rod('Banner',(-1,-.53,z),(-1,-.43,z),.006)
    b.rod('Banner',(-1,-edge,.91),(-1,0,.91),.006)
    for y in (-edge,0):b.rod('Banner',(-1,y,.87),(-1,y,.95),.006)
    keep(b.finish())
    # Set camera first, then orient text to it.
    cam.location=(-5,-.05,.8);cam.rotation_euler=(Vector((0,-.05,.48))-cam.location).to_track_quat('-Z','Y').to_euler()
    label('seat 0.45 m',(-1.03,-.48,.60),.045);label('front <= 0.20 m',(-1.03,-.08,1.02),.055)
    label('open below front edge',(-1.03,.22,.20),.05)
    shot(n+'_seat_measurements',tuple(cam.location),(0,-.05,.48),1.55);clear()
if '--tests-only' in sys.argv or '--seats-only' in sys.argv:
    print('TEST_RENDER_BATCH_COMPLETE',flush=True)
    import os;sys.stdout.flush();sys.stderr.flush();os._exit(0)
show([])
# Game-coordinate assembly: local -Y front maps to +Z after Unity FBX axis conversion.
layout=json.loads((ROOT/'layout.json').read_text());angles={'+z':0,'+x':math.pi/2,'-z':math.pi,'-x':-math.pi/2}
def transform(item):return Matrix.Translation((item['x'],-item['z'],0))@Matrix.Rotation(angles[item['front']],4,'Z')
def instance(root,tr,prefix='Preview'):
    for c in root.children:
        o=bpy.data.objects.new(prefix+'_'+c.name,c.data);sc.collection.objects.link(o);o.matrix_world=tr;o.hide_render=False;extras.append(o)
for i in layout['items']:instance(roots[i['model']],transform(i))
# Floor repeat 2m. One texture UV unit over 2m, no extra exported floor model.
b=Build('PreviewFloor');b.quad('AnnexFloor',[(-17,-7,0),(-11,-7,0),(-11,7,0),(-17,7,0)],[(-8.5,-3.5),(-5.5,-3.5),(-5.5,3.5),(-8.5,3.5)]);keep(b.finish())
# Read-only append of the real ART-001 shared wall and door.
hall=ROOT.parent/'Hall/HallKit.blend'
with bpy.data.libraries.load(str(hall),link=False) as (src,dst):
    dst.objects=[n for n in src.objects if n in ('Wall_Plain','Wall_Door') or n.startswith(('Wall_Plain_','Wall_Door_')) and not n.startswith(('Wall_Plain_Vent','Wall_Plain_Column'))]
hallroots={}
for o in dst.objects:
    if o is None:continue
    if o.name not in sc.objects:sc.collection.objects.link(o)
    o.hide_render=True
    if o.name in ('Wall_Plain','Wall_Door'):hallroots[o.name]=o
for z in (-6,-4,-2,0,2,4,6):instance(hallroots['Wall_Door' if z==0 else 'Wall_Plain'],transform(dict(x=-11,z=z,front='+x')),'HallReference')
# Tiny hall floor strip is just context; hall wall and floor excluded from annex budget.
b=Build('HallContextFloor');b.quad('Rubber',[(-11,-7,-.005),(-8,-7,-.005),(-8,7,-.005),(-11,7,-.005)]);keep(b.finish())
for im in bpy.data.images:
    if im.source=='FILE' and not Path(bpy.path.abspath(im.filepath)).exists():
        p=ROOT.parent/'Hall/export/textures'/Path(im.filepath).name
        if p.exists():im.filepath=str(p)
# Broad, evenly lit game overview at precisely 45 degrees down from SW.
for j,l in enumerate(lamps):
    l.location=((-20,10,14),(-6,-8,14))[j];l.data.energy=4500;l.data.size=12;l.rotation_euler=(Vector((-14,0,0))-l.location).to_track_quat('-Z','Y').to_euler()
sc.render.resolution_x=1440;sc.render.resolution_y=1120;sc.cycles.samples=16
shot('Annex_Assembled_SW',(-30,18,24.7),(-13.5,0,.3),21.5)
# Overlay the clear 1.5m floor strip in a separate review, with door throat marked distinctly.
path_objects=[]
def strip(points,width,mat):
    b=Build('Path_'+str(len(path_objects)))
    for p,q in zip(points,points[1:]):
        a=Vector((p[0],-p[1],.012));c=Vector((q[0],-q[1],.012));d=(c-a).normalized();side=Vector((-d.y,d.x,0))*width/2
        b.quad(mat,[a-side,c-side,c+side,a+side])
    r=b.finish();path_objects.extend(list(r.children));path_objects.append(r)
strip(layout['walking_paths'][0]['points'],1.5,'LoungeFabric')
strip([[-13,-1],[-14,-.2],[-14,.1]],1.5,'LoungeFabric')
strip([[-14,.1],[-14,2.2]],.9,'Banner')
shot('Annex_Assembled_SW_paths',(-30,18,24.7),(-13.5,0,.3),21.5)
shot('Annex_Layout_Top_paths',(-14,0,30),(-14,0,0),18)
# Closer foyer review shows reception work surface, open entrance and hall door.
for o in path_objects:bpy.data.objects.remove(o,do_unlink=True)
shot('Annex_Foyer_SW',(-25,17,17),(-14,3,0),12.8)
manifest=[n+'_'+v+'.png' for n in NAMES for v in ('front','three_quarter','outside')]+['T_'+t+'_3x3_render.png' for t in ('AnnexFloor','Wood','Wall_Block','Plant','Signs')]+[n+'_seat_measurements.png' for n in ('WaitingChairs','ChangingBench')]+['Annex_Assembled_SW.png','Annex_Assembled_SW_paths.png','Annex_Layout_Top_paths.png','Annex_Foyer_SW.png']
assert all((ROOT/'review'/n).exists() for n in manifest),'Missing review render'
(ROOT/'review/render_manifest.json').write_text(json.dumps({'renders':manifest,'camera':{'game_position':[-30,24.7,-18],'look_at':[-13.5,.3,0],'down_angle_degrees':45,'projection':'orthographic'},'seat_evidence':'Measured side elevations; no posed game character used.','path_colors':{'teal':'1.5m routes','red':'specified nominal 0.9m partition doorway (0.9m clear throat)'},'hall_reference':'Read-only ART-001 Wall_Plain and Wall_Door; excluded from layout and budget.'},indent=2))
print('RENDER_COMPLETE '+str(len(manifest)),flush=True)
