import sys; sys.path.insert(0, __import__('os').path.dirname(__file__)); from furniture import *
FINAL = '--final' in sys.argv; start(); sky(34, 118, exposure=.22); H = 3.5
mat('floorL', (.70, .64, .55), .28, vary=.05); mat('floorB', (.01, .09, .34), .3); ground((300, 300), 'grass', -.1)
box((15, 14, .1), (0, 0, -.05), 'floorL', 0); plate(smooth_loop([(-7.4, -4.9), (-2, -4.9), (1.0, -1.6), (-.4, 1.6), (-3.6, 3.2), (-7.4, 3.4)], 160), .006, 'floorB', .01); plate(smooth_loop([(-7.4, -4.9), (-2.2, -4.9), (.75, -1.6), (-.6, 1.45), (-3.7, 2.95), (-7.4, 3.1)], 160), .010, 'white', .01); plate(smooth_loop([(-7.4, -4.9), (-2.4, -4.9), (.6, -1.6), (-.7, 1.35), (-3.8, 2.8), (-7.4, 2.95)], 160), .014, 'floorB', .01)
# back: glass wall into the hall on the left, timber wave with the bar on the right
wall_with(-7.5, 7.5, H, [(-3.9, .25, 5.6, 2.75, .9)], 'white', y=5.0); arch_window((-3.9, 4.96, .25), 5.6, 2.75, r=.9, accent='orange', mull=3)
box((26, 14, .05), (-3, 12.2, -.03), 'blue', 0); box((26, .2, 6), (-3, 19, 3), 'white', 0); box((26, .06, .5), (-3, 18.85, .9), 'orange', 0)
for x in (-8.4, -3.9, .8): table((x, 10.4, 0), 90); person('ABC'[int(x) % 3], 'play', (x + .2, 12.6, 0), 0, 'obt'[int(x) % 3]); person('DEA'[int(x) % 3], 'play', (x - .2, 8.2, 0), 180, 'btw'[int(x) % 3]); [separator((x + k * 1.02, 13.8, 0), 0, ('teal', 'orange')[k > 0]) for k in (-1, 1)]
rib_panel((3.9, 4.88, 0), 6.4, 3.3, mt='wood', step=.15, wave=.16, phase=.9); screen((4.2, 4.50, 1.75), 0, 2.5, 1.05, 'SPIN CAFE', 'Coffee · Smoothies · Snacks')
counter((3.7, 2.4, 0), 0, arc(4.6, 242, 298, c=(0, 4.0)), 1.08, 'orange'); person('E', 'stand', (3.4, 3.1, 0), 0); person('A', 'stand', (2.3, 1.05, 0), 165)
for x in (2.6, 3.7, 4.8): stool((x, 1.05 + .06 * abs(x - 3.7), 0), 180, ('fabricO', 'fabricT', 'fabricO')[int(x) % 3], .72)
for x, z, r, m_ in ((2.7, 1.13, .09, 'metal'), (4.6, 1.17, .12, 'white'), (5.1, 1.14, .07, 'orange'), (4.95, 1.13, .06, 'teal')): cyl(r, .22 if r > .08 else .14, (x, 2.0, z + .03), m_, bevel=.02)
# lounge
sofa((-3.6, 1.55, 0), 0, 2.3, 104, 'fabricB'); low_table((-3.5, -.35, 0), .72, .5); shell_chair((-5.6, -1.2, 0), 62, 'fabricO', 1.1); shell_chair((-1.35, -.9, 0), -72, 'fabricT', 1.1); person('D', 'sit', (-4.3, 1.02, -.02), 14); person('B', 'sit', (-2.6, .98, -.02), -18)
cyl(.05, .1, (-3.3, -.3, .39), 'orange', r2=.06); cyl(.05, .1, (-3.8, -.2, .39), 'white', r2=.06); box((.3, .22, .02), (-3.6, -.55, .35), 'teal', .005, 20)
# cafe tables and lockers on the right
for x, y in ((2.3, -1.6), (4.7, -.3)): cafe_table((x, y, 0)); [stool((x + .78 * math.cos(a), y + .78 * math.sin(a), 0), math.degrees(a) + 90 + 180, f, .46) for a, f in ((.5, 'fabricO'), (2.7, 'fabricB'), (4.3, 'fabricT'))]
person('C', 'sit', (5.4, .05, .0), -60)
wall_with(-8, 5.1, H, [(-1.2, .5, 2.4, 2.4, 1.1)], 'white', y=7.4, axis='Y'); arch_window((7.36, -1.2, .5), 2.4, 2.4, -90, r=1.1, accent='glowT'); lockers((7.08, 2.5, 0), -90, 7, 2.05)
wall_with(-8, 5.1, H, [(-.4, .35, 4.6, 2.7, 1.2)], 'white', y=-7.4, axis='Y'); arch_window((-7.36, -.4, .35), 4.6, 2.7, 90, r=1.2, accent='orange', mull=2)
planter((-6.5, 3.9, 0), 0, .62, .55, .55, kind='cloud', scale=.36, seed=3); planter((.35, 4.1, 0), 0, .5, .45, .5, kind='tall', scale=.32, seed=4)
# ceiling with floating discs and light rings
mat('ceil', (.78, .75, .70), .9); mat('ceilwood', (.62, .40, .22), .75); box((15, 14, .1), (0, -1.9, H + .05), 'ceil', 0); plate(smooth_loop([(-7, -4), (-1, -4.4), (.4, -1), (-1.2, 2.4), (-5, 3.4), (-7.2, 1)], 140), H - .12, 'ceilwood', .1); band(smooth_loop([(-7, -4), (-1, -4.4), (.4, -1), (-1.2, 2.4), (-5, 3.4), (-7.2, 1)], 140), H - .09, H - .06, 'glow', thick=.05, out=.05)
pendant((-3.6, .0, 2.65), .85, 'white', .75); pendant((2.3, -1.6, 2.35), .42, 'orange', 1.1); pendant((4.7, -.3, 2.5), .42, 'teal', .95)
for x in (2.7, 3.7, 4.7): ball(.13, (x, 1.75, 2.45), 'warm'); torus(.14, .02, (x, 1.75, 2.45), 'metal'); tube([(x, 1.75, 2.58), (x, 1.75, H)], .006, 'charcoal', seg=6)
for x, y, e, s in ((-3, -1, 120, 5), (3.8, -1, 120, 5), (-3, 12, 1500, 12)):
    l = bpy.data.lights.new('l', 'AREA'); l.energy = e; l.size = s; l.color = (1, .92, .82); o = bpy.data.objects.new('l', l); bpy.context.scene.collection.objects.link(o); o.location = (x, y, H - .25 if y < 5 else 8); o.visible_camera = False; o.visible_glossy = False
for y in range(-6, 8, 4): tree('round', (-13, y, 0), 1.0); tree('cloud', (13, y, 0), 1.0)
camera((.2, -5.6, 1.72), (.35, 2.0, 1.42), 18.5); render('5_lounge', FINAL)
