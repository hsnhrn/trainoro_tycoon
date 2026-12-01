"""ART-003 reproducible static kit. Blender -b --python-exit-code 1 -P this.py -- --hard-exit
Run make_textures.py with system python first. One Blender process; QA + exports then exits.
Use --render-only with Annex.blend to render reviews in a separate, sequential process.
Axes: Blender (x,y,z) => game (x,z,-y). Local front -Y => game +Z before layout rotation.
"""
import bpy,bmesh,sys,math,json
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[1]
HELP=Path('/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills')
sys.path.insert(0,str(HELP/'blender-asset-qa/scripts'));import qa_check
sys.path.insert(0,str(HELP/'blender-export-pipelines/scripts'));import export_asset
COLORS={'Wall':(.72,.71,.67,1),'Metal':(.23,.26,.28,1),'Glass':(.35,.58,.65,.16),'Wood':(.62,.43,.26,1),'Rubber':(.05,.05,.055,1),'White':(.95,.95,.95,1),'Banner':(.7,.07,.09,1),'LoungeFabric':(.12,.42,.45,1),'Screen':(.05,.08,.12,1),'Locker':(.25,.39,.45,1),'Trophy':(.68,.44,.10,1),'AnnexFloor':(.70,.72,.72,1),'Signs':(1,1,1,1),'Plant':(.2,.4,.15,1)}
TEX={'Wall':'Wall_Block','Wood':'Wood','AnnexFloor':'AnnexFloor','Signs':'Signs','Plant':'Plant'}
NAMES=['Annex_Wall_Plain','Annex_Wall_Window','Annex_Entrance','Annex_Corner','Annex_Partition','Annex_Partition_Door','ReceptionDesk','WaitingChairs','TrophyCabinet','NoticeBoard','PlantPot','LockerBank','ChangingBench','CoatRail','Sign_Reception','Sign_Changing','DoorMat']
def materials():
    for name,col in COLORS.items():
        m=bpy.data.materials.new(name);m.use_fake_user=True;m.use_nodes=True;m.diffuse_color=col;m.use_backface_culling=name not in ('Glass','Plant')
        nt=m.node_tree;bs=nt.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=col;bs.inputs['Roughness'].default_value=.65
        if name in ('Metal','Trophy'):bs.inputs['Metallic'].default_value=.8;bs.inputs['Roughness'].default_value=.27
        if name=='Locker':bs.inputs['Metallic'].default_value=.4;bs.inputs['Roughness'].default_value=.46
        if name in TEX:
            tex=nt.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(ROOT/'export/textures'/f'T_{TEX[name]}.png'));nt.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
            if name=='Plant':nt.links.new(tex.outputs['Alpha'],bs.inputs['Alpha'])
        geo=nt.nodes.new('ShaderNodeNewGeometry');trans=nt.nodes.new('ShaderNodeBsdfTransparent');mix=nt.nodes.new('ShaderNodeMixShader')
        if m.use_backface_culling:
            nt.links.new(geo.outputs['Backfacing'],mix.inputs[0]);nt.links.new(bs.outputs[0],mix.inputs[1]);nt.links.new(trans.outputs[0],mix.inputs[2]);nt.links.new(mix.outputs[0],nt.nodes.get('Material Output').inputs['Surface'])
        if name=='Glass':
            bs.inputs['Alpha'].default_value=1;mix.inputs[0].default_value=.15;nt.links.new(trans.outputs[0],mix.inputs[1]);nt.links.new(bs.outputs[0],mix.inputs[2]);nt.links.new(mix.outputs[0],nt.nodes.get('Material Output').inputs['Surface'])
