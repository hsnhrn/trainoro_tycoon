import sys; sys.path.insert(0, __import__('os').path.dirname(__file__)); from places import *
FINAL = '--final' in sys.argv; start(); sky(38, 235); Z = .12
ground((700, 700), 'grass', -.02); ground((400, 8), 'asphalt', .0, (0, -20)); box((400, 2.6, .22), (0, -14.6, 0), 'paving', 0)
for i in range(-30, 40): box((2.2, .14, .012), (i * 5, -20, .003), 'line', 0)
P = rounded(27, 23.5, [2, 3, 3, 2], 160, (-25, 0)); plate(P, .03, 'asphalt', .1); band(P, 0, .14, 'white', thick=.18); box((6.5, 5, .06), (-25, -13.8, .02), 'asphalt', 0); plate(smooth_loop([(-13, -12.4), (10, -12.4), (12, -8), (11, 9), (-4, 10), (-12, 11)], 160), Z, 'paving', .2)
for k in range(6): y = -8.6 + k * 3.1; [box((5.0, .10, .012), (x, y, .036), 'line', 0) for x in (-34.6, -15.6)]
for k, (kd, p, a, r) in enumerate((('pod', 'orange', 'white', 'white'), ('saloon', 'white', 'orange', 'charcoal'), None or ('suv', 'teal', 'white', 'white'), ('sport', 'blue', 'orange', None), ('pod', 'white', 'teal', 'teal'))): car(kd, (-15.6, -7.0 + k * 3.1, .03), -90, p, a, r)
for k, (kd, p, a, r) in ((0, ('saloon', 'charcoal', 'teal', None)), (2, ('pod', 'blue', 'white', 'white')), (3, ('suv', 'white', 'orange', 'charcoal'))): car(kd, (-34.6, -7.0 + k * 3.1, .03), 90, p, a, r)
with grab('club', (0, 0, Z)): small_club()
for x, y, r in ((-25, 10.6, 180), (-38, -3.0, 90)): lamp((x, y, 0), r, 5.2)
charger((-12.0, -5.4, Z), -90); charger((-12.0, .8, Z), -90); bench((-9.9, 3.4, Z), -90); bikes((-9.4, -5.3, Z), 90, 4); totem((-9.6, -11.6, Z), -35, 'FIRST SERVE', 3.4)
for x, y in ((-5.8, -9.6), (.5, -9.8), (6.6, -9.6)): planter((x, y, Z), 0, 1.6, .7, .5, kind='round', scale=.85, seed=int(x) + 9)
rr = random.Random(3)
for i in range(46):
    x, y = rr.uniform(-75, 70), rr.uniform(17, 70); tree(('cloud', 'round', 'tall')[i % 3], (x, y, 0), rr.uniform(1.0, 1.7))
for x, y in ((-41, -6), (-42, 2), (-41, 9), (14.5, -7), (15, 3)): tree('cloud', (x, y, 0), 1.1)
for x, y, c, w, r in ((22, 20, 'orange', 9, -20), (34, 14, 'white', 10, -10), (-46, 34, 'white', 10, 25), (-10, 30, 'teal', 9, 5), (46, 26, 'white', 9, -25)): loop_unit(w, 4.6, 8, (x, y, 0), c, r=2.0, rot=r); plate(rounded(w - 1, 6, 1, 60), .1, 'grass', .1).location = (x, y + 3.6, 4.6)
person('A', 'walk', (-11.2, -2.2, Z), 95); person('E', 'walk', (-10.9, -1.2, Z), 80); person('C', 'stand', (-10.2, 1.3, Z), -30, 'o'); person('D', 'sit', (-9.8, 3.4, Z), -90); person('B', 'walk', (-19.6, -6.6, .03), 100)
C = smooth_loop([(-38.8, -10.5), (-37.6, 11.5), (-13, 12.6), (-12.8, 13.6), (-39.6, 13.2), (-40.4, -10.5)], 120); shrubs(C, 0, h=.8, dens=26, size=.17)
camera((-27.5, -19.5, 6.0), (-6.2, -1.2, .9), 27); render('2_first', FINAL)
