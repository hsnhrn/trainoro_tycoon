"""Build one CHAR-003 sportswear variant in a fresh Blender process with MPFB preferences."""
import argparse
import importlib.util
import json
import sys
from pathlib import Path

import addon_utils
import bmesh
import bpy
import numpy as np
import OpenImageIO as oiio
from mathutils.bvhtree import BVHTree
sys.path.insert(0,str(Path(__file__).resolve().parent))
import make_sportswear
import make_workwear
import cloth_hair_fixes

ASSETS = Path("/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/makehuman_system_assets_cc0")
HELPERS = Path.home() / ".claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills"
RECTS = dict(skin=(0, 512, 512, 512), clothes=(512, 512, 512, 512),
             hair=(0, 0, 512, 512), shoes=(512, 256, 256, 256),
             eyes=(768, 256, 128, 128), eyebrows=(896, 256, 128, 128))


def activate(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def write_png(path, pixels):
    height, width, channels = pixels.shape
    out = oiio.ImageOutput.create(str(path))
    out.open(str(path), oiio.ImageSpec(width, height, channels, oiio.UINT8))
    if not out.write_image(np.ascontiguousarray(pixels)):
        raise RuntimeError(out.geterror())
    out.close()


def material_for(part, settings, upper=False):
    kind = {"skin": "skins", "shoes": "clothes"}.get(part, part)
    name = settings[part]
    path = ASSETS / kind / name / (name + ".mhmat")
    if part == "eyes":
        path = ASSETS / "eyes/materials/brown.mhmat"
    texture = next(line.split()[1] for line in path.read_text().splitlines()
                   if line.startswith("diffuseTexture "))
    mat = bpy.data.materials.new("Bake_" + part + ("_upper" if upper else ""))
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    image = nodes.new("ShaderNodeTexImage")
    texture_path = path.parent / texture
    if part == "clothes" and settings.get("clothes_diffuse"):
        texture_path = Path(__file__).resolve().parents[1] / settings["clothes_diffuse"]
    image.image = bpy.data.images.load(str(texture_path), check_existing=True)
    uv = nodes.new("ShaderNodeUVMap")
    uv.uv_map = "Original"
    links.new(uv.outputs["UV"], image.inputs["Vector"])
    bsdf = nodes.get("Principled BSDF")
    links.new(image.outputs["Color"], bsdf.inputs["Base Color"])
    if (part == "hair" and settings.get("grey_hair")) or (upper and settings.get("lighten_jacket")):
        grey = nodes.new("ShaderNodeRGBToBW")
        links.new(image.outputs["Color"], grey.inputs[0])
        salt = nodes.new("ShaderNodeMath")
        salt.operation = "MULTIPLY_ADD"
        salt.inputs[1].default_value = .75
        salt.inputs[2].default_value = .08
        links.new(grey.outputs[0], salt.inputs[0])
        links.new(salt.outputs[0], bsdf.inputs["Base Color"])
    if part == "hair" and settings.get("hair_diffuse_multiplier"):
        tint = nodes.new("ShaderNodeMixRGB")
        tint.blend_type = "MULTIPLY"
        tint.inputs[0].default_value = 1
        tint.inputs[2].default_value = (*settings["hair_diffuse_multiplier"], 1)
        links.new(image.outputs["Color"], tint.inputs[1])
        links.new(tint.outputs[0], bsdf.inputs["Base Color"])
    return mat, image, upper


def shells(bm):
    remaining = set(bm.verts)
    while remaining:
        seed = remaining.pop()
        shell, todo = [seed], [seed]
        while todo:
            v = todo.pop()
            for edge in v.link_edges:
                other = edge.other_vert(v)
                if other in remaining:
                    remaining.remove(other)
                    shell.append(other)
                    todo.append(other)
        yield shell


def export_part(source, rig, collection, part, settings, materials):
    obj = source.copy()
    obj.data = source.data.copy()
    collection.objects.link(obj)
    world = source.matrix_world.copy()
    obj.parent = rig
    obj.matrix_world = world
    activate(obj)
    if obj.data.shape_keys:
        bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
    for mod in list(obj.modifiers):
        if mod.type == "MASK":
            bpy.ops.object.modifier_apply(modifier=mod.name)
        else:
            obj.modifiers.remove(mod)
    mesh = obj.data
    mesh.materials.clear()
    mat = material_for(part, settings)
    materials.append(mat)
    mesh.materials.append(mat[0])
    if part == "clothes":
        upper = material_for(part, settings, upper=True)
        materials.append(upper)
        mesh.materials.append(upper[0])
        if "shirt_component_sizes" in settings:
            bm = bmesh.new()
            bm.from_mesh(mesh)
            upper_indices = set()
            for shell in shells(bm):
                if len(shell) in settings["shirt_component_sizes"]:
                    upper_indices.update(v.index for v in shell)
            bm.free()
            if len(upper_indices) != sum(settings["shirt_component_sizes"]):
                raise ValueError("Jacket component sizes differ from the spec")
        else:
            upper_indices = range(*settings["shirt_vertex_range"])
        for face in mesh.polygons:
            inside = [i in upper_indices for i in face.vertices]
            if any(inside) != all(inside):
                raise ValueError("Spec shirt range crosses a face")
            face.material_index = int(all(inside))
    if part=='clothes' and 'shirt_component_sizes' in settings:
        bm=bmesh.new();bm.from_mesh(mesh);layer=bm.faces.layers.int.new('garment_layer')
        for shell in shells(bm):
            val=1 if len(shell)==1659 else (2 if len(shell) in settings['shirt_component_sizes'] else 0)
            for v in shell:
                for f in v.link_faces:f[layer]=val
        bm.to_mesh(mesh);bm.free()
    if make_workwear.enabled(settings) and part == "hair" and settings["outfit"].get("tied_hair"):
        make_workwear.shape_hair(obj, rig)
    if settings.get('outfit') and part in ('clothes','shoes'):
        if part == 'clothes':
            if make_workwear.enabled(settings):
                make_workwear.measure(obj, rig, settings)
            make_sportswear.alter(obj,rig,settings)
        elif make_workwear.enabled(settings):
            make_workwear.shape_boots(obj)
        texture_path=make_sportswear.texture(obj,settings,write_png,shoes=part=='shoes')
        for slot in mesh.materials:
            for node in slot.node_tree.nodes:
                if node.type=='TEX_IMAGE':node.image=bpy.data.images.load(str(texture_path),check_existing=True)
    if part=='skin':cloth_hair_fixes.mark_source_scalp(obj)
    # Keep only deform weights, after the mask modifiers have consumed helper groups.
    for group in list(obj.vertex_groups):
        if group.name not in rig.data.bones:
            obj.vertex_groups.remove(group)
    mesh.calc_loop_triangles()
    budget = settings["budgets"].get(part, len(mesh.loop_triangles))
    if len(mesh.loop_triangles) > budget:
        mod = obj.modifiers.new("Mobile triangle budget", "DECIMATE")
        mod.ratio = budget / len(mesh.loop_triangles)
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    mod = obj.modifiers.new("Triangulate", "TRIANGULATE")
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    if any(e.is_manifold and not e.is_contiguous for e in bm.edges):
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(mesh)
    bm.free()
    if part=='clothes' and settings.get('outfit'):
        settings['_lining_faces_removed']=cloth_hair_fixes.hide_jacket_lining(obj) if settings['name']=='Coach_A' else 0
        make_sportswear.remove_coplanar_internals(obj)
        make_sportswear.transfer_weights(obj,settings['_body_weight_source'])
    source_uv = mesh.uv_layers.active
    source_uv.name = "Original"
    coords = np.empty((len(mesh.loops), 2), np.float32)
    source_uv.uv.foreach_get("vector", coords.ravel())
    x, y, w, h = RECTS[part]
    atlas = mesh.uv_layers.new(name="Atlas")
    atlas.uv.foreach_set("vector", (((x+4, y+4) + coords * (w-8, h-8)) / 1024).astype("f").ravel())
    if part=='clothes' and settings.get('outfit'):
        # Tinted top retains the whole top-right quarter; trousers use the free bottom-right rectangle.
        for f in mesh.polygons:
            if f.material_index==0:
                for i in f.loop_indices:
                    p=coords[i];atlas.data[i].uv=((516+p[0]*504)/1024,(4+p[1]*248)/1024)
    mesh.uv_layers.active = atlas
    atlas.active_render = True
    return obj


def fit_layers(copies, settings):
    """Seat exposed skin at cuffs and allow a little air between layered hair cards."""
    body, eyes, brows, hair, suit, shoes = copies
    def surface(obj):
        mesh = obj.data
        return BVHTree.FromPolygons([v.co.copy() for v in mesh.vertices],
                                    [tuple(f.vertices) for f in mesh.polygons], all_triangles=True)

    # MPFB's delete masks cut skin away under clothing. Fit the nearest point
    # of each cut limb to the inside of the cuff without filling the sleeve.
    fabric = surface(suit)
    bm = bmesh.new()
    bm.from_mesh(body.data)
    for shell in shells(bm):
        if len(shell) < 100:
            continue
        rim = [v for v in shell if v.is_boundary]
        if not rim:
            continue
        if settings.get('outfit',{}).get('bottom')=='shorts' and max(v.co.z for v in rim)<settings['_height']*.6:
            continue  # Preserve the conservative skin cutoff under the new short hems.
        nearest = [(fabric.find_nearest(v.co), v) for v in rim]
        (point, _, _, distance), vertex = min(nearest, key=lambda r: r[0][3])
        if .0016 < distance < .045:
            delta = (point - vertex.co) * (1 - .0014 / distance)
            center = vertex.co.copy()
            for v in rim:
                weight = max(0, 1 - (v.co - center).length / .035)
                v.co += weight * delta
    bm.to_mesh(body.data)
    bm.free()
    if settings.get('outfit'):
        make_sportswear.seat_short_cuffs(body,suit,settings)
        make_sportswear.seat_upper_cuffs(body,suit,settings)
    # Ease the sock shaft toward the ankle under full-length trousers.
    if not make_workwear.enabled(settings) and suit.data.vertices and min(v.co.z for v in suit.data.vertices) < .25:
        for v in shoes.data.vertices:
            if v.co.z > .075:
                v.co.z = .075 + settings.get('sock_shaft_factor',.42) * (v.co.z - .075)
        shoes.data.update()
    skin = surface(body)
    # Seat the hairline just above the scalp.
    for v in hair.data.vertices:
        location, normal, _, distance = skin.find_nearest(v.co)
        signed = (v.co - location).dot(normal)
        if distance < .012 and signed < settings.get('hair_clearance_m',.0038):
            v.co += normal * min(settings.get('hair_max_offset_m',.006),settings.get('hair_clearance_m',.0038)-signed)
    hair.data.update()

    # Layered MakeHuman hair uses overlapping cards with the strand pattern in
    # alpha. Trim redundant coplanar inner triangles instead of inflating cards.
    mesh = hair.data
    points = [v.co.copy() for v in mesh.vertices]
    faces = [tuple(p.vertices) for p in mesh.polygons]
    tree = BVHTree.FromPolygons(points, faces, all_triangles=True)
    remove = set()
    for i, face in enumerate(mesh.polygons):
        if i in remove:
            continue
        a, b, c = (points[k] for k in faces[i])
        center = (a+b+c)/3
        for sample in (center, *(center.lerp(v, .6) for v in (a, b, c))):
            for point, normal, j, distance in tree.find_nearest_range(sample, .00115):
                if j in remove or not set(faces[i]).isdisjoint(faces[j]):
                    continue
                if normal.dot(face.normal) > .998:
                    inner = j if (sample-point).dot(normal) > 0 else i
                    remove.add(inner)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in remove], context="FACES")
    bmesh.ops.delete(bm, geom=[e for e in bm.edges if not e.link_faces], context="EDGES")
    bm.to_mesh(mesh)
    bm.free()
    for v in mesh.vertices:
        v.co.x *= settings.get("hair_width", 1)
        if v.co.y<-.02:v.co.y+=settings.get("hair_front_offset_m",0)*min(1,(-v.co.y-.02)/.06)
    for obj, key in ((brows, "brow_depth_m"), (eyes, "eye_depth_m")):
        for v in obj.data.vertices:
            v.co.y += settings.get(key, 0)
        obj.data.update()
    if make_workwear.enabled(settings):
        bm = bmesh.new()
        bm.from_mesh(mesh)
        islands = [v for shell in shells(bm) if len(shell) <= 5 for v in shell]
        bmesh.ops.delete(bm, geom=islands, context="VERTS")
        bm.to_mesh(mesh)
        bm.free()
    mesh.update()