class Build:
    def __init__(self,name):self.name=name;self.bms={};self.explicit={}
    def bm(self,mat):
        if mat not in self.bms:self.bms[mat]=bmesh.new()
        return self.bms[mat]
    def quad(self,mat,pts,uvs=None):
        bm=self.bm(mat);f=bm.faces.new([bm.verts.new(p) for p in pts])
        if uvs:
            uv=bm.loops.layers.uv.verify()
            for l,co in zip(f.loops,uvs):l[uv].uv=co
            self.explicit[f]=True
    def wall(self,mat,a,c,z0,z1,y=0):self.quad(mat,[(a,y,z0),(c,y,z0),(c,y,z1),(a,y,z1)])
    def box(self,mat,c,s,tr=None,bevel=0):
        bm=self.bm(mat);mx=Matrix.Translation(c)@Matrix.Diagonal((*s,1));mx=tr@mx if tr else mx
        if bevel:
            tmp=bmesh.new();bmesh.ops.create_cube(tmp,size=1,matrix=mx);bmesh.ops.bevel(tmp,geom=list(tmp.edges),offset=bevel,segments=1,affect='EDGES');me=bpy.data.meshes.new('tmp');tmp.to_mesh(me);bm.from_mesh(me);tmp.free();bpy.data.meshes.remove(me)
        else:bmesh.ops.create_cube(bm,size=1,matrix=mx)
    def cyl(self,mat,c,r,depth,segments=10,r2=None,tr=None):
        mx=Matrix.Translation(c);mx=tr@mx if tr else mx
        bmesh.ops.create_cone(self.bm(mat),cap_ends=True,cap_tris=True,segments=segments,radius1=r,radius2=r if r2 is None else r2,depth=depth,matrix=mx)
    def rod(self,mat,a,c,r=.012):
        a,c=Vector(a),Vector(c);d=c-a;tr=Matrix.Translation((a+c)/2)@d.to_track_quat('Z','Y').to_matrix().to_4x4();self.cyl(mat,(0,0,0),r,d.length,tr=tr)
    def finish(self):
        root=bpy.data.objects.new(self.name,None);bpy.context.collection.objects.link(root)
        for mat,bm in self.bms.items():
            bm.normal_update();uv=bm.loops.layers.uv.verify()
            for f in bm.faces:
                if f in self.explicit:continue
                ax=max(range(3),key=lambda k:abs(f.normal[k]));u,v=[(1,2),(0,2),(0,1)][ax]
                for l in f.loops:l[uv].uv=(l.vert.co[u],l.vert.co[v]) # UV0 = metres, repeat intentional
            # Triangulate once for exact FBX/source parity and no n-gons.
            bmesh.ops.triangulate(bm,faces=list(bm.faces))
            me=bpy.data.meshes.new(self.name+'_'+mat);bm.to_mesh(me);bm.free();me.materials.append(bpy.data.materials[mat]);ob=bpy.data.objects.new(me.name,me);bpy.context.collection.objects.link(ob);ob.parent=root
        return root

def leaf_frame(b,hinge,angle,width=.875,height=2.16,glass=True,side=1):
    tr=Matrix.Translation((hinge,.035,0))@Matrix.Rotation(math.radians(angle),4,'Z');cx=side*width/2
    for x,z,w,h in [(cx,.045,width,.07),(cx,height-.035,width,.07),(cx-width/2+.023,(height+.01)/2,.046,height-.15),(cx+width/2-.023,(height+.01)/2,.046,height-.15)]:b.box('Metal',(x,0,z),(w,.055,h),tr)
    if glass:
        pts=[tr@Vector(p) for p in [(cx-width/2+.046,0,.08),(cx+width/2-.046,0,.08),(cx+width/2-.046,0,height-.07),(cx-width/2+.046,0,height-.07)]];b.quad('Glass',pts)
    else:b.box('Wood',(cx,0,height/2),(width-.07,.035,height-.10),tr)
    # Handles intersect their standoffs, not coplanar with the leaf.
    hx=cx+side*(width/2-.12);hy=-1 if glass else 1
    for z in (.97,1.17):b.box('Metal',(hx,hy*.048,z),(.020,.07,.020),tr)
    b.box('Metal',(hx,hy*.085,1.07),(.026,.026,.23),tr)

