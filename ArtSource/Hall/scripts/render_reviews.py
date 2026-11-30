"""Invoked by build_hall_kit.py; can also run headless against HallKit.blend."""
import bpy,math,json,sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
roots={n:bpy.data.objects[n] for n in ['Wall_Plain','Wall_Plain_Vent','Wall_Plain_Column','Wall_Window','Wall_Door','Wall_Corner','Ceiling_Light','Ceiling_Panel']}
sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=12;sc.cycles.use_denoising=True;sc.cycles.transparent_max_bounces=64
sc.render.resolution_x=720;sc.render.resolution_y=720;sc.render.resolution_percentage=100
sc.world.color=(.32,.32,.32);sc.view_settings.view_transform='AgX'
# Studio environment; transparent material is only used for true back faces.
sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.38,.42,.48,1);sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.65
camdata=bpy.data.cameras.new('ReviewCamera');cam=bpy.data.objects.new('ReviewCamera',camdata);sc.collection.objects.link(cam);sc.camera=cam;camdata.type='ORTHO';camdata.lens=40
lamps=[]
for pos,power,size in [((0,-8,11),2100,8),((4,5,10),1700,7),((-7,-2,6),1200,6)]:
    ld=bpy.data.lights.new('Review softbox','AREA');ld.energy=power;ld.shape='DISK';ld.size=size;ob=bpy.data.objects.new(ld.name,ld);sc.collection.objects.link(ob);ob.location=pos;ob.rotation_euler=(Vector((0,0,2))-ob.location).to_track_quat('-Z','Y').to_euler();lamps.append(ob)
def aim(pos,target,scale):
    cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();camdata.ortho_scale=scale
manifest=[]
def shot(name,pos,target,scale):
    if '--outside-only' in sys.argv and not name.endswith('_outside'):return
    sc.render.film_transparent=name.endswith('_outside')
    aim(pos,target,scale);sc.render.filepath=str(ROOT/'review'/f'{name}.png');bpy.ops.render.render(write_still=True);manifest.append(name+'.png')
def show(keep):
    for r in roots.values():
        for o in r.children:o.hide_render=r not in keep
for name,r in roots.items():
    show([r]);r.location=(0,0,0);r.rotation_euler=(0,0,0)
    if name.startswith('Wall'):
        shot(name+'_front',(0,-12,3),(0,0,3),6.8)
        shot(name+'_outside',(0,12,3),(0,0,3),6.8)
        shot(name+'_three_quarter',(7,-11,7),(0,0,3),7.2)
    else:
        shot(name+'_front',(0,-1,-8),(0,0,-.15),2.8)
        shot(name+'_outside',(0,-1,8),(0,0,-.15),2.8)
        shot(name+'_three_quarter',(4,-5,-4),(0,0,-.15),3)
# Four actual orthographic 3x3 material seam-test renders, alongside pixel-exact PNG mosaics.
show([])
for mat,texname in [('Wall','Wall_Block'),('Wainscot','Wainscot'),('Ceiling','Ceiling'),('SportsFloor','SportsFloor')]:
    mesh=bpy.data.meshes.new('Seam_test');mesh.from_pydata([(-3,-3,0),(3,-3,0),(3,3,0),(-3,3,0)],[],[(0,1,2,3)]);mesh.materials.append(bpy.data.materials[mat]);uv=mesh.uv_layers.new()
    for i,co in enumerate([(0,0),(3,0),(3,3),(0,3)]):uv.data[i].uv=co
    ob=bpy.data.objects.new('Seam_test',mesh);sc.collection.objects.link(ob)
    shot('T_'+texname+'_3x3_render',(0,0,10),(0,0,0),6.2)
    bpy.data.objects.remove(ob,do_unlink=True);bpy.data.meshes.remove(mesh)
# Linked instances for joins and full hall; review geometry never saved into source blend/export.
extras=[]
def inst(name,loc=(0,0,0),angle=0):
    r=roots[name]
    from mathutils import Matrix
    tr=Matrix.Translation(loc)@Matrix.Rotation(angle,4,'Z')
    for child in r.children:
        o=bpy.data.objects.new('Preview_'+child.name,child.data);sc.collection.objects.link(o);o.matrix_world=tr;o.hide_render=False;extras.append(o)
def clear():
    for o in extras:bpy.data.objects.remove(o,do_unlink=True)
    extras.clear()
show([])
for label,name in [('Join_Plain_Pair','Wall_Plain'),('Join_Window_Pair','Wall_Window')]:
    inst(name,(-1,0,0));inst(name,(1,0,0));shot(label,(5,-12,6),(0,0,3),7.3);clear()
inst('Wall_Plain',(-1,0,0));inst('Wall_Plain',(0,-1,0),-math.pi/2);inst('Wall_Corner');shot('Join_Inside_Corner',(-8,-10,7),(-.5,-.5,3),7.3);clear()
counts={k:0 for k in roots}
for side,num in [('north',11),('south',11),('east',7),('west',7)]:
    for i in range(num):
        name='Wall_Window' if side=='south' else ('Wall_Door' if side=='west' and i==3 else ('Wall_Plain_Vent' if i%4==1 else ('Wall_Plain_Column' if i%4==3 else 'Wall_Plain')))
        if side=='east':name='Wall_Plain'  # Banner zone on east remains clear of details.
        if side=='north':loc=(-10+2*i,7,0);rot=0
        elif side=='south':loc=(10-2*i,-7,0);rot=math.pi
        elif side=='east':loc=(11,6-2*i,0);rot=-math.pi/2
        else:loc=(-11,-6+2*i,0);rot=math.pi/2
        inst(name,loc,rot);counts[name]+=1
for loc,rot in [((11,7,0),0),((-11,7,0),math.pi/2),((-11,-7,0),math.pi),((11,-7,0),-math.pi/2)]:inst('Wall_Corner',loc,rot);counts['Wall_Corner']+=1
for i in range(11):
    for j in range(7):inst('Ceiling_Panel',(-10+2*i,-6+2*j,6));counts['Ceiling_Panel']+=1
for x in [-8,-8/3,8/3,8]:
    for y in [-4.8,-1.6,1.6,4.8]:inst('Ceiling_Light',(x,y,6));counts['Ceiling_Light']+=1
me=bpy.data.meshes.new('Review_floor');me.from_pydata([(-11,-7,0),(11,-7,0),(11,7,0),(-11,7,0)],[],[(0,1,2,3)]);me.materials.append(bpy.data.materials['SportsFloor']);uv=me.uv_layers.new()
for l in me.loops:p=me.vertices[l.vertex_index].co;uv.data[l.index].uv=(p.x/4,p.y/4)
ob=bpy.data.objects.new('Review_floor',me);sc.collection.objects.link(ob);extras.append(ob)
for ld in lamps:ld.data.energy*=3
sc.render.resolution_x=1440;sc.render.resolution_y=1000;sc.cycles.samples=24
shot('Hall_Assembled',(26,-29,25),(0,0,1.6),32)
summary=json.loads((ROOT/'review/summary.json').read_text())
report={'counts':counts,'triangles':sum(summary[n]['tris']*c for n,c in counts.items()),'floor_preview_triangles_excluded':2,'renders':manifest}
assert sum(counts[n] for n in counts if n.startswith('Wall_') and n!='Wall_Corner')==36
assert counts['Wall_Corner']==4 and counts['Ceiling_Panel']==77 and counts['Ceiling_Light']==16
assert report['triangles']<=60000
if '--outside-only' not in sys.argv:
    (ROOT/'review/assembly_report.json').write_text(json.dumps(report,indent=2));print('ASSEMBLY '+json.dumps(report))
