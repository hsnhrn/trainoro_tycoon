"""Headless deterministic hall kit, QA, Unity static FBX exports and Cycles reviews.
Run Blender -b --python-exit-code 1 -P this_script.py [-- --skip-renders].
No startup preferences changed. All coordinates are metres; architectural faces face -Y.
"""
import bpy,bmesh,sys,math,json
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[1]
(ROOT/'review').mkdir(parents=True,exist_ok=True)
HELP=Path('/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills')
sys.path.insert(0,str(HELP/'blender-asset-qa/scripts'));import qa_check
sys.path.insert(0,str(HELP/'blender-export-pipelines/scripts'));import export_asset
COLORS={'Wall':(.72,.71,.67,1),'Wainscot':(.075,.115,.18,1),'Ceiling':(.83,.825,.79,1),'SportsFloor':(.43,.18,.13,1),'Metal':(.23,.26,.28,1),'Glass':(.35,.58,.65,1),'Wood':(.43,.29,.17,1),'LightPanel':(.94,.96,1,1)}
TEXTURES={'Wall':'Wall_Block','Wainscot':'Wainscot','Ceiling':'Ceiling','SportsFloor':'SportsFloor'}
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
for dat in list(bpy.data.materials):bpy.data.materials.remove(dat)
for name,col in COLORS.items():
    m=bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=col;m.use_backface_culling=True
    nt=m.node_tree;bs=nt.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=col;bs.inputs['Roughness'].default_value=.75
    if name in TEXTURES:
        tex=nt.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(ROOT/'export/textures'/f'T_{TEXTURES[name]}.png'));tex.image.colorspace_settings.name='sRGB';nt.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
    if name=='Metal':bs.inputs['Metallic'].default_value=.65;bs.inputs['Roughness'].default_value=.35
    if name=='LightPanel':bs.inputs['Emission Color'].default_value=col;bs.inputs['Emission Strength'].default_value=2
    # Cycles backface transparency makes outside review match Unity Cull Back.
    geo=nt.nodes.new('ShaderNodeNewGeometry');trans=nt.nodes.new('ShaderNodeBsdfTransparent');mix=nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(geo.outputs['Backfacing'],mix.inputs[0]);nt.links.new(bs.outputs[0],mix.inputs[1]);nt.links.new(trans.outputs[0],mix.inputs[2]);nt.links.new(mix.outputs[0],nt.nodes.get('Material Output').inputs['Surface'])
    if name=='Glass':
        bs.inputs['Alpha'].default_value=.22
        # Render panes as lightly tinted transparency, independent of refraction.
        tint=nt.nodes.new('ShaderNodeMixShader');nt.links.new(trans.outputs[0],tint.inputs[1]);nt.links.new(bs.outputs[0],tint.inputs[2]);tint.inputs[0].default_value=.16;nt.links.new(tint.outputs[0],mix.inputs[1])
class Build:
    def __init__(self,name):self.name=name;self.bms={k:bmesh.new() for k in COLORS}
    def quad(self,mat,pts):
        bm=self.bms[mat];bm.faces.new([bm.verts.new(p) for p in pts])
    def wall(self,mat,x0,x1,z0,z1,y=0):self.quad(mat,[(x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1)])
    def box(self,mat,c,s,transform=None):
        matrix=Matrix.Translation(c)@Matrix.Diagonal((*s,1))
        bmesh.ops.create_cube(self.bms[mat],size=1,matrix=(transform@matrix if transform else matrix))
    def finish(self):
        root=bpy.data.objects.new(self.name,None);bpy.context.collection.objects.link(root)
        for mat,bm in self.bms.items():
            if not bm.faces:bm.free();continue
            bm.normal_update();uv=bm.loops.layers.uv.verify()
            for f in bm.faces:
                ax=max(range(3),key=lambda k:abs(f.normal[k]));u,v=[(1,2),(0,2),(0,1)][ax]
                for l in f.loops:
                    p=l.vert.co;su,sv=(2,1.2) if mat=='Wainscot' else ((2,2) if mat in ('Wall','Ceiling') else (1,1));l[uv].uv=((p[u]+(1 if u==0 else 0))/su,p[v]/sv)
            me=bpy.data.meshes.new(self.name+'_'+mat);bm.to_mesh(me);bm.free();me.materials.append(bpy.data.materials[mat]);ob=bpy.data.objects.new(me.name,me);bpy.context.collection.objects.link(ob);ob.parent=root
        return root