def bake(mesh, materials, path, mask_path, check_path):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 4
    scene.cycles.use_denoising = False
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 6
    scene.render.bake.margin = 4
    scene.render.bake.margin_type = "EXTEND"
    scene.render.bake.use_clear = True
    activate(mesh)
    target = bpy.data.images.new("Bake target", 1024, 1024, alpha=False, float_buffer=True)
    target.colorspace_settings.name = "Non-Color"
    for mat, _, _ in materials:
        node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = target
        mat.node_tree.nodes.active = node

    def capture(kind, margin):
        bpy.ops.object.bake(type=kind, pass_filter={"COLOR"} if kind == "DIFFUSE" else set(),
                            uv_layer="Atlas", margin=margin)
        data = np.empty((1024, 1024, 4), "f")
        target.pixels.foreach_get(data.ravel())
        return data[::-1]

    rgb = capture("DIFFUSE", 4)[:, :, :3].clip(0, 1)
    rgb = np.where(rgb <= .0031308, rgb * 12.92, 1.055 * rgb**(1/2.4) - .055)
    emissions = []
    for mat, tex, upper in materials:
        nodes, links = mat.node_tree.nodes, mat.node_tree.links
        emit = nodes.new("ShaderNodeEmission")
        links.new(tex.outputs["Alpha"], emit.inputs[0])
        links.new(emit.outputs[0], nodes.get("Material Output").inputs[0])
        emissions.append((links, emit, upper))
    alpha = capture("EMIT", 4)[:, :, :1]
    for links, emit, upper in emissions:
        links.remove(emit.inputs[0].links[0])
        emit.inputs[0].default_value = (float(upper),) * 3 + (1,)
    mask = np.rint(capture("EMIT", 1)[:, :, :1].clip(0, 1)*255).astype("uint8")
    rgba = np.rint(np.concatenate((rgb, alpha.clip(0, 1)), axis=2)*255).astype("uint8")
    write_png(path, rgba)
    write_png(mask_path, mask)
    overlay = rgba[:, :, :3].astype(float)
    tint = mask / 255 * .65
    overlay = overlay * (1-tint) + np.array([255, 70, 25]) * tint
    write_png(check_path, overlay[::2, ::2].astype("uint8"))
    return int(np.count_nonzero(mask))


