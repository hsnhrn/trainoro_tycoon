import sys; sys.path.insert(0, __import__('os').path.dirname(__file__)); from places import *
FINAL = '--final' in sys.argv; start(); sky(42, 222, clouds=False); mat('stage', (.70, .68, .64), .7); ground((900, 900), 'stage', -.4)
S = ((-46, 38, 'VILLAGE', '14 x 10 m', 14, 11, 'orange', lambda: small_club('WILLOW SPIN', False)), (-1, 38, 'TOWN', '22 x 14 m', 18, 13, 'orange', town_club), (49, 38, 'SUBURB', '30 x 18 m', 22, 15, 'blue', suburb_club),
     (-51, -30, 'CAMPUS', '30 x 18 m', 23, 16, 'teal', campus_club), (0, -30, 'CITY', '30 x 18 m', 24, 16, 'orange', city_club), (59, -28, 'CROWN BAY', '36 x 22 m', 31, 21, 'orange', crown_club))
rr = random.Random(2)
for i, (x, y, nm, sz, a, b, c, fn) in enumerate(S):
    L = superell(a, b, 2.7, 160, (0, -1.5))
    with grab(nm, (x, y, 0)) as g:
        plate(L, .1, 'teal' if i == 5 else ('grass' if i in (0, 2, 3) else 'paving'), .5); band(L, -.4, .22, 'white', thick=.8); band(L, -.4, -.1, c, thick=.5, out=.5)
        if i == 5: plate(superell(27, 18, 2.6, 140), .5, 'paving', .5)
        elif i in (0, 2, 3): plate(smooth_loop([(-a * .7, -b * .55), (0, -b * .98), (a * .7, -b * .55), (a * .75, 0), (0, 2), (-a * .75, 0)], 120), .16, 'paving', .1)
    with grab('club', (x, y, .5 if i == 5 else .15)): fn()
    n = 7 if i < 5 else 9
    for k in range(n):
        t = math.pi * (1.02 + .96 * k / (n - 1)) if k % 2 else math.pi * (.06 + .88 * k / (n - 1)); q = .87
        if abs(math.cos(t)) < .35 and math.sin(t) < 0: continue
        tree('palm' if i == 5 else ('round', 'cloud', 'round')[k % 3], (x + a * q * math.cos(t), y - 1.5 + b * q * math.sin(t), .15), (.75 if i < 2 else .95))
    label(nm, sz, (x, y - b - 3.4, 0))
    person('ABCDE'[i % 5], 'walk', (x - 2, y - b * .82, .2), 20); person('CDEAB'[i % 5], 'walk', (x + 4, y - b * .78, .2), 70)
car('pod', (-55, 30, .16), 60, 'orange', 'white', 'white'); car('sport', (14, -43, .16), 70, 'blue', 'orange'); car('suv', (9.5, 28.5, .16), 75, 'teal', 'white', 'white')
camera((9, -146, 126), (9, 1.5, 0), 33.5); render('8_family', FINAL)
