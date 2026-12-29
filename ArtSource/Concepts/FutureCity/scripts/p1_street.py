import sys; sys.path.insert(0, __import__('os').path.dirname(__file__)); from furniture import *
FINAL = '--final' in sys.argv; start(); sky(36, 222); Z = .14
ground((900, 900), 'grass', -.02); ground((400, 9.6), 'asphalt', .0, (0, -25.6)); box((400, 16.5, .28), (0, -12.6, 0), 'paving', 0); box((400, 60, .28), (0, 25.6, 0), 'paving', 0); box((400, 8, .28), (0, -34.4, 0), 'paving', 0)
for y in (-20.85, -30.4): box((400, .22, .30), (0, y, .02), 'white', .04)
box((400, .10, .30), (0, -20.4, .002), 'orange', 0)
for i in [k for k in range(-30, 40) if k not in (-3, -2)]: box((2.2, .14, .012), (i * 5, -25.6, .003), 'line', 0)
for i in range(8): box((.55, 9.2, .012), (-15.5 + i * 1.05, -25.6, .006), 'line', 0)
with grab('club', (0, 0, Z)): city_club()
# neighbours
slabs(superell(9, 9, 2.6, 150), 17, 3.4, lambda t, i: 1.1 * math.sin(TAU * 2 * t + i * .42), twist=3.2, green=4, at=(36, 14, Z), accent='orange')
for i, (dx, c, w) in enumerate(((0, 'white', 17), (-3, 'orange', 14), (2.5, 'white', 16), (-2, 'blue', 13), (1.5, 'white', 15), (-1, 'teal', 11))): # stacked homes
    loop_unit(w, 4.6, 13 - i * .6, (-9 + dx, 24 + (i % 2) * 1.6, Z + i * 4.6), c, r=1.5); shrubs(rounded(w - 3, .8, .3, 40, (-9 + dx, 24.8 + (i % 2) * 1.6)), Z + i * 4.6 + 4.6, h=.6, dens=30, size=.18, seed=i)
shell_tower((20, 62, Z))
slabs(superell(9, 9, 3, 130), 20, 3.4, lambda t, i: .8 * math.sin(TAU * 2 * t + i * .35), at=(66, 40, Z), twist=2, accent='blue')
for i, (x, z, c, w) in enumerate(((-62, 0, 'orange', 7), (-54.5, 0, 'white', 7), (-58, 4.2, 'teal', 8))): loop_unit(w, 4.2, 9, (x, -2, Z + z), c, r=1.2)
for i, (x, z, c, w) in enumerate(((52, 0, 'white', 8), (60.5, 0, 'blue', 8), (56, 4.4, 'white', 9), (69, 0, 'orange', 7))): loop_unit(w, 4.4, 9, (x, -3, Z + z), c, r=1.3)
# the city further away, and the other side of the road (seen in the glass)
rr = random.Random(5)
for i in range(16):
    a = math.radians(-8 + i * 11.5); d = rr.uniform(120, 260); q = rr.uniform(7, 11); k = i % 3
    slabs(superell(q, q, rr.uniform(2, 4), 40), int(rr.uniform(7, 20)), 4, (lambda t, i, c=rr.uniform(.2, 1.2): c * math.sin(TAU * 2 * t + i * .4)), at=(math.cos(a) * d, math.sin(a) * d, 0), accent=(None, 'orange', 'teal')[k], edge=.7)
for x, h, c in ((-40, 9, 'beige'), (-24, 13, 'white'), (-4, 8, 'sand'), (14, 15, 'white'), (34, 10, 'beige'), (56, 13, 'white')): loop_unit(15, h, 8, (x, -56, 0), c, r=2.4, rot=180)
for i in range(16): tree(('round', 'cloud')[i % 2], (-60 + i * 8.5, -44 - i % 3, 0), 1.2)
for i in range(40): tree(('round', 'cloud', 'tall')[i % 3], (rr.uniform(24, 130), rr.uniform(8, 60), 0), rr.uniform(1.0, 1.5)) if i % 4 else tree('round', (rr.uniform(-90, -52), rr.uniform(14, 50), 0), 1.3)
# plaza
bat((-15.2, -14.6, Z), 22, 1.15, 'orange', 10); cyl(1.7, .35, (-15.2, -14.6, Z + .17), 'charcoal', bevel=.08); totem((4.2, -17.6, Z), 25, 'SPIN CENTRAL', 4.2)
for i, (x, y, k) in enumerate(((-24, -16.8, 'round'), (10.5, -17.0, 'cloud'), (19.5, -16.8, 'round'), (29, -16.8, 'round'), (40, -16.8, 'cloud'), (-34, -16.8, 'cloud'), (-45, -16.8, 'round'))): planter((x, y, Z), 0, 1.9, 1.05, .6, kind=k, scale=1.05 if k == 'cloud' else 1.0, seed=i + 2)
for x in (-29, -19.2, 1.2, 14.8, 24.5, 34.5, 46, -40): lamp((x, -20.0, Z), 0)
bench((-9.6, -17.4, Z), 195); bench((8.4, -14.4, Z), 175, accent='teal'); bikes((22.5, -14.6, Z), 0, 5); charger((-20.4, -19.9, Z)); charger((-26.2, -19.9, Z))
for x in range(-8, 0): bollard((x * 1.5 + 3.4, -19.7, Z), 'orange')
for x, y in ((-20.6, -13.4), (-23.4, -12.2)): cafe_table((x, y, Z), 0, .5); [shell_chair((x + .95 * math.cos(a), y + .95 * math.sin(a), Z), math.degrees(a) - 90, f) for a, f in ((.3, 'fabricO'), (2.5, 'fabricT'), (4.4, 'fabricB'))]
C = smooth_loop([(12, -12.6), (17.5, -13.6), (21, -11.2), (17, -10.2)], 90); shrubs(C, Z, h=.7, seed=9); band(C, Z, Z + .35, 'white', thick=.22)
car('sport', (2.5, -23.2, 0), -90, 'blue', 'orange'); car('pod', (-20.0, -22.6, 0), 90, 'orange', 'white', 'white'); car('suv', (15.5, -28.0, 0), 90, 'teal', 'white', 'white'); car('saloon', (-29, -28.0, 0), 90, 'white', 'orange', 'charcoal'); car('saloon', (30, -23.2, 0), -90, 'charcoal', 'teal'); car('pod', (42, -28.0, 0), 90, 'white', 'teal', 'teal')
street_life((('A', 'walk', -9.8, -14.4, 80), ('B', 'walk', -11.0, -15.6, 95), ('C', 'stand', -1.2, -14.0, 60), ('D', 'stand', -.2, -13.2, -60), ('E', 'walk', 6.4, -16.8, -80), ('A', 'walk', 14, -18.2, 90), ('D', 'walk', -12.4, -25.0, 10), ('E', 'stand', -13.6, -12.8, -35), ('B', 'walk', 23, -18.4, -90), ('C', 'walk', -22, -18.2, 85)))
person('B', 'stand', (-4.4, -13.4, Z), 25, 'o')
camera((-21.0, -38.5, 4.0), (-.5, -6.5, 7.2), 25); render('1_street', FINAL)
