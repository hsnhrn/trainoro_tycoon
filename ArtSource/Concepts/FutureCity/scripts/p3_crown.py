import sys; sys.path.insert(0, __import__('os').path.dirname(__file__)); from places import *
FINAL = '--final' in sys.argv; start(); sky(30, 228); Z = .9
ground((2000, 2000), 'water', 0); ground((2000, 2000), 'teal', -1.6)
m = M['water']; nt = m.node_tree; n = nt.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = .55; n.inputs['Detail'].default_value = 5; g = nt.nodes.new('ShaderNodeNewGeometry'); nt.links.new(g.outputs['Position'], n.inputs['Vector']); b = nt.nodes.new('ShaderNodeBump'); b.inputs['Strength'].default_value = .25; b.inputs['Distance'].default_value = .25; nt.links.new(n.outputs[0], b.inputs['Height']); [nt.links.new(b.outputs[0], q.inputs['Normal']) for q in nt.nodes if q.type in ('BSDF_GLOSSY',)]
Q = smooth_loop([(-60, -15), (-34, -23), (-12, -21), (0, -27), (12, -21), (34, -23), (62, -16), (150, 10), (150, 160), (-150, 160), (-150, 10)], 420); plate(Q, Z, 'paving', 3); band(Q, Z - .5, Z + .12, 'white', thick=.7); band(Q, Z - .75, Z - .6, 'orange', thick=.5, out=.1); band(off(Q, -1.6), Z + .0, Z + .03, 'glowO', thick=.08)
with grab('crown', (0, 0, Z)): crown_club()
for x, y in ((-31, -17), (-24, -19), (-17, -18.5), (17, -18.5), (24, -19), (31, -17), (-39, -14), (39, -14), (-46, -9), (47, -9)): planter((x, y, Z), 0, 1.7, 1.0, .5, kind='palm', scale=1.05, seed=abs(int(x))); 
for x in (-28, -20.5, 20.5, 28, -36, 36): lamp((x, -20.2, Z), 0, 5.2, 'teal')
for x, y, r in ((-13, -17.6, 185), (13, -17.6, 175)): bench((x, y, Z), r, 2.6)
for i, (x, y, h, tw) in enumerate(((-62, 55, 26, 3), (-60, 105, 30, -2.5), (66, 56, 24, -3), (92, 82, 30, 3), (-96, 80, 28, 2))): slabs(superell(10, 7.5, 2.3, 110), h, 3.4, lambda t, i: .9 * math.sin(TAU * 2 * t + i * .3), twist=tw, shrink=lambda q: 1.08 - .5 * q ** 2.2, at=(x, y, Z), accent=('orange', 'teal', None)[i % 3], green=(6 if i % 2 else None))
shell_tower((-14, 78, Z), 105, 13, .05, 'teal', flat=.62); shell_tower((34, 74, Z), 84, 12, -.05, 'orange', flat=.62)
rr = random.Random(8)
for i in range(44): tree(('palm', 'round', 'palm', 'cloud')[i % 4], (rr.choice((-1, 1)) * rr.uniform(32, 90), rr.uniform(0, 46), Z), rr.uniform(1, 1.45))
for i, (a, x, y, r) in enumerate((('A', -2, -20, 175), ('B', -.8, -20.6, 185), ('C', 3.4, -22.6, 200), ('D', -7, -19, 90), ('E', 8.4, -19.6, -80), ('A', 15, -20.6, 95), ('C', -18, -21, 85), ('E', -3.6, -23.4, 160))): person(a, 'walk', (x, y, Z), r)
def boat(at, rot, c): # low electric launch
    with grab('Boat', at, rot) as g:
        w = lambda t: 1.25 * min(1, (t / .62) ** .75) * (1 - .12 * max(0, t - .6)); n = 50; R = [Vector((w(i / n), -4.6 + 8.2 * i / n, 0)) for i in range(n + 1)]; L = R + [Vector((-p.x, p.y, 0)) for p in R[::-1] if p.x > 1e-6]
        wall(L, -.3, .55, c, lean=.18); band(off(L, .18), .50, .64, 'white', thick=.14); plate(off(L, .06), .5, 'wood', .05); ball(1.0, (0, -.7, .5), 'carglass', (.78, 1.5, .55)); [box((1.7, .55, .34), (0, y, .68), 'fabricO', .12) for y in (1.3, 2.7)]
boat((-7, -33.5, .1), 72, 'blue'); boat((27, -37, .1), -105, 'white')
for x, c in ((-26, 'orange'), (-22.4, 'teal'), (-10, 'orange'), (10, 'teal'), (13.6, 'orange')): cafe_table((x, -15.6, Z), 0, .5); cyl(.035, 2.5, (x, -15.6, Z + 1.25), 'white'); cyl(1.45, .42, (x, -15.6, Z + 2.55), c, r2=.08, seg=48); [shell_chair((x + 1.0 * math.cos(a), -15.6 + 1.0 * math.sin(a), Z), math.degrees(a) - 90, 'fabricW') for a in (.4, 3.4)]
camera((-27, -52, 5.2), (2.5, -6, 7.4), 28); render('3_crown', FINAL)