def build_models():
    roots={}
    for name in NAMES:
        b=Build(name)
        if name=='Annex_Wall_Plain':
            b.wall('Metal',-1,1,0,.10);b.wall('Wall',-1,1,.10,3)
        elif name=='Annex_Wall_Window':
            b.wall('Metal',-1,1,0,.10);b.wall('Wall',-1,1,.1,.9);b.wall('Wall',-1,1,2.4,3)
            for a,c in [(-1,-.93),(.93,1)]:b.wall('Wall',a,c,.9,2.4)
            for x in (-.94,.94):b.box('Metal',(x,.035,1.65),(.06,.08,1.5))
            for z in (.93,2.37):b.box('Metal',(0,.035,z),(1.83,.08,.06))
            b.box('Metal',(0,.035,1.65),(.04,.08,1.39));b.box('Metal',(0,-.045,.89),(2,.18,.04))
            for a,c in [(-.91,-.02),(.02,.91)]:b.wall('Glass',a,c,.96,2.34,y=.035)
        elif name=='Annex_Entrance':
            for a,c in [(-1,-.9),(.9,1)]:b.wall('Wall',a,c,0,2.2)
            b.wall('Wall',-1,1,2.2,3)
            for x in (-.95,.95):b.box('Metal',(x,.035,1.1),(.1,.10,2.2))
            b.box('Metal',(0,.035,2.23),(2,.10,.06))
            leaf_frame(b,-.925,-71,side=1);leaf_frame(b,.925,90,side=-1)
        elif name=='Annex_Corner':
            b.wall('Metal',.006,.06,0,3,-.006);b.quad('Metal',[(.006,-.006,0),(.006,-.006,3),(.006,-.06,3),(.006,-.06,0)])
        elif name=='Annex_Partition':
            b.box('Wall',(0,.05,1.2),(2,.1,2.4))
            for y in (-.008,.108):b.box('Metal',(0,y,.045),(2,.016,.09))
        elif name=='Annex_Partition_Door':
            for x in (-.73,.73):b.box('Wall',(x,.05,1.2),(.54,.1,2.4))
            b.box('Wall',(0,.05,2.255),(.92,.1,.29))
            for x in (-.48,.48):b.box('Metal',(x,.05,1.0525),(.06,.15,2.095))
            b.box('Metal',(0,.05,2.125),(1,.15,.05))
            # Opens into changing room (positive local Y) so foyer junction stays clear.
            leaf_frame(b,-.485,90,width=.925,height=2.08,glass=False,side=1)
        elif name=='ReceptionDesk':
            b.box('Wood',(0,-.29,.50),(2.12,.11,1.0))
            for x in (-1.035,1.035):b.box('Wood',(x,.04,.48),(.09,.71,.96))
            b.box('White',(0,-.25,1.025),(2.2,.30,.05),bevel=.012)
            b.box('Wood',(0,.16,.725),(2.10,.48,.05),bevel=.008)
            for x in (-.72,0,.72):b.box('Metal',(x,-.351,.49),(.015,.016,.80))
            b.box('Metal',(.40,.16,.765),(.3,.20,.035),bevel=.005);b.box('Metal',(.40,.20,.86),(.045,.045,.18))
            b.box('Metal',(.40,.20,1.01),(.49,.055,.29),bevel=.008)
            b.box('Screen',(.40,.232,1.01),(.435,.012,.235))
            b.cyl('Metal',(-.72,-.25,1.067),.065,.035,12,r2=.045);b.cyl('Metal',(-.72,-.25,1.094),.012,.025,8)
        elif name=='WaitingChairs':
            b.box('Metal',(0,.06,.33),(1.70,.065,.065))
            for x in (-.65,.65):
                b.box('Metal',(x,.06,.19),(.045,.055,.34));b.box('Metal',(x,0,.025),(.075,.52,.05),bevel=.008)
            for x in (-.6,0,.6):
                b.box('Metal',(x,.06,.385),(.05,.06,.11));b.box('LoungeFabric',(x,0,.425),(.50,.38,.05),bevel=.018)
                for dx in (-.19,.19):b.box('Metal',(x+dx,.18,.56),(.025,.025,.40))
                b.box('LoungeFabric',(x,.175,.685),(.50,.055,.30),bevel=.018)
        elif name=='TrophyCabinet':
            for x in (-.5,.5):b.box('Metal',(x,.13,.06),(.065,.065,.12))
            b.box('Wood',(0,.185,.94),(1.18,.04,1.70))
            for x in (-.575,.575):b.box('Wood',(x,0,.94),(.05,.4,1.72))
            for z in (.14,.64,1.14,1.775):b.box('Wood',(0,-.005,z),(1.10,.36,.05))
            b.wall('Glass',-.55,.55,.165,1.75,y=-.19)
            for x in (-.55,.55):b.box('Metal',(x,-.195,.96),(.025,.025,1.62))
            b.box('Metal',(0,-.205,.98),(.018,.03,1.55));b.box('Metal',(.065,-.21,.94),(.025,.05,.12))
            for k,z in enumerate((.165,.665,1.165)):
                for x in (-.28,.28):
                    b.box('Wood',(x,0,z+.025),(.22,.18,.05),bevel=.008)
                    b.cyl('Trophy',(x,0,z+.07),.075,.045,12,r2=.045)
                    b.cyl('Trophy',(x,0,z+.145),.025,.12,10)
                    b.cyl('Trophy',(x,0,z+.25),.035,.10,12,r2=.12)
                    # Visible bowl interior, no overlapping disk at lip.
                    b.cyl('Trophy',(x,0,z+.312),.12,.026,12,r2=.115)
        elif name=='NoticeBoard':
            # Floor-level mounting datum; board centre at 1.5 m.
            b.box('Metal',(0,.025,1.5),(1.2,.06,.90),bevel=.012)
            b.box('Wood',(0,-.013,1.5),(1.10,.018,.80))
            for i,(x,z) in enumerate([(-.32,1.65),(-.01,1.60),(.32,1.65),(-.28,1.30),(.20,1.29)]):
                b.box('White' if i%2==0 else 'Banner',(x,-.027,z),(.22,.012,.24))
                b.box('Banner',(x,-.037,z+.095),(.018,.012,.018))
        elif name=='PlantPot':
            b.cyl('Rubber',(0,0,.19),.14,.38,16,r2=.20)
            b.cyl('Rubber',(0,0,.375),.185,.018,16)
            for i in range(7):
                angle=i*2.399;tip=Vector((.22*math.cos(angle),.22*math.sin(angle),.78+.055*i))
                b.rod('Wood',(0,0,.375),tip,.008)
                for j in range(2):
                    base=Vector((0,0,.375)).lerp(tip,.63+j*.25);d=Vector((math.cos(angle+j),math.sin(angle+j),.65))*.26;side=Vector((-d.y,d.x,0)).normalized()*.065
                    b.quad('Plant',[base-side,base+side,base+d+side,base+d-side],[(0,0),(1,0),(1,1),(0,1)])
        elif name=='LockerBank':
            b.box('Metal',(0,.02,.095),(1.2,.42,.19))
            b.box('Locker',(0,.227,1.04),(1.18,.05,1.70))
            for x in (-.582,.582):b.box('Locker',(x,0,1.04),(.036,.5,1.72))
            for z in (.195,1.88):b.box('Locker',(0,0,z),(1.12,.48,.04))
            for x in (-.45,-.15,.15,.45):
                b.box('Locker',(x,-.23,1.04),(.284,.035,1.62),bevel=.006)
                for z in (.40,.46,1.62,1.68):b.box('Metal',(x,-.252,z),(.16,.012,.012))
                b.box('Metal',(x+.085,-.265,1.08),(.022,.035,.15),bevel=.004)
        elif name=='ChangingBench':
            for x in (-.58,.58):
                for y in (-.13,.13):b.box('Metal',(x,y,.21),(.045,.045,.42))
                b.box('Metal',(x,0,.39),(.065,.38,.045))
            b.box('Metal',(0,.11,.21),(1.18,.035,.035))
            for y in (-.145,0,.145):b.box('Wood',(0,y,.425),(1.6,.11,.05),bevel=.008)
        elif name=='CoatRail':
            b.box('Wood',(0,.025,1.7),(1.6,.05,.13),bevel=.008)
            for x in (-.65,-.39,-.13,.13,.39,.65):
                b.rod('Metal',(x,0,1.72),(x,-.12,1.67),.012);b.rod('Metal',(x,-.12,1.67),(x,-.145,1.73),.012)
        elif name.startswith('Sign_'):
            b.box('Metal',(0,.018,1.6),(.4,.036,.4),bevel=.01)
            u0=0 if name=='Sign_Reception' else .5
            b.quad('Signs',[(-.19,-.0015,1.41),(.19,-.0015,1.41),(.19,-.0015,1.79),(-.19,-.0015,1.79)],[(u0,.25),(u0+.5,.25),(u0+.5,.75),(u0,.75)])
        elif name=='DoorMat':
            b.box('Rubber',(0,0,.004),(1.8,1,.008),bevel=.002)
            for x in [-.84+i*.07 for i in range(25)]:b.box('Metal',(x,0,.008),(.012,.9,.002))
        roots[name]=b.finish()
    return roots

