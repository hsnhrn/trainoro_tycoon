import sys; sys.path.insert(0, __import__('os').path.dirname(__file__)); from buildings import *
FINAL = '--final' in sys.argv; start(); sky(36, 215)
ground((200, 200), 'asphalt'); L = superell(12.6, 8.6, 2.8, 160, (0, -1.6)); plate(L, .06, 'paving', .1); band(L, 0, .07, 'orange', thick=.12)
Z = .06
for k, x, y, rot, p, a, rf in (('pod', -7.0, -.3, 32, 'orange', 'white', 'white'), ('saloon', -2.6, .5, 32, 'white', 'orange', 'charcoal'), ('suv', 2.6, .5, 32, 'teal', 'white', 'white'), ('sport', 7.3, -.3, 32, 'blue', 'orange', 'blue')): car(k, (x, y, Z), rot, p, a, rf)
person('E', 'stand', (-4.9, -2.1, Z), 20); person('D', 'stand', (5.0, -2.2, Z), -15)
for x, s in ((-6.1, 'CITY POD'), (-2.4, 'SALOON'), (2.4, 'FAMILY SUV'), (6.4, 'SPORTS')): label(s, '', (x, -3.4, Z))
B = smooth_loop([(-22, 11), (0, 9.0), (22, 11), (22, 16), (-22, 16)], 200); wall(B, 0, 5.4, 'glass'); fins(B, 0, 5.4, 'white', 1.6); band(B, 5.2, 6.6, 'shell', out=.5, thick=1.4); band(B, 0, .5, 'shell', thick=.6); plate(B, 5.3, 'light', .2); band(B, 6.62, 6.75, 'orange', out=.35, thick=.25)
for i in range(7): box((3.4, .3, 4.4), (-18 + i * 6, 14.0, 2.2), ('beige', 'white', 'teal')[i % 3], .1)
for x in (-13, -9.5, 9.7, 13.5): planter((x, 5.6, 0), 0, 1.4, .8, seed=int(x) + 20)
lamp((-11.4, 1.0, 0), 60); lamp((11.6, 1.0, 0), -60); charger((-.2, 3.6, Z), 0); charger((5.0, 3.6, Z), 0)
for x, h, c in ((-22, 9, 'beige'), (-2, 12, 'white'), (18, 9, 'orange')): loop_unit(17, h, 8, (x, -46, 0), c, r=2.4, rot=180)
for i in range(9): tree('round', (-28 + i * 7, -34, 0), 1.2)
camera((.5, -16.2, 2.5), (.5, 0, 2.75), 29.5); render('6_cars', FINAL)