def lower(b,a=-1,c=1,pad=True):
    b.wall('Metal',a,c,0,.1);b.wall('Wainscot' if pad else 'Wall',a,c,.1,1.2)
def upper(b):b.wall('Wall',-1,1,1.2,6)
roots={}
for name in ['Wall_Plain','Wall_Plain_Vent','Wall_Plain_Column','Wall_Window','Wall_Door','Wall_Corner','Ceiling_Light','Ceiling_Panel']:
    b=Build(name)
    if name.startswith('Wall_Plain'):
        lower(b);upper(b)
        if name.endswith('Vent'):
            # Open grille substrate cut from main face, closed housing intersects at perimeter.
            bm=b.bms['Wall'];f=list(bm.faces)[-1];bmesh.ops.delete(bm,geom=[f],context='FACES')
            for x0,x1,z0,z1 in [(-1,1,1.2,4.72),(-1,1,5.28,6),(-1,-.45,4.72,5.28),(.45,1,4.72,5.28)]:b.wall('Wall',x0,x1,z0,z1)
            b.box('Metal',(0,.035,5),(.94,.09,.6))
            for z in [4.79+i*.07 for i in range(7)]:b.box('Metal',(0,-.032,z),(.82,.05,.025))
        if name.endswith('Column'):b.box('Wall',(.91,-.055,3),(.18,.13,6))
    elif name=='Wall_Window':
        lower(b,pad=False);b.wall('Wall',-1,1,4,6)
        for x in [-.97,.97]:b.box('Metal',(x,.04,2.6),(.06,.09,2.8))
        for z in [1.235,3.965]:b.box('Metal',(0,.04,z),(1.88,.09,.07))
        b.box('Metal',(0,.04,2.6),(.05,.09,2.66))
        b.wall('Glass',-.94,-.025,1.27,3.93,y=.04);b.wall('Glass',.025,.94,1.27,3.93,y=.04)
        b.box('Metal',(0,-.045,1.18),(2,.2,.04))
    elif name=='Wall_Door':
        for a,c in [(-1,-.9),(.9,1)]:lower(b,a,c);b.wall('Wall',a,c,1.2,2.5)
        b.wall('Wall',-1,1,2.5,6)
        for x in [-.93,.93]:b.box('Metal',(x,.04,1.255),(.06,.10,2.49))
        b.box('Metal',(0,.04,2.53),(1.92,.10,.06))
        for side in [-1,1]:
            # Hinges at outer edges; negative leaf opens 70 degrees into interior.
            tr=Matrix.Translation((side*.895,.04,0))@Matrix.Rotation(math.radians(-70) if side==-1 else 0,4,'Z')
            center=-side*.44
            # 0.88 m leaves, 0.05 m thick; actual vision aperture, no overlapping infill.
            for cx,cz,sx,sz in [(center,.8,.88,1.6),(center,2.37,.88,.2),(center-.31,1.935,.26,.67),(center+.31,1.935,.26,.67)]:b.box('Wood',(cx,0,cz),(sx,.05,sz),tr)
            # pane touches wood aperture, frame lip safely offset 10 mm from wood face
            pts=[tr@Vector(p) for p in [(center-.18,0,1.6),(center+.18,0,1.6),(center+.18,0,2.27),(center-.18,0,2.27)]];b.quad('Glass',pts)
            for cx,cz,sx,sz in [(center-.18,1.935,.025,.72),(center+.18,1.935,.025,.72),(center,1.6,.36,.025),(center,2.27,.36,.025)]:b.box('Metal',(cx,-.035,cz),(sx,.035,sz),tr)
            b.box('Metal',(center-side*.29,-.055,1.05),(.035,.08,.22),tr)
    elif name=='Wall_Corner':
        # Two perpendicular interior-only strips, tucked into the room at the junction.
        b.wall('Metal',-.065,-.005,0,6,y=-.005);b.quad('Metal',[(-.005,-.065,0),(-.005,-.065,6),(-.005,-.005,6),(-.005,-.005,0)])
    elif name=='Ceiling_Panel':b.quad('Ceiling',[(-1,-1,0),(-1,1,0),(1,1,0),(1,-1,0)])
    elif name=='Ceiling_Light':
        b.box('Metal',(0,0,-.35),(1.2,.6,.1))
        for x in [-.43,.43]:b.box('Metal',(x,0,-.15),(.012,.012,.3))
        # Housing bottom is cut out: single emitting inset face, no coplanar overlap.
        bm=b.bms['Metal'];bm.normal_update()
        for f in list(bm.faces):
            if f.normal.z<-.99 and all(abs(v.co.z+.4)<1e-5 for v in f.verts):bmesh.ops.delete(bm,geom=[f],context='FACES')
        b.quad('LightPanel',[(-.6,-.3,-.4),(-.6,.3,-.4),(.6,.3,-.4),(.6,-.3,-.4)])
    roots[name]=b.finish()