def make_layout():
    items=[]
    def put(model,x,z,front):items.append(dict(model=model,x=x,z=z,front=front))
    for z in range(-6,7,2):put('Annex_Entrance' if z==-4 else ('Annex_Wall_Window' if z in (-6,2,4) else 'Annex_Wall_Plain'),-17,z,'+x')
    for x in (-16,-14,-12):
        put('Annex_Wall_Window' if x==-14 else 'Annex_Wall_Plain',x,7,'-z');put('Annex_Wall_Window' if x==-16 else 'Annex_Wall_Plain',x,-7,'+z')
        put('Annex_Partition_Door' if x==-14 else 'Annex_Partition',x,1,'-z')
    put('Annex_Corner',-17,-7,'+z');put('Annex_Corner',-17,7,'+x')
    for m,x,z,f in [('ReceptionDesk',-13.6,-5.7,'+z'),('WaitingChairs',-11.45,-3.45,'-x'),('TrophyCabinet',-11.25,-5.65,'-x'),('NoticeBoard',-14.4,-6.98,'+z'),('Sign_Reception',-12,-6.98,'+z'),('PlantPot',-16.5,-6.5,'+z'),('DoorMat',-16.35,-4.14,'+x'),('LockerBank',-16.70,5.7,'+x'),('LockerBank',-15.6,6.70,'-z'),('LockerBank',-12.5,6.70,'-z'),('ChangingBench',-15.3,3.9,'+x'),('ChangingBench',-12.7,3.9,'-x'),('CoatRail',-11.02,4,'-x'),('Sign_Changing',-15.1,1.11,'+z')]:put(m,x,z,f)
    data={'coordinate_system':{'axes':'X east, Z north, Y up','floor_y':0,'front':'local Blender -Y','wall_uv0':'metres','floor_uv':'game x/2,z/2; 2m repeat'},'items':items,'walking_paths':[{'name':'entrance_to_hall','width':1.5,'points':[[-17,-4.14],[-15.25,-4.14],[-13.0,-1.0],[-11,0]]},{'name':'foyer_to_changing','width':1.5,'points':[[-13,-1],[-14,-.2],[-14,1]],'door_clear_width':.9}],'notes':['Mounting props have floor-level pivots; do not add height offset.','No annex wall at x=-11 and no ceiling. Hall geometry is preview only.','Partition doorway narrows to the specified 0.9m. Entrance leaves 71 (approximately 70) and 90 degrees inward.']}
    (ROOT/'layout.json').write_text(json.dumps(data,indent=2));return data

