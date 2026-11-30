"""Render readable front/back garment reviews of the six saved variants."""
from pathlib import Path
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]


def run():
    for spec in sorted((ROOT / "specs").glob("*.json")):
        name = spec.stem
        bpy.ops.wm.open_mainfile(filepath=str(ROOT / (name + ".blend")))
        mesh = bpy.data.objects[name + "_Mesh"]
        height = mesh.dimensions.z
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.samples = 16
        scene.cycles.use_denoising = True
        scene.render.threads_mode = "FIXED"
        scene.render.threads = 6
        scene.render.resolution_x = 900
        scene.render.resolution_y = 900
        scene.render.resolution_percentage = 100
        scene.world.use_nodes = True
        scene.world.node_tree.nodes["Background"].inputs[0].default_value = (.35,.35,.35,1)
        aim = Vector((0, 0, height * .70))
        for location in ((-2,-3,3),(2,3,3)):
            bpy.ops.object.light_add(type="AREA", location=location)
            lamp = bpy.context.object
            lamp.rotation_euler = (aim-lamp.location).to_track_quat("-Z","Y").to_euler()
            lamp.data.energy = 260
            lamp.data.size = 3
        bpy.ops.object.camera_add()
        cam = bpy.context.object
        scene.camera = cam
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = height * .51
        for view, sign in (("front", -1), ("back", 1)):
            cam.location = (0, sign*4, aim.z)
            cam.rotation_euler = (aim-cam.location).to_track_quat("-Z","Y").to_euler()
            scene.render.filepath = str(ROOT / "review" / (name+"_shirt_"+view+".png"))
            bpy.ops.render.render(write_still=True)
    print("@@JSON@@{\"ok\":true,\"shirt_renders\":12}")


if __name__ == "__main__":
    run()