# QA every asset separately with unchanged game profile.
summary={};qa={};exports={}
for name,r in roots.items():
    parts=list(r.children);pts=[v.co for o in parts for v in o.data.vertices];lo=[min(p[i] for p in pts) for i in range(3)];hi=[max(p[i] for p in pts) for i in range(3)]
    summary[name]={'tris':sum(sum(len(f.vertices)-2 for f in o.data.polygons) for o in parts),'parts':{o.name:sum(len(f.vertices)-2 for f in o.data.polygons) for o in parts},'materials':[o.data.materials[0].name for o in parts],'dimensions':[round(hi[i]-lo[i],4) for i in range(3)],'bounds':[lo,hi]}
    qa[name]=qa_check.run(objects=[o.name for o in parts],profile='game')
    exports[name]=export_asset.run(preset='unity',objects=[name],out=str(ROOT/'export'/f'{name}.fbx'),no_anim=True)
(ROOT/'review/summary.json').write_text(json.dumps(summary,indent=2));(ROOT/'review/qa.json').write_text(json.dumps(qa,indent=2));(ROOT/'review/export_report.json').write_text(json.dumps(exports,indent=2))
bpy.context.scene.unit_settings.system='METRIC';bpy.context.scene.unit_settings.scale_length=1
for im in bpy.data.images:
    if im.source=='FILE':im.filepath='//export/textures/'+Path(im.filepath).name
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'HallKit.blend'))
print('HALL_SUMMARY '+json.dumps(summary));print('HALL_QA '+json.dumps({k:{'pass':v['pass'],'errors':v['errors'],'warnings':v['warnings']} for k,v in qa.items()}))
assert all(v['pass'] for v in qa.values()), 'QA gate failed: see review/qa.json'
assert all(v['ok'] for v in exports.values()), 'FBX export failed'
for n,v in summary.items():
    limit=1500 if n in ('Wall_Window','Wall_Door') else (300 if n=='Ceiling_Light' else (2 if n=='Ceiling_Panel' else 600))
    assert v['tris']<=limit,(n,v['tris'],limit)
if '--skip-renders' not in sys.argv:
    exec(compile((ROOT/'scripts/render_reviews.py').read_text(),str(ROOT/'scripts/render_reviews.py'),'exec'))
# Optional headless workaround: this portable installation stalls in audio/add-on teardown.
# Only reached after saved outputs, all QA/export/budget gates and any requested renders.
if '--hard-exit' in sys.argv:
    import os
    sys.stdout.flush();sys.stderr.flush();os._exit(0)