def main():
    for d in ('review','export'): (ROOT/d).mkdir(parents=True,exist_ok=True)
    if '--render-only' in sys.argv:
        exec(compile((ROOT/'scripts/render_reviews.py').read_text(),str(ROOT/'scripts/render_reviews.py'),'exec'),globals());return
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    for m in list(bpy.data.materials):bpy.data.materials.remove(m)
    materials();roots=build_models();layout=make_layout();summary={};qa={};exports={}
    for n,r in roots.items():
        parts=list(r.children);pts=[v.co for o in parts for v in o.data.vertices];lo=[min(p[i] for p in pts) for i in range(3)];hi=[max(p[i] for p in pts) for i in range(3)]
        summary[n]={'tris':sum(len(o.data.polygons) for o in parts),'materials':[o.data.materials[0].name for o in parts],'dimensions':[round(hi[i]-lo[i],4) for i in range(3)],'bounds':[lo,hi]}
        qa[n]=qa_check.run(objects=[o.name for o in parts],profile='game')
        exports[n]=export_asset.run(preset='unity',objects=[n],out=str(ROOT/'export'/f'{n}.fbx'),no_anim=True)
        print('MODEL '+n+' '+json.dumps({'tris':summary[n]['tris'],'pass':qa[n]['pass'],'errors':qa[n]['errors']}),flush=True)
    total=sum(summary[i['model']]['tris'] for i in layout['items'])
    report={'models':summary,'layout_items':len(layout['items']),'whole_annex_tris':total,'budget':15000}
    for fn,data in [('summary.json',report),('qa.json',qa),('export_report.json',exports)]: (ROOT/'review'/fn).write_text(json.dumps(data,indent=2))
    bpy.context.scene.unit_settings.system='METRIC';bpy.context.scene.unit_settings.scale_length=1
    for im in bpy.data.images:
        if im.source=='FILE':im.filepath='//export/textures/'+Path(im.filepath).name
    bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Annex.blend'))
    print('ANNEX_SUMMARY '+json.dumps(report),flush=True)
    assert all(v['pass'] for v in qa.values()),'QA gate failed: review/qa.json'
    assert all(v['ok'] for v in exports.values()),'Export failed'
    assert total<=15000
    for n,s in summary.items():
        limit=1500 if n in ('Annex_Entrance','Annex_Partition_Door') or not n.startswith('Annex_') else 600
        if n=='TrophyCabinet':limit=2500
        assert s['tris']<=limit,(n,s['tris'],limit)
        assert len(s['materials'])<=4,(n,s['materials'])
if __name__=='__main__':
    try:main()
    except Exception:
        import traceback,os
        traceback.print_exc();sys.stdout.flush();sys.stderr.flush()
        if "--hard-exit" in sys.argv:os._exit(1)
        raise
    if '--hard-exit' in sys.argv:
        import os
        sys.stdout.flush();sys.stderr.flush();os._exit(0)
