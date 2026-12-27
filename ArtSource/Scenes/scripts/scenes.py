"""ART-033: the people layer of one picture scene. blender -b -P scenes.py -- NAME OUT.png WIDTH SAMPLES"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import scene_kit as k
from mathutils import Vector as V
name, out, width, samples = sys.argv[sys.argv.index('--') + 1:]; width, samples = int(width), int(samples)
SMILE = {'mouth-corner-puller': .95, 'mouth-open': .2, 'eyebrows-left-inner-up': .35, 'eyebrows-right-inner-up': .35, 'eyebrows-left-up': .3, 'eyebrows-right-up': .3}
JOY = {**SMILE, 'mouth-corner-puller': 1, 'mouth-open': .42, 'eyebrows-left-up': .6, 'eyebrows-right-up': .6}

def lights(at, key=90):
    at = V(at)
    k.area(at + V((-1.6, -2.4, 1.5)), at, key, 1.1, (1, .95, .88)); k.area(at + V((2.0, -1.8, .4)), at, key * .3, 1.4, (.7, .82, 1))
    k.area(at + V((1.7, 1.4, 1.2)), at, key * .8, .9, (1, .66, .3)); k.area(at + V((-1.7, 1.4, 1.0)), at, key * .8, .9, (.42, .66, 1)); k.area(at + V((0, -3.4, .1)), at, key * .35, 2.2); k.background((.6, .7, .9), .4)

def win():
    a = k.Person('kofi', (0, 0), 0, JOY); h = a.h
    a.hold_bat(h + V((-.22, -.10, .42)), (-.16, 0, .98), (.10, -1, -.05), (-1, .1, -.1)); a.fist('l', h + V((.36, -.10, .30)), (1, .1, -.5))
    b = k.Person('ana', (-.49, .16), 10, JOY); b.rig.location.z += .22; b.up(); h = b.pos('head'); b.fist('r', h + V((-.20, -.08, .36)), (-1, .1, -.4)); b.fist('l', h + V((.13, -.26, -.24)), (.7, .1, -1)); b.tilt('head', 7, (0, 1, 0))
    c = k.Person('ken', (.50, .16), -10, SMILE); c.rig.location.z += .10; c.up(); h = c.pos('head'); c.fist('l', h + V((.34, -.05, .34)), (1, .1, -.3)); c.fist('r', h + V((-.14, -.28, -.24)), (-.7, .1, -1)); c.tilt('head', -6, (0, 1, 0))
    d = k.Person('mei', (1.0, .42), -16, SMILE); d.rig.location.z += .27; d.up(); h = d.pos('head'); d.fist('l', h + V((.30, -.08, .30)), (1, .1, -.3)); d.arm('r', h + V((-.25, -.1, -.6)), (-1, 0, 0))
    e = k.Person('ben', (-1.02, .42), 16, JOY); h = e.pos('head'); e.fist('r', h + V((-.33, -.08, .33)), (-1, .1, -.3)); e.arm('l', h + V((.25, -.1, -.6)), (1, 0, 0))
    t = V((0, 0, a.h.z + .02)); lights(t, 110); k.look(t + V((0, -4.6, -.13)), t + V((0, 0, -.03)), 61); return 2

def desk():
    """A wooden desk from above: the place of the newspaper and the letters (the middle stays empty)."""
    import bpy
    w = k.mat('Wood', (.30, .13, .05), .7); nt = w.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    co = nt.nodes.new('ShaderNodeTexCoord'); mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (1.2, 14, 1); nz = nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 3.2; nz.inputs['Detail'].default_value = 9; nz.inputs['Distortion'].default_value = .6
    rp = nt.nodes.new('ShaderNodeValToRGB'); rp.color_ramp.elements[0].position = .32; rp.color_ramp.elements[0].color = (.13, .05, .018, 1); rp.color_ramp.elements[1].position = .7; rp.color_ramp.elements[1].color = (.36, .165, .065, 1)
    nt.links.new(co.outputs['Object'], mp.inputs[0]); nt.links.new(mp.outputs[0], nz.inputs['Vector']); nt.links.new(nz.outputs[0], rp.inputs[0]); nt.links.new(rp.outputs[0], b.inputs['Base Color'])
    for i in range(-4, 5):                                                       # boards
        bpy.ops.mesh.primitive_cube_add(size=1, location=((i % 3) * .7, i * .14, -.02)); o = bpy.context.object; o.scale = (5, .1385, .04); o.data.materials.append(w); m = o.modifiers.new('B', 'BEVEL'); m.width = .002; m.segments = 2; bpy.ops.object.transform_apply(location=False, scale=True)
    b = k.bat(); b.matrix_world = k.M.Translation((.60, -.20, .012)) @ k.M.Rotation(math.radians(-32), 4, 'Z') @ k.M.Scale(.0118, 4)
    ball = k.mat('Ball', (1, .42, .05), .35, .2); bpy.ops.mesh.primitive_uv_sphere_add(radius=.024, segments=48, ring_count=24, location=(.52, .02, .024)); bpy.ops.object.shade_smooth(); bpy.context.object.data.materials.append(ball)
    white = k.mat('Cup', (.10, .25, .62), .25, .6); c = k.lathe('Cup', [(0, .004), (.034, .004), (.040, .012), (.043, .09), (.040, .09), (.037, .014), (0, .014)], white); c.location = (-.60, .22, 0)
    cf = k.lathe('Coffee', [(0, .074), (.0415, .074)], k.mat('Coffee', (.055, .022, .008), .12)); cf.location = c.location; sc = k.lathe('Saucer', [(0, .003), (.045, .003), (.072, .012), (.074, .010), (.045, 0), (0, 0)], k.mat('Saucer', (.85, .87, .9), .25, .6)); sc.location = c.location
    bpy.ops.mesh.primitive_torus_add(major_radius=.026, minor_radius=.0065, location=(-.655, .245, .05), rotation=(math.pi / 2, 0, math.radians(-24))); bpy.ops.object.shade_smooth(); bpy.context.object.data.materials.append(white)
    p = k.lathe('Pencil', [(0, 0), (.0008, .001), (.0042, .022), (.0042, .19), (0, .19)], k.mat('Pencil', (1, .45, .06), .4), 6); p.rotation_euler = (math.pi / 2, 0, math.radians(24)); p.location = (-.66, -.08, .0045)
    k.area((-.9, .7, 1.1), (0, 0, 0), 22, .5, (1, .86, .68)); k.area((.9, -.5, 1.2), (0, 0, 0), 5, 1, (.6, .75, 1)); k.background((.5, .6, .8), .25)
    k.S.camera.location = (0, 0, 1.6); k.S.camera.rotation_euler = (0, 0, 0); k.S.camera.data.lens = 36 * 1.6 / 1.62; return 2

def faces():
    """Contact sheet: every person with two happy faces and other eyebrows."""
    B = {'mouth-corner-puller': 1, 'mouth-open': .3, 'mouth-upward-retraction': .5, 'eyebrows-left-inner-up': .7, 'eyebrows-right-inner-up': .7}
    brows = iter(('eyebrow001', 'eyebrow002', 'eyebrow003', 'eyebrow004', 'eyebrow005', 'eyebrow007', 'eyebrow009'))
    for i, w in enumerate(('ana', 'mei', 'zoe', 'ben', 'kofi', 'ken', 'walter')):
        k.player.SPECS[w]['eyebrows'] = b = next(brows); print('BROW', w, b)
        p = k.Person(w, (i * .3, i * .0), 0, B if i % 2 else {**B, 'mouth-open': .15, 'mouth-upward-retraction': 0}); p.rig.location.z += 1.6 - p.h.z; p.up()
        for s in 'lr': p.arm(s, p.pos('head') + V(((.12 if s == 'l' else -.12), .1, -.9)), (0, 1, 0))
    lights((.9, 0, 1.6), 110); k.look((.9, -8, 1.66), (.9, 0, 1.66), 128); return 5

k.reset(); ratio = globals()[name]()
k.render(out, width, round(width / ratio), samples)
