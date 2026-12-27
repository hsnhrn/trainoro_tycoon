"""ART-033: the people layer of one picture scene. blender -b -P scenes.py -- NAME OUT.png WIDTH SAMPLES"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import scene_kit as k, props as q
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

CALM = {'mouth-corner-puller': .75, 'eyebrows-left-inner-up': .3, 'eyebrows-right-inner-up': .3}
SAD = {'mouth-depression': .55, 'mouth-compression': .3, 'eyebrows-left-inner-up': 1, 'eyebrows-right-inner-up': 1}
FIRM = {'mouth-compression': .5, 'eyebrows-left-down': .7, 'eyebrows-right-down': .7}
SMIRK = {'mouth-corner-puller': .7, 'eyebrows-left-down': .6, 'eyebrows-right-extern-up': .8, 'eye-left-slit': .3, 'eye-right-slit': .3}
X, Y = V((1, 0, 0)), V((0, 1, 0))
def view(z, dist, drop=.13, lens=61, aim=-.03): t = V((0, 0, z)); k.look(t + V((0, -dist, -drop)), t + V((0, 0, aim)), lens); return t
def down(p, s, out=.27): p.arm(s, p.pos('head') + V((out if s == 'l' else -out, .02, -.80)), (1 if s == 'l' else -1, .6, 0))
def hip(p, s): h = p.pos('head'); sg = 1 if s == 'l' else -1; p.arm(s, h + V((sg * .20, -.05, -.60)), (sg, .35, 0)); p.aim_hand(s, V((-sg * .7, -.5, -.5)), V((-sg, .2, 0))); p.fingers(s, (40, 50, 30))
def nod(p, deg, side=0): p.tilt('neck_01', deg * .4, X); p.tilt('head', deg * .6, X); p.tilt('head', side, Y)
def place(who, at, turn, face, lift=0): p = k.Person(who, at, turn, face); p.rig.location.z += lift; p.up(); p.h = p.pos('head').copy(); return p
def confetti(z, n=70, seed=3, w=1.75, near=(.35, .9)):
    import random; r = random.Random(seed); ms = [k.mat('Conf%d' % i, c, .45, .2) for i, c in enumerate(((1, .42, .05), (1, .78, .12), (.10, .42, 1), (.95, .95, 1), (.95, .12, .12), (.10, .75, .45)))]
    for i in range(n): o = q.box((.034, .003, .018), (r.uniform(-w, w), r.uniform(*near), z + r.uniform(-.25, .75)), r.choice(ms), .0005); o.rotation_euler = [r.uniform(0, 6.3) for _ in range(3)]
def rival(p, hem):
    for ms in p.parts['clothes'].material_slots:                                 # the other team plays in red
        nt = ms.material.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); i = b.inputs['Base Color']
        if i.links:
            h = nt.nodes.new('ShaderNodeHueSaturation'); h.inputs['Hue'].default_value = .885; h.inputs['Saturation'].default_value = 1.1; h.inputs['Value'].default_value = 1.25; src = i.links[0].from_socket
            g = nt.nodes.new('ShaderNodeNewGeometry'); x = nt.nodes.new('ShaderNodeSeparateXYZ'); m = nt.nodes.new('ShaderNodeMath'); m.operation = 'GREATER_THAN'; m.inputs[1].default_value = p.h.z - hem; nt.links.new(g.outputs['Position'], x.inputs[0]); nt.links.new(x.outputs[2], m.inputs[0]); nt.links.new(m.outputs[0], h.inputs['Fac'])   # not the jeans
            nt.links.new(src, h.inputs['Color']); nt.links.new(h.outputs[0], i)

def lose():
    a = place('ana', (0, 0), 6, SAD); nod(a, 14, 5); down(a, 'r'); down(a, 'l', .24)
    w = place('walter', (.40, .20), -22, CALM); nod(w, 6, -6); w.arm('r', a.h + V((.21, .06, -.075)), (-.3, .8, -1)); w.aim_hand('r', V((-1, -.35, -.10)), V((0, -.1, -1))); w.fingers('r', (14, 16, 10)); down(w, 'l')
    b = place('ken', (-.52, .18), 14, SAD); nod(b, 18, -5); down(b, 'r'); down(b, 'l', .22)
    c = place('ben', (.98, .40), -14, CALM, -.10); hip(c, 'l'); down(c, 'r', .24); d = place('mei', (-1.02, .42), 16, CALM, .16); hip(d, 'r'); down(d, 'l', .22)
    t = view(a.h.z - .08, 3.9); lights(t, 95); return 2
def trophy():
    a = place('zoe', (0, 0), 0, JOY, .12); g = q.group(q.trophy(), a.h + V((0, -.10, .30)), (4, 0, 0), .80)
    for s, sg in (('r', -1), ('l', 1)): a.arm(s, a.h + V((sg * .115, -.07, .275)), (sg, .1, -.2)); a.aim_hand(s, V((-sg * .25, -.1, 1)), V((-sg, 0, .1))); a.fingers(s, (30, 34, 22), (6, 10, 8))
    b = place('kofi', (-.56, .18), 12, JOY, -.14); b.fist('r', b.h + V((-.30, -.08, .36)), (-1, .1, -.4)); down(b, 'l', .22)
    c = place('ben', (.56, .18), -12, JOY, -.12); c.fist('l', c.h + V((.30, -.06, .36)), (1, .1, -.3)); down(c, 'r', .22)
    d = place('ana', (-1.06, .42), 18, SMILE, .14); d.fist('r', d.h + V((-.26, -.08, .33)), (-1, .1, -.3)); down(d, 'l', .22)
    e = place('ken', (1.10, .42), -18, SMILE, .06); e.fist('l', e.h + V((.28, -.08, .33)), (1, .1, -.3)); down(e, 'r', .22)
    confetti(a.h.z + .1); t = view(a.h.z + .06, 4.85, .20); lights(t, 110); return 2
def promotion():
    a = place('ana', (0, 0), 0, JOY, .20); a.fist('r', a.h + V((-.26, -.08, .36)), (-1, .1, -.4)); a.fist('l', a.h + V((.26, -.08, .36)), (1, .1, -.4))
    b = place('ken', (-.60, .16), 12, JOY, .02); b.fist('r', b.h + V((-.28, -.08, .33)), (-1, .1, -.4)); down(b, 'l', .22)
    c = place('zoe', (.60, .16), -12, JOY, .02); c.fist('l', c.h + V((.28, -.08, .33)), (1, .1, -.4)); down(c, 'r', .22)
    m = k.mat('Up', (.03, .50, .08), .25, .7)
    for x, z, s in ((-1.18, .06, .62), (1.18, .06, .62)): o = q.arrow(m); o.scale = (s,) * 3; o.location = (x, .5, a.h.z + z); o.rotation_euler = (0, 0, math.radians(-14 if x > 0 else 14))
    confetti(a.h.z, 50, 5); t = view(a.h.z + .02, 4.2); lights(t, 110); return 2
def relegation():
    a = place('kofi', (0, 0), 0, FIRM, -.06); nod(a, 4); a.hold_bat(a.h + V((-.27, -.20, .12)), (-.22, 0, .97), (.12, -1, -.05), (-1, .1, -.6)); down(a, 'l')
    b = place('mei', (-.62, .16), 12, SAD, .18); nod(b, 10, -4); down(b, 'r'); down(b, 'l', .22)
    c = place('ben', (.58, .16), -12, FIRM, -.06); nod(c, 6, 3); hip(c, 'l'); down(c, 'r', .22)
    m = k.mat('Down', (.62, .03, .02), .3, .7)
    for x in (-1.15, 1.15): o = q.arrow(m, False); o.scale = (.62,) * 3; o.location = (x, .5, a.h.z + .02); o.rotation_euler = (0, 0, math.radians(-14 if x > 0 else 14))
    t = view(a.h.z - .02, 4.1); lights(t, 95); return 2
def season():
    a = place('walter', (0, .10), 0, SMILE); down(a, 'r'); down(a, 'l'); L = []
    for w, x, y, tu, f, l in (('zoe', -.50, .02, 8, JOY, .12), ('kofi', .50, .02, -8, SMILE, -.14), ('mei', -1.0, .30, 14, SMILE, .20), ('ben', 1.0, .30, -14, SMILE, -.10)):
        p = place(w, (x, y), tu, f, l); s = 'r' if x < 0 else 'l'; o = 'l' if x < 0 else 'r'; down(p, o, .22); L.append((p, s))
    p, s = L[0]; p.arm(s, p.h + V((-.25, -.12, .16)), (-1, .1, -.6)); p.aim_hand(s, V((-.15, 0, 1)), V((0, -1, 0))); p.fingers(s, (4, 5, 4))
    p, s = L[1]; down(p, s, .22); hip(*L[2]); p, s = L[3]; p.arm(s, p.h + V((.13, -.20, .20)), (1, .1, -.7)); p.aim_hand(s, V((.1, 0, 1)), V((0, -1, 0))); p.fingers(s, (4, 5, 4))
    confetti(a.h.z + .05, 40, 9); t = view(a.h.z - .02, 4.2); lights(t, 105); return 2
def club():
    a = place('ana', (0, 0), 0, JOY, .06); dn = V((.25, -1, .2)).normalized(); wr = a.h + V((-.27, -.20, .02)); a.fist('r', wr, (-1, .1, -.8), d=dn, palm=(1, .25, 0)); a.fist('l', a.h + V((.25, -.08, .32)), (1, .1, -.4))
    c0 = (a.pos('middle_02_r') + a.pos('middle_01_r') + a.pos('middle_03_r')) / 3 + V((.012, 0, 0)); q.group(q.key(), c0 + V((0, 0, -.17)), (0, -6, 0), 1.2)
    b = place('walter', (-.70, .20), 14, SMILE); down(b, 'r', .22); down(b, 'l', .20)
    c = place('kofi', (.64, .20), -14, JOY, -.12); c.fist('l', c.h + V((.28, -.08, .34)), (1, .1, -.3)); down(c, 'r', .22)
    hall = k.mat('Wall', (.90, .92, .96), .6); roof = k.mat('Roof', (1, .40, .05), .35, .5); win = k.mat('Win', (.16, .50, 1), .15, .8, .5); z = a.h.z - .32
    for x in (-1.25, 1.25):                                                      # a small model of a sports hall on each side
        L = [q.box((.62, .4, .34), (0, 0, .17), hall, .01), q.slab([(-.36, .34), (.36, .34), (.30, .42), (.16, .49), (0, .515), (-.16, .49), (-.30, .42)], .46, roof, .01), q.box((.12, .02, .17), (0, -.2, .085), win, .004)] + [q.box((.10, .02, .10), (i * .19, -.2, .21), win, .004) for i in (-1, 1)]
        q.group(L, (x * 1.04, .9, z + .34), (0, 0, -16 if x > 0 else 16), .95)
    confetti(a.h.z, 40, 7); t = view(a.h.z + .02, 4.2); lights(t, 105); return 2
def player():
    s1 = q.star(.62, k.mat('BigStar', (1, .42, .02), .28, .6)); a = place('mei', (0, -.25), 0, JOY, .14); s1.location = (0, .55, a.h.z + .10); s1.rotation_euler = (0, math.radians(8), 0)
    a.hold_bat(a.h + V((-.30, -.14, .22)), (-.30, 0, .95), (.14, -1, -.05), (-1, .1, -.3)); hip(a, 'l')
    b = place('ben', (-.80, .45), 18, SMILE, -.08); down(b, 'r'); down(b, 'l', .22); c = place('zoe', (.80, .45), -18, JOY, .02); c.fist('l', c.h + V((.24, -.12, .24)), (1, .1, -.5)); down(c, 'r', .22)
    confetti(a.h.z, 40, 11); t = view(a.h.z + .03, 3.9); lights(t, 105); return 2
def delivery():
    """Header of the NEW IN THE SHOP window, 4 : 1."""
    a = place('ben', (-.52, .30), 10, JOY); z = a.h.z - .56; a.arm('l', a.h + V((.30, -.16, -.27)), (1, .3, -.3)); a.aim_hand('l', V((.7, -.6, -.1)), V((0, .1, -1))); a.fingers('l', (12, 14, 10)); a.fist('r', a.h + V((-.27, -.12, .08)), (-1, .1, -.5))
    b = place('zoe', (.72, .30), -12, JOY, .06); b.fist('l', b.h + V((.26, -.10, .24)), (1, .1, -.5)); b.arm('r', b.h + V((-.24, -.18, -.33)), (-1, .3, -.3)); b.aim_hand('r', V((-.7, -.6, -.1)), V((0, .1, -1))); b.fingers('r', (12, 14, 10))
    q.carton(.46, .40, .30, (-.05, .0, z), 8); q.carton(.40, .36, .24, (.42, -.02, z), -10); q.carton(.30, .28, .20, (-1.18, .10, z), 14); q.carton(.44, .36, .32, (1.32, .15, z), -8); q.carton(.30, .28, .20, (1.24, .12, z + .32), 10); q.carton(.42, .36, .22, (-1.55, .2, z), -6)
    o = k.mat('Ball', (1, .42, .05), .35, .2); w = k.mat('BallW', (.95, .95, .97), .35, .2); [q.ball(.03, (x, y, z + .03), m) for x, y, m in ((-.42, -.2, o), (.16, -.28, w), (.78, -.22, o), (-.86, -.2, w))]
    ft = q.trophy(); q.group(ft, (.40, .02, z + .24), (0, 0, 0), .62); confetti(a.h.z, 45, 13, 2.2)
    t = V((0, 0, z + .40)); k.look(t + V((0, -6, .45)), t, 36 * 6 / 3.65); lights(t + V((0, 0, .2)), 130); return 4
def people():
    a = place('walter', (0, .12), 0, JOY, .06); z = a.h.z - .50; q.group(q.cake(), (0, -.42, z - .10), (0, 0, 0), 1.25)
    for s, sg in (('r', -1), ('l', 1)): a.fist(s, a.h + V((sg * .32, -.08, .20)), (sg, .1, -.6))
    b = place('zoe', (-.56, .10), 18, JOY, .10); b.fist('r', b.h + V((-.24, -.08, .30)), (-1, .1, -.4)); down(b, 'l', .22)
    c = place('ben', (.56, .10), -18, SMILE, -.10); down(c, 'r', .22); c.fist('l', c.h + V((.27, -.08, .22)), (1, .1, -.4))
    cols = [k.mat('Bal%d' % i, x, .2, .8) for i, x in enumerate(((1, .40, .05), (.08, .36, .95), (.95, .12, .14), (1, .78, .10)))]
    for i, (x, h) in enumerate(((-1.12, .10), (-.96, .32), (-1.28, .34), (1.12, .12), (.98, .34), (1.30, .30))): q.ball(.125, (x, .5, a.h.z + h), cols[i % 4], (1, 1, 1.18)); q.rod(.002, (x, .5, a.h.z + h - .14), (x * .95, .5, a.h.z - .8), cols[3])
    confetti(a.h.z, 45, 21); t = view(a.h.z - .07, 4.2); lights(t, 100); return 2
def things():
    """Money and repairs: a still life, no people."""
    q.group(q.bucket(), (0, .12, 0), (0, 0, 20), 1.15); [q.drop((x, .12, z), r) for x, z, r in ((.01, .36, .020), (.05, .45, .015), (-.04, .50, .017))]
    for n, x, y in ((9, .27, .02), (6, .345, -.03), (4, .285, -.075), (3, .41, .05)): [q.coin((x + math.sin(i * 2.1) * .002, y + math.cos(i * 1.7) * .002, i * .0083)) for i in range(n)]
    q.coin((.20, -.14, 0)); q.coin((.38, -.10, .012), (0, 14, 0))
    lt = k.mat('Leather', (.26, .10, .035), .5, .15); st = k.mat('Seam', (.75, .42, .16), .6); nt = k.mat('Note', (.20, .55, .28), .7)
    q.group([q.box((.19, .012, .11), (0, .008, .058), lt, .005), q.box((.19, .012, .105), (0, -.010, .054), lt, .005), q.box((.165, .003, .10), (0, -.001, .078), nt, .001), q.box((.05, .016, .035), (.075, -.011, .062), st, .006)], (-.29, -.02, 0), (-14, 0, 16), 1.15)
    q.group(q.key(), (-.16, -.17, .013), (90, 0, -62), .42)
    floor = k.lathe('Floor', [(0, -.012), (.62, -.012), (.64, -.02), (.64, -.05), (0, -.05)], k.mat('Floor', (.04, .14, .44), .35, .4), 128)
    k.look((0, -2.3, .62), (0, 0, .17), 66); lights((0, 0, .22), 38); return 2
def injury():
    a = place('ken', (0, 0), 0, SAD); nod(a, 10, 4); a.arm('l', a.h + V((.03, -.32, -.33)), (1, .1, -.8)); a.aim_hand('l', V((-.55, -.25, .85)), V((0, .9, .2))); a.fingers('l', (26, 30, 18))
    e, h = a.pos('lowerarm_l'), a.pos('hand_l'); d = (h - e).normalized(); wt = k.mat('Bandage', (.95, .95, .97), .9); r = k.lathe('Bandage', [(.028 + .0022 * (i % 2) + .0006 * (14 - i) * .6, i * .0085) for i in range(15)], wt); r.location = h - d * .085; r.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); r.scale = (1.18, 1.18, 1)
    a.arm('r', h - d * .16 + V((-.075, -.03, -.02)), (-1, .1, -.8)); a.aim_hand('r', V((1, -.2, .1)), V((.1, .9, .3))); a.fingers('r', (34, 40, 24))
    w = place('walter', (.56, .18), -20, CALM); nod(w, 5); down(w, 'l'); hip(w, 'r'); b = place('ana', (-.58, .18), 20, SAD, .08); nod(b, 6, 4); down(b, 'r'); down(b, 'l', .22)
    rd = k.mat('Cross', (.93, .08, .08), .3, .6, .1); wh = k.mat('Disc', (.96, .97, 1), .35, .5)
    for x in (-1.08, 1.08):
        s = .11; c = q.slab([(-s, -s * 3), (s, -s * 3), (s, -s), (s * 3, -s), (s * 3, s), (s, s), (s, s * 3), (-s, s * 3), (-s, s), (-s * 3, s), (-s * 3, -s), (-s, -s)], .06, k.mat('CrossO', (1, .42, .06), .3, .6), .015); c.scale = (.62,) * 3; c.location = (x, .5, a.h.z + .10); c.rotation_euler = (0, 0, math.radians(-14 if x > 0 else 14))
    t = view(a.h.z - .08, 4.1); lights(t, 95); return 2
def press():
    a = place('kofi', (0, .2), 0, SMILE); down(a, 'l'); down(a, 'r', .24)
    h = a.h; q.mic((1, .40, .05), h + V((-.36, -.62, -.52)), h + V((-.09, -.30, -.17))); q.mic((.95, .12, .12), h + V((.08, -.66, -.56)), h + V((.015, -.32, -.20))); q.mic((.08, .32, .95), h + V((.44, -.60, -.50)), h + V((.12, -.30, -.16)))
    q.group(q.camera(), h + V((-.74, -.55, .02)), (0, 0, -38), 1.05); q.group(q.camera(), h + V((.86, -.50, .04)), (0, 0, 42), 1.05)
    b = place('ana', (-.52, .50), 10, SMILE, .22); down(b, 'r'); down(b, 'l', .22); c = place('ben', (.52, .50), -10, SMILE, .02); down(c, 'r', .22); down(c, 'l')
    t = view(h.z - .10, 4.0); lights(t, 100); return 2
def rivals():
    a = place('ana', (-.42, 0), 38, FIRM, .10); hip(a, 'r'); a.fist('l', a.h + V((.24, -.22, -.18)), (.4, .3, -1), palm=(-.4, 1, 0)); b = place('ken', (-.98, .28), 30, FIRM); hip(b, 'r'); down(b, 'l', .20)
    c = place('ben', (.44, 0), -38, SMIRK, -.12); rival(c, .665); hip(c, 'l'); c.fist('r', c.h + V((-.24, -.22, -.18)), (-.4, .3, -1), palm=(.4, 1, 0)); d = place('zoe', (.98, .28), -30, SMIRK, .08); rival(d, .605); hip(d, 'l'); down(d, 'r', .20)
    m = k.mat('Bolt', (1, .45, .02), .25, .6); o = q.slab([(.02, .30), (-.13, -.04), (-.01, -.04), (-.06, -.32), (.13, .07), (.01, .07), (.09, .30)], .06, m, .012); o.location = (0, .1, a.h.z + .10)
    t = view(a.h.z - .04, 4.1); lights(t, 100); return 2
def quarrel():
    a = place('mei', (-.24, 0), -58, FIRM, .16); nod(a, -4); c = place('kofi', (.14, 0), 58, FIRM, -.14); nod(c, -4)
    for p, sg in ((a, -1), (c, 1)): hip(p, 'l' if sg > 0 else 'r'); down(p, 'r' if sg > 0 else 'l', .18)
    b = place('walter', (.90, .5), -30, SAD, -.05); down(b, 'r', .22); b.arm('l', b.h + V((.12, -.10, -.02)), (1, .1, -.6)); b.aim_hand('l', V((-.6, .1, .8)), V((-.4, .9, 0))); b.fingers('l', (10, 12, 8))
    m = k.mat('Bolt', (.70, .04, .03), .25, .6); o = q.slab([(.02, .30), (-.13, -.04), (-.01, -.04), (-.06, -.32), (.13, .07), (.01, .07), (.09, .30)], .06, m, .012); o.location = (-.90, .3, a.h.z + .08); o.rotation_euler = (0, math.radians(14), 0)
    t = view(a.h.z - .03, 3.9); lights(t, 100); return 2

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
