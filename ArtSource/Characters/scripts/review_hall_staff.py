"""Generate CHAR-008 character sheets and round-trip the role masks and FBXs."""
import argparse
import json
import os
from pathlib import Path
import sys
import tempfile
import traceback

sys.dont_write_bytecode = True
CLI_ARGS = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
sys.path.insert(0,str(Path(__file__).resolve().parent))
import bpy
import numpy as np
from mathutils import Vector
from build_hall_staff import ROOT, JOBS, COLORS
from render_workwear import append_character, assemble, evaluate, garment_check, plane, set_review_image
from render_sportswear import read_png, reset, setup, shot, write_png
from check_cloth_hair import pose_ual
import verify_sportswear

sys.path.insert(0,str(ROOT.parent/"Animations/Own/scripts"))
import build_staff_work as motion

REVIEW = ROOT/"review"
NAMES = ["Staff_"+job for job in JOBS]


def verify():
    verify_sportswear.WORK = NAMES
    with bpy.data.libraries.load(str(ROOT/"Member_A.blend"),link=False) as (_,dst):
        dst.objects = ["Member_A"]
    hierarchy = verify_sportswear.hierarchy(dst.objects[0])
    report = {name:verify_sportswear.check_character(name,hierarchy) for name in NAMES}
    (REVIEW/"hall_staff_verification.json").write_text(json.dumps(report,indent=2)+"\n")
    print("CHAR-008 round-trip passed",[(n,v["triangles"]) for n,v in report.items()],flush=True)


def tint(mesh,name,scratch,sport=False):
    hue = COLORS.get(name.removeprefix("Staff_"),(255,140,13)) if not sport else (61,104,197)
    folder = ROOT/"export"/name
    atlas_key,mask_key = ("Outfits","OutfitsMask") if sport else ("Atlas","ClothMask")
    atlas = read_png(folder/f"{name}_{atlas_key}.png")
    mask = read_png(folder/f"{name}_{mask_key}.png").reshape(1024,1024,-1)/255.
    rgb = atlas[:,:,:3].astype(float)
    value = rgb.max(axis=2,keepdims=True)/255
    rgb = rgb*(1-mask[...,:1])+value*np.array(hue)*mask[...,:1]
    if sport:
        accent = mask[...,1:2]
        rgb = rgb*(1-accent)+value*np.array([54,57,67])*accent
    atlas[:,:,:3] = np.rint(rgb)
    path = scratch/(name+".png")
    write_png(path,atlas)
    set_review_image(mesh,path)


def clearer():
    bpy.ops.wm.read_homefile(use_empty=True)


def render_body(name,scratch,pose_frames,walk):
    clearer()
    rig,mesh = append_character(name)
    scene,cam=setup()
    scene.render.resolution_x,scene.render.resolution_y = 420,535
    scene.cycles.samples=10
    plane()
    h=mesh.dimensions.z
    target=(0,0,h*.50)
    sc=h*1.16

    def render(label,position,focus=target,scale=sc):
        filename=scratch/(name+"_"+label+".png")
        shot(scene,cam,filename,position,focus,scale)
        return filename

    files=[render(label,camera) for label,camera in (
        ("front",(0,-5,1.20)),("side",(5,0,1.20)),
        ("back",(0,5,1.20)),("three_quarter",(3,-5,2.07)))]
    assemble(files,name+"_sheet.png",rows=2)
    tint(mesh,name,scratch)
    original_height=rig.location.z
    positions=[]
    results={}
    for label,pose in (("walk_contact",walk["walk_contact"]),
                       ("walk_passing",walk["walk_passing"]),
                       *pose_frames.items()):
        reset(rig)
        rig.location.z = original_height
        if label.startswith("walk"):
            pose_ual(rig,pose)
        else:
            for b in rig.pose.bones:
                if b.name in pose:
                    b.rotation_mode="QUATERNION"
                    b.rotation_quaternion=pose[b.name].to_quaternion()
                    if b.name=="pelvis":
                        b.location=pose[b.name].translation
        bpy.context.view_layer.update()
        sample = evaluate(mesh)
        rig.location.z -= min(v.z for v in sample)
        bpy.context.view_layer.update()
        results[label]=garment_check(mesh,evaluate(mesh))
        positions.append(render(label,(3,-5,1.64)))
    assemble(positions,name+"_poses.png",rows=1)
    return results


def all_work_poses(names):
    surfaces=motion.heights()
    listen=motion.neutral()
    rig,_=motion.coach.load_member()
    control=motion.Motion(rig,listen,surfaces)
    openings={}
    for key in motion.KEYS:
        control.pose(key,1)
        openings[key]=motion.coach.world_pose(rig)
    result={}
    for key,times in zip(motion.KEYS,((.60,1.80),(.96,2.44),(.92,2.68),(1.24,2.25))):
        if "Staff_"+motion.JOBS[key] not in names:
            continue
        frames,_=motion.offer.import_motion(motion.clip(key),openings[key],
            (motion.frame(motion.DURATION[key])-1)*motion.offer.SUBSTEPS+1)
        ref,_=motion.coach.load_member()
        result["Staff_"+motion.JOBS[key]]={
            f"{motion.clip(key)}_{t:.2f}":motion.offer.local_pose(ref,
                frames[round(t*motion.FPS*motion.offer.SUBSTEPS)]) for t in times}
    return result


def lineup(scratch):
    clearer()
    row = (*NAMES,"Staff_A","Member_B")
    for index,name in enumerate(row):
        if name=="Member_B":
            bpy.ops.import_scene.fbx(filepath=str(ROOT/"export"/name/(name+".fbx")),use_anim=False)
            rig=bpy.data.objects[name]
            body=bpy.data.objects[name+"_Body"]
            mesh=bpy.data.objects[name+"_Outfit_Sport1"]
            for obj in rig.children:
                if obj.type=="MESH" and obj not in (body,mesh):
                    obj.hide_render=True
            set_review_image(body,ROOT/"export"/name/(name+"_Atlas.png"))
        else:
            rig,mesh=append_character(name)
        rig.location.x=(index-2.5)*.91
        tint(mesh,name,scratch,sport=name=="Member_B")
    sc,cam=setup()
    plane()
    sc.cycles.samples=16
    sc.render.resolution_x,sc.render.resolution_y=1700,690
    shot(sc,cam,"Hall_staff_lineup_tinted.png",(0,-7,1.72),(0,0,.91),6.12)


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--verify",action="store_true")
    parser.add_argument("--names",nargs="+",choices=NAMES)
    parser.add_argument("--lineup",action="store_true")
    args=parser.parse_args(CLI_ARGS)
    if args.verify:
        verify()
        return
    temp_root = ROOT/"work/char008"
    temp_root.mkdir(exist_ok=True,parents=True)
    with tempfile.TemporaryDirectory(prefix="hallstaff-",dir=temp_root) as path:
        scratch=Path(path)
        if args.lineup:
            lineup(scratch)
            return
        names = args.names or NAMES
        work=all_work_poses(names)
        walk=json.loads((REVIEW/"cloth_pose_sources.json").read_text())
        output=REVIEW/"hall_staff_pose_checks.json"
        results=json.loads(output.read_text()) if output.exists() else {}
        for name in names:
            results[name]=render_body(name,scratch,work[name],walk)
        output.write_text(json.dumps(results,indent=2)+"\n")
        if not args.names:
            lineup(scratch)


if __name__=="__main__":
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.stdout.flush()
        sys.stderr.flush()
        os._exit(1)
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(0)
