"""Round-trip selected character FBXs and check textures, weights and rig hierarchy."""
import argparse
import json
import os
import traceback
import sys
from pathlib import Path

import bpy
import numpy as np
import OpenImageIO as oiio

ROOT = Path(__file__).resolve().parents[1]
NAMES = ["Member_A_v2", "Member_B", "Member_C", "Member_D", "Member_E", "Coach_A", "Coach_B"]
WORK = ["Staff_A", "Staff_B"]


def imageinfo(path):
    img = oiio.ImageInput.open(str(path))
    spec = img.spec()
    data = np.asarray(img.read_image(format=oiio.UINT8))
    result = {"width": spec.width, "height": spec.height, "channels": spec.nchannels,
              "bytes": path.stat().st_size}
    img.close()
    return result, data


def hierarchy(rig):
    return {b.name: b.parent.name if b.parent else None for b in rig.data.bones}


def sample_work_mask(mesh, mask):
    """Check that the centres of non-shirt triangles sample black in the exported mask."""
    uv = mesh.data.uv_layers.active
    outside_hits = shirt_hits = shirt_samples = 0
    for tri in mesh.data.loop_triangles:
        u, v = np.mean([uv.data[i].uv[:] for i in tri.loops], axis=0)
        tiled = u > .5 and v > .5
        row = np.clip(int((1-v)*1024), 0, 1023)
        column = np.clip(int(u*1024), 0, 1023)
        if tiled:
            shirt_samples += 1
            neighborhood = mask[max(0,row-1):row+2, max(0,column-1):column+2]
            shirt_hits += bool(neighborhood.max() > 0)
        else:
            outside_hits += bool(mask[row, column])
    assert outside_hits == 0
    assert shirt_hits == shirt_samples and shirt_samples > 0, (shirt_hits, shirt_samples)
    return {"shirt_triangles_sampled": shirt_samples, "shirt_triangles_with_mask": shirt_hits,
            "non_shirt_triangles_with_mask": outside_hits}


def check_character(name, reference):
    for obj in list(bpy.context.scene.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    folder = ROOT / "export" / name
    fbx = folder / (name + ".fbx")
    bpy.ops.import_scene.fbx(filepath=str(fbx))
    rigs = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert len(rigs) == len(meshes) == 1
    rig, mesh = rigs[0], meshes[0]
    mesh.data.calc_loop_triangles()
    metrics = json.loads((ROOT / "review" / (name + "_build.json")).read_text())
    bone_parents = hierarchy(rig)
    assert bone_parents == reference and len(bone_parents) == 53
    actual = len(mesh.data.loop_triangles)
    assert actual == metrics["total"] and actual <= 10000
    assert len(mesh.material_slots) == 1 and mesh.data.shape_keys is None
    weights = [[g.weight for g in v.groups if g.weight > 1e-7] for v in mesh.data.vertices]
    max_weights = max(map(len, weights))
    error = max(abs(sum(w)-1) for w in weights)
    assert max_weights <= 4 and error < 1e-5 and all(weights)
    atlas, _ = imageinfo(folder / (name + "_Atlas.png"))
    mask, gray = imageinfo(folder / (name + "_ClothMask.png"))
    assert (atlas["width"], atlas["height"], atlas["channels"]) == (1024, 1024, 4)
    assert (mask["width"], mask["height"], mask["channels"]) == (1024, 1024, 1)
    gray = gray.reshape(1024, 1024)
    outside = gray.copy()
    outside[:512, 512:] = 0
    assert not outside.any() and gray.any()
    bounds = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
    ground = min(p.z for p in bounds)
    height = max(p.z for p in bounds) - ground
    assert abs(ground) < .0001
    details = {}
    if name in WORK:
        assert all(abs(s-1) < 1e-5 for obj in (rig, mesh) for s in obj.scale), (rig.scale, mesh.scale)
        assert rig.animation_data is None or rig.animation_data.action is None
        details = sample_work_mask(mesh, gray)
    return {"roundtrip_pass": True, "triangles": actual, "materials": len(mesh.material_slots),
            "bones": len(bone_parents), "bone_hierarchy_matches_reference": True,
            "max_weights": max_weights, "weight_sum_max_error": error, "ground_z": ground,
            "height_m": height, "mesh_scale": list(mesh.scale), "rig_scale": list(rig.scale),
            "atlas": atlas, "mask": mask, "mask_nonblack_pixels": int(np.count_nonzero(gray)),
            "mask_pixels_outside_tinted_quarter": 0, "fbx_bytes": fbx.stat().st_size,
            "blend_bytes": (ROOT / (name + ".blend")).stat().st_size, **details}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--names", nargs="+", choices=NAMES+WORK, default=NAMES)
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:])
    with bpy.data.libraries.load(str(ROOT / "Member_A.blend"), link=False) as (_, data):
        data.objects = ["Member_A"]
    reference = hierarchy(data.objects[0])
    report = {name: check_character(name, reference) for name in args.names}
    prefix = "workwear" if any(name in WORK for name in args.names) else "sportswear"
    (ROOT / "review" / (prefix + "_verification.json")).write_text(json.dumps(report, indent=2) + "\n")
    print("@@JSON@@" + json.dumps(report))


if __name__ == "__main__":
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.stderr.flush()
        os._exit(1)
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(0)