def run(spec, save, export_dir):
    settings = json.loads(Path(spec).read_text())
    name = settings["name"]
    save, export_dir = Path(save).resolve(), Path(export_dir).resolve()
    export_dir.mkdir(parents=True, exist_ok=True)
    review = save.parent / "review"
    review.mkdir(exist_ok=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    runtime = save.parent / ('work/char007/mpfb' if make_workwear.enabled(settings) else 'work/mpfb')
    runtime.mkdir(parents=True, exist_ok=True)
    # MPFB source data and logs stay within the project.
    prefs=bpy.context.preferences.addons.get('bl_ext.user_default.mpfb')
    if prefs:prefs.preferences.mpfb_user_data=str(runtime)
    addon_utils.enable("bl_ext.user_default.mpfb", default_set=False)
    from bl_ext.user_default.mpfb.services.humanservice import HumanService
    from bl_ext.user_default.mpfb.services.targetservice import TargetService
    macro = TargetService.get_default_macro_info_dict()
    macro.update(settings["macro"])
    body = HumanService.create_human(macro_detail_dict=macro, feet_on_ground=True, scale=.1)
    original = HumanService.add_builtin_rig(body, "game_engine", import_weights=True)
    skin = settings["skin"]
    HumanService.set_character_skin(str(ASSETS / "skins" / skin / (skin+".mhmat")), body,
                                    skin_type="MAKESKIN")
    parts = {"skin": body}
    for part in ("eyes", "eyebrows", "hair", "clothes", "shoes"):
        kind = "clothes" if part == "shoes" else part
        asset = settings[part]
        parts[part] = HumanService.add_mhclo_asset(
            str(ASSETS / kind / asset / (asset+".mhclo")), body, asset_type=kind.capitalize(),
            subdiv_levels=0, material_type="MAKESKIN")
    bpy.context.view_layer.update()
    # Full source skin for new garment weights, before applying clothing deletion masks.
    full=body.copy();full.data=body.data.copy();bpy.context.collection.objects.link(full);activate(full)
    if full.data.shape_keys:bpy.ops.object.shape_key_remove(all=True,apply_mix=True)
    full.data.calc_loop_triangles();body_group=full.vertex_groups['body'].index
    bodyids={v.index for v in full.data.vertices if any(g.group==body_group and g.weight>.5 for g in v.groups)}
    coords=[v.co.copy() for v in full.data.vertices]
    triangles=[tuple(t.vertices) for t in full.data.loop_triangles if all(i in bodyids for i in t.vertices)]
    weights=[{full.vertex_groups[g.group].name:g.weight for g in v.groups if full.vertex_groups[g.group].name in original.data.bones} for v in full.data.vertices]
    settings['_body_weight_source']=(BVHTree.FromPolygons(coords,triangles,all_triangles=True),coords,triangles,weights)
    bpy.data.objects.remove(full,do_unlink=True)
    settings['_height']=max(v.co.z for v in body.data.vertices)
    settings['_neck_z']=original.data.bones['neck_01'].head_local.z
    if settings.get('outfit'):make_sportswear.restore_legs(body,settings)
    collection = bpy.data.collections.new(name + "_Export")
    bpy.context.scene.collection.children.link(collection)
    rig = original.copy()
    rig.data = original.data.copy()
    collection.objects.link(rig)
    rig.name = name
    rig.animation_data_clear()
    for bone in rig.pose.bones:
        bone.matrix_basis.identity()
    original.data.pose_position = rig.data.pose_position = "REST"
    sources = list(parts.values()) + [original]
    mats, copies = [], []
    for part, obj in parts.items():
        copy = export_part(obj, rig, collection, part, settings, mats)
        copies.append(copy)
    fit_layers(copies, settings)
    work = make_workwear.enabled(settings)
    if work:
        boot_skin_faces = make_workwear.remove_covered_lower_body(copies[0], settings)
    fixes=cloth_hair_fixes.hide_body(copies[0],copies[4],settings)
    fixes.update(cloth_hair_fixes.paint_scalp(copies[0],settings,write_png))
    fixes['lining_faces_removed']=settings.get('_lining_faces_removed',0)
    counts = {key: len(obj.data.polygons) for key, obj in zip(parts, copies)}
    if work:
        fixes['covered_lower_body_faces_removed'] = boot_skin_faces
        accessory_path = save.parent / 'textures/workwear' / (name + '_Accessories.png')
        make_workwear.accessory_texture(accessory_path, write_png, settings)
        mat = bpy.data.materials.new("Bake_work_accessories")
        mat.use_nodes = True
        tree = mat.node_tree
        image = tree.nodes.new("ShaderNodeTexImage")
        image.image = bpy.data.images.load(str(accessory_path))
        uv = tree.nodes.new("ShaderNodeUVMap")
        uv.uv_map = "Original"
        tree.links.new(uv.outputs["UV"], image.inputs["Vector"])
        tree.links.new(image.outputs["Color"], tree.nodes["Principled BSDF"].inputs["Base Color"])
        mats.append((mat, image, False))
        accessory, pouch_triangles = make_workwear.accessory(copies[4], rig, collection, settings, mat)
        copies.append(accessory)
        counts['accessories'] = len(accessory.data.polygons)
        fixes['pouch_triangles'] = pouch_triangles
    for obj in sources:
        obj.hide_set(True)
        obj.hide_render = True
    mesh = copies[0]
    activate(mesh)
    for obj in copies:
        obj.select_set(True)
    bpy.ops.object.join()
    mesh.name = mesh.data.name = name + "_Mesh"
    mod = mesh.modifiers.new("Armature", "ARMATURE")
    mod.object = rig
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)
    bpy.context.view_layer.update()
    zmin = min((mesh.matrix_world @ v.co).z for v in mesh.data.vertices)
    rig.location.z -= zmin
    bpy.context.view_layer.update()
    import fit_cloth_poses
    fixes['pose_clearance']=fit_cloth_poses.fit(mesh,rig,settings, seam_only=work)
    extra=fixes['pose_clearance']['extra_hidden_skin_faces_removed'];counts['skin']-=extra;fixes['body_faces_removed']+=extra;fixes['body_faces_after']-=extra
    enclosed=cloth_hair_fixes.remove_enclosed_skin_faces(mesh)
    counts['skin']-=enclosed;fixes['body_faces_removed']+=enclosed;fixes['body_faces_after']-=enclosed;fixes['additional_enclosed_transition_faces_removed']=enclosed
    redundant=cloth_hair_fixes.remove_hidden_skin_overlaps(mesh)
    counts['skin']-=redundant;fixes['body_faces_removed']+=redundant;fixes['body_faces_after']-=redundant;fixes['redundant_cuff_faces_removed']=redundant
    atlas = export_dir / (name+"_Atlas.png")
    mask = export_dir / (name+"_ClothMask.png")
    check = review / (name+"_mask_check.png")
    mask_bytes=mask.read_bytes() if mask.exists() else None
    pixels = bake(mesh, mats, atlas, mask, check)
    if not work and mask_bytes is not None:mask.write_bytes(mask_bytes)  # Same garment UVs and tint membership; preserve exact prior role mask.
    if not pixels:
        raise ValueError("The shirt mask is empty")
    mesh.data.uv_layers.remove(mesh.data.uv_layers["Original"])
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(str(atlas))
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    for out, dest in [("Color", "Base Color"), ("Alpha", "Alpha")]:
        mat.node_tree.links.new(tex.outputs[out], bsdf.inputs[dest])
    mesh.data.materials.clear()
    mesh.data.materials.append(mat)
    rig.data.pose_position = "POSE"
    if work:
        assert all(b.matrix_local == original.data.bones[b.name].matrix_local for b in rig.data.bones)
        assert all(abs(s-1) < 1e-6 for obj in (mesh, rig) for s in obj.scale)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(save), compress=True)
    fbx = export_dir / (name+".fbx")
    helper = HELPERS / "blender-export-pipelines/scripts/export_asset.py"
    module = importlib.util.spec_from_file_location("character_export", helper)
    exporter = importlib.util.module_from_spec(module)
    module.loader.exec_module(exporter)
    result = exporter.run(preset="unity_skeletal", objects=[name], out=str(fbx), no_anim=True)
    if not result["ok"]:
        raise RuntimeError(result)
    sys.path.insert(0,str(HELPERS/'blender-asset-qa/scripts'))
    import qa_check
    qa=qa_check.run(objects=[mesh.name],profile='game')
    (review/(name+'_qa.json')).write_text(json.dumps(qa,indent=2))
    weight_error=max(abs(sum(g.weight for g in v.groups)-1) for v in mesh.data.vertices)
    result=dict(name=name, tris=counts, total=sum(counts.values()), materials=len(mesh.material_slots),
                bones=len(rig.data.bones), max_weights=max(len(v.groups) for v in mesh.data.vertices),
                height_m=mesh.dimensions.z, mask_pixels=pixels,
                files=[str(p) for p in (save, fbx, atlas, mask, check)],
                fixes=fixes,weight_sum_max_error=weight_error,qa_pass=qa['pass'],qa_errors=qa['errors'],qa_warnings=qa['warnings'])
    (review/(name+'_build.json')).write_text(json.dumps(result,indent=2))
    assert result['total']<=10000 and result['materials']==1 and result['bones']==53
    assert result['max_weights']<=4 and weight_error<1e-5
    assert qa['pass'],qa['errors']
    return result


if __name__ == "__main__":
    try:
        parser=argparse.ArgumentParser()
        for option in ('spec','save','export_dir'):parser.add_argument('--'+option,required=True)
        print('@@JSON@@'+json.dumps(run(**vars(parser.parse_args(sys.argv[sys.argv.index('--')+1:])))))
        sys.stdout.flush();sys.stderr.flush()
        import os
        os._exit(0)
    except Exception:
        import traceback,os
        traceback.print_exc();sys.stdout.flush();sys.stderr.flush();os._exit(1)
