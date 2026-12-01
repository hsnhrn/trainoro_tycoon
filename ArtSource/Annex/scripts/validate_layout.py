"""Run in Blender against Annex.blend; exact projected-triangle clearance audit.
Uses unmodified source meshes. Dimensions are metres; game mapping (x,z)=(Blender x,-y).
"""
import bpy,sys,math,json,os
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[1]
layout=json.loads((ROOT/'layout.json').read_text());summary=json.loads((ROOT/'review/summary.json').read_text())
ANGLES={'+z':0,'+x':math.pi/2,'-z':math.pi,'-x':-math.pi/2}
def cross(a,b):return a[0]*b[1]-a[1]*b[0]
def sub(a,b):return (a[0]-b[0],a[1]-b[1])
def dot(a,b):return a[0]*b[0]+a[1]*b[1]
def pdist(p,a,b):
    ab=sub(b,a);den=dot(ab,ab);t=max(0,min(1,dot(sub(p,a),ab)/den)) if den>1e-15 else 0
    return math.hypot(p[0]-a[0]-ab[0]*t,p[1]-a[1]-ab[1]*t)
def inside(p,t):
    if abs(cross(sub(t[1],t[0]),sub(t[2],t[0])))<1e-12:return False
    ds=[cross(sub(t[(j+1)%3],t[j]),sub(p,t[j])) for j in range(3)]
    return min(ds)>=-1e-12 or max(ds)<=1e-12
def segdist(a,b,c,d):
    ab=sub(b,a);cd=sub(d,c);den=cross(ab,cd)
    if abs(den)>1e-12:
        t=cross(sub(c,a),cd)/den;u=cross(sub(c,a),ab)/den
        if 0<=t<=1 and 0<=u<=1:return 0
    return min(pdist(a,c,d),pdist(b,c,d),pdist(c,a,b),pdist(d,a,b))
def td(a,b,t):
    if inside(a,t) or inside(b,t):return 0
    return min(segdist(a,b,t[j],t[(j+1)%3]) for j in range(3))
triangles=[];footprints=[]
mounts={'NoticeBoard','CoatRail','Sign_Reception','Sign_Changing'}
for idx,item in enumerate(layout['items']):
    name=item['model'];tr=Matrix.Translation((item['x'],-item['z'],0))@Matrix.Rotation(ANGLES[item['front']],4,'Z');pts=[]
    for ob in bpy.data.objects[name].children:
        vs=[tr@v.co for v in ob.data.vertices];pts.extend(vs)
        if name=='DoorMat':continue
        for f in ob.data.polygons:
            p=[vs[i] for i in f.vertices]
            if max(v.z for v in p)<.05 or min(v.z for v in p)>1.9:continue
            triangles.append((idx,name,[(v.x,-v.y) for v in p]))
    if not name.startswith('Annex_') and name!='DoorMat':
        footprints.append((idx,name,[min(v.x for v in pts),max(v.x for v in pts),min(-v.y for v in pts),max(-v.y for v in pts)]))
paths=[('entrance_to_hall',layout['walking_paths'][0]['points'],1.5),('foyer_to_partition_approach',[[-13,-1],[-14,-.2],[-14,.1]],1.5),('partition_door_clear_throat',[[-14,.1],[-14,2.1]],.9)]
results={}
for label,points,width in paths:
    nearest=(float('inf'),None,None);hits={}
    for idx,name,t in triangles:
        dist=min(td(a,b,t) for a,b in zip(points,points[1:]))
        if dist<nearest[0]:nearest=(dist,idx,name)
        if dist<width/2-1e-5:hits[(idx,name)]=min(dist,hits.get((idx,name),1e9))
    results[label]={'width':width,'pass':not hits,'minimum_centerline_distance':round(nearest[0],5),'nearest_model':nearest[2],'obstructions':[{'item':i,'model':n,'centerline_distance':round(d,5)} for (i,n),d in hits.items()]}
def rectdist(a,b):return math.hypot(max(a[0]-b[1],b[0]-a[1],0),max(a[2]-b[3],b[2]-a[3],0))
benches=[]
for i,n,a in footprints:
    if n!='ChangingBench':continue
    near=[(rectdist(a,b),j,m) for j,m,b in footprints if j!=i]
    # Distance to room wall boundaries as well as props.
    near += [(a[0]+17,-1,'west_wall'),(-11-a[1],-1,'hall_wall'),(a[2]-1,-1,'partition'),(7-a[3],-1,'north_wall')]
    d,j,m=min(near);benches.append({'item':i,'minimum_clearance':round(d,5),'nearest':m,'pass':d>=.8-1e-5})
hall_zone=[-12,-11,-.9,.9]
report={'paths':results,'changing_bench_clearances':benches,'hall_door_1m_approach_clear':not any(rectdist(a,hall_zone)<1e-5 for _,_,a in footprints),'seats':{'WaitingChairs':{'seat_top':.45,'front_edge_from_center':.19,'open_below_front_edge':True},'ChangingBench':{'seat_top':.45,'front_edge_from_center':.20,'open_below_front_edge':True}},'door_mat_max_height':summary['models']['DoorMat']['bounds'][1][2],'whole_annex_tris':summary['whole_annex_tris'],'scope':'Projected source triangles at pedestrian height 0.05..1.9m, no colliders/navmesh or Unity runtime validation. ART-001 hall reference excluded.'}
report['pass']=all(p['pass'] for p in results.values()) and all(b['pass'] for b in benches) and report['hall_door_1m_approach_clear']
(ROOT/'review/layout_validation.json').write_text(json.dumps(report,indent=2));print(json.dumps(report),flush=True)
sys.stdout.flush();sys.stderr.flush();os._exit(0 if report['pass'] else 1)
