"""CITY-001 step 2: the furniture of all rooms in the futuristic look, under the old file names and sizes.
blender -b --factory-startup -P export_furniture.py -- [--write] [--sheet=file.png] [names...]   (without --write: only a picture and the numbers)
Every model gets exactly the size and place of the earlier one (footprints, seats and gameplay depend on it)."""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from furnkit import *
M = {}
B4 = 'Concepts/FutureCity/before' # the four earlier hall models that have no export folder of their own
def model(folder, old=None):
    def deco(fn): M[fn.__name__] = (folder, old or (B4 if folder == 'Equipment' else folder), fn); return fn
    return deco
def rr(x0, y0, x1, y1, r, k=4): return rrect(x0, y0, x1, y1, r, k)
def body(m, x0, y0, z0, x1, y1, z1, cell='white', r=.06, k=4, foot=.05, footcell='charcoal'):
    """An upright rounded cabinet standing on a set-back foot."""
    if foot: m.plate(rr(x0 + .03, y0 + .03, x1 - .03, y1 - .01, max(.01, r - .03), 2), z0, z0 + foot, footcell, bev=.002)
    m.plate(rr(x0, y0, x1, y1, r, k), z0 + foot, z1, cell, bev=.02)
# ------------------------------------------------------------------ reception and changing room
@model('Annex')
def ReceptionDesk(m):
    P = [(1.08, .40), (1.09, .06)] + arc(.80, .03, .29, .33, 0, -78, 4) + [(.45, -.35), (0, -.375), (-.45, -.35)] + arc(-.80, .03, .29, .33, -102, -180, 4) + [(-1.09, .06), (-1.08, .40)]; P = P[::-1]
    m.ribbon(inset(P, .05, False), 0, .05, 0, .10, 'glowO'); m.ribbon(P, 0, .07, .08, 1.0, 'white'); m.ribbon(P, -.02, .24, .995, 1.05, 'wood')
    m.ribs(P[2:-2], 23, .035, .018, .17, .90, 'orange'); m.plate(rr(-1.0, -.06, 1.0, .38, .05, 2), .70, .75, 'light', bev=.004, bottom=True)
    m.screen(.40, .20, .46, .27, .88, .75, 'white', 'glass', 180); m.keys(.40, .30, .75, .36, 0); m.cup(-.45, .22, .75, 'blue'); m.box((.30, .21, .02), (-.05, .22, .76), 'blue', bottom=False)
    m.turn([(.05, 0), (.05, .02), (.015, .055)], (-.72, -.22, 1.05), 'gold', 8)
@model('Annex')
def ReceptionSet(m):
    """STAFF-009: the desk with a wall of cabinets 0.95 m behind it (2.0 m deep in all, like the cafe counter). y: desk front -.40, desk back .40, wall 1.60."""
    ReceptionDesk(m); m.place((0, 1.60, 0), 0, lambda: reception_wall(m))
def reception_wall(m):
    """Cabinets with doors, a wooden top and a wooden arch: folders and post on the left, the club's sign, room keys and parcels on the right."""
    m.plate(rr(-1.13, -.24, 1.13, -.01, .06, 3), .08, .86, 'white', bev=.01); m.box((2.14, .19, .08), (0, -.12, .04), 'charcoal', bottom=False); m.plate(rr(-1.15, -.25, 1.15, 0, .07, 3), .86, .90, 'wood', bev=.008)
    for i in range(5): x = -1.09 + .437 * i; m.slab(rrect(x, .15, x + .417, .80, .05, 3), -.252, -.24, ['blue', 'white', 'white', 'white', 'blue'][i], back=False); m.bar(x + .14, .72, x + .28, .735, -.254, 'orange')
    m.slab(rrect(-1.11, .90, 1.11, 2.0, (.0, .45, .45, .0), 6), -.03, 0, 'wood', back=False)
    # the club's sign: a lit round panel with a bat and a ball
    ring = lambda r, cx=0, cz=1.52, n=20: [(cx + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    m.slab(ring(.33), -.05, -.03, 'glowO', back=False); m.slab(ring(.30), -.07, -.05, 'white', back=False); m.slab(ring(.145, -.03, 1.575), -.082, -.07, 'red', back=False)
    m.slab([(.035, 1.475), (.075, 1.51), (.165, 1.39), (.125, 1.355)], -.082, -.07, 'wood', back=False); m.slab(ring(.035, .14, 1.63, 10), -.082, -.07, 'orange', back=False)
    for x0, x1 in ((-1.02, -.42), (.42, 1.02)):
        for z in (1.24, 1.56): m.box((x1 - x0, .19, .025), ((x0 + x1) / 2, -.12, z), 'white')
    for i, c in enumerate(['blue', 'blue', 'orange', 'white', 'white', 'teal', 'blue']): m.book(-.97 + .072 * i, -.20, -.04, 1.2525, .24, .06, c) # folders
    for i, c in enumerate(['orange', 'white', 'blue', 'teal']): m.book(-.95 + .072 * i, -.20, -.04, 1.5725, .24, .06, c)
    m.box((.20, .14, .12), (-.55, -.12, 1.6325), 'peach', bottom=False); m.bar(-.56, 1.5725, -.54, 1.6925, -.192, 'white') # a parcel
    for i in range(3): m.turn([(.045, 0), (.045, .15), (.02, .155)], (.52 + .10 * i, -.12, 1.2525), ['white', 'orange', 'blue'][i], 8) # rolled towels
    m.box((.17, .13, .15), (.91, -.12, 1.3275), 'peach', bottom=False)
    m.turn([(.03, 0), (.06, .015), (.02, .05), (.02, .09), (.065, .19), (.055, .19)], (.60, -.12, 1.5725), 'gold', 10); m.turn([(.05, 0), (.065, .10), (.055, .10)], (.84, -.12, 1.5725), 'white', 8); m.turn([(.05, 0), (.085, .06), (.06, .13), (.0, .16)], (.84, -.12, 1.665), 'green', 8, top=False)
    # on the cabinet: printer, letter trays, a cup
    m.pad(-.98, -.225, -.58, -.045, .90, 1.10, 'white', r=.04, e=.025, k=2); m.bar(-.93, .95, -.63, .975, -.227, 'charcoal'); m.box((.26, .10, .008), (-.78, -.20, .985), 'light'); m.bar(-.68, 1.03, -.62, 1.06, -.227, 'glowT')
    for z in (.90, .96): m.box((.30, .19, .012), (.62, -.125, z + .006), 'charcoal'); m.box((.25, .15, .018), (.62, -.125, z + .021), 'light', bottom=False)
    m.cup(.92, -.13, .90, 'blue')
@model('Annex')
def WaitingChairs(m):
    m.box((1.40, .07, .05), (0, .02, .33), 'charcoal', bevel=.012)
    for x in (-.57, .57): m.turn([(.21, 0), (.20, .015), (.05, .05), (.035, .31)], (x, 0, 0), 'white', 12, sq=1.2, top=False)
    for x, c in ((-.57, 'blue'), (0, 'orange'), (.57, 'blue')):
        m.shell([(-.20, .425), (-.17, .45), (-.02, .445), (.07, .455), (.125, .51), (.165, .63), (.195, .83)], [.38, .50, .53, .53, .52, .50, .36], .02, .018, c, 'white', x); m.box((.12, .16, .07), (x, .0, .375), 'charcoal', bottom=False)
@model('Annex')
def ChangingBench(m):
    m.plate(rr(-.8, -.2, .8, .2, .19, 6), .39, .45, 'wood', 'orange', .012, .03)
    for x in (-.5, .5): m.turn([(.17, 0), (.165, .015), (.07, .10), (.07, .28), (.15, .39)], (x, 0, 0), 'white', 12, top=False, sq=.95)
def lockers(m):
    m.slab(rrect(-.6, 0, .6, 1.9, (.05, .16, .16, .05), 5), -.25, .25, 'white'); m.slab(rrect(-.55, .07, .55, 1.85, (.03, .12, .12, .03), 4), -.256, -.256, 'dark', side=False, back=False)
    C = ['blue', 'white', 'orange', 'white', 'white', 'teal', 'white', 'blue']
    for i in range(8):
        x = -.54 + .27 * (i % 4); z = .085 + .885 * (i // 4); r = [.04] * 4
        if i == 7: r = (.04, .11, .04, .04)
        if i == 4: r = (.04, .04, .11, .04)
        c = C[i]; m.slab(rrect(x + .008, z, x + .262, z + .87, r, 3), -.272, -.25, c, back=False); m.disc(.022, (x + .215, -.2735, z + .43), (0, -1, 0), 'white' if c != 'white' else 'charcoal', 7); m.bar(x + .07, z + .74, x + .19, z + .755, -.2735, 'dark'); m.bar(x + .07, z + .70, x + .19, z + .715, -.2735, 'dark')
    m.box((.06, .01, .012), (0, -.275, .03), 'orange')
M['LockerBank'] = ('Annex', 'Annex', lockers)
@model('Annex')
def NoticeBoard(m):
    m.board(-.6, 1.05, .6, 1.95, -.012, .06, 'white', 'beige', .12, .045, 5)
    for i, (x, z, w, h, c) in enumerate(((-.38, 1.55, .20, .27, 'white'), (-.10, 1.58, .22, .22, 'orange'), (.20, 1.52, .20, .29, 'white'), (-.42, 1.19, .24, .22, 'teal'), (-.08, 1.17, .20, .29, 'white'), (.20, 1.20, .24, .21, 'blue'))):
        m.bar(x, z, x + w, z + h, -.022, c); k = 'light' if c != 'white' else 'grey'; [m.bar(x + .03, z + h * (.25 + .2 * j), x + w * (.55 + .13 * j), z + h * (.25 + .2 * j) + .014, -.0235, k) for j in range(3)]; m.disc(.013, (x + w / 2, -.027, z + h - .02), (0, -1, 0), 'red' if i % 2 else 'navy', 6)
    m.box((.02, .012, .02), (.57, -.034, 1.10), 'orange')
@model('Annex')
def PlantPot(m):
    m.turn([(.13, 0), (.15, .02), (.205, .14), (.215, .30), (.20, .42), (.175, .42), (.17, .38)], (0, 0, 0), ['charcoal', 'orange', 'white', 'white', 'white', 'soil'], 14); m.old('Annex/export/PlantPot', {'Plant': ('mat', 'Plant'), 'Wood': lambda lo, hi: 'green' if hi[2] > .45 else None})
@model('Annex')
def CoatRail(m):
    m.slab(rrect(-.8, 1.64, .8, 1.76, .058, 5), .0, .05, 'wood'); m.slab(rrect(-.74, 1.685, .74, 1.715, .014, 2), -.004, .0, 'orange', back=False)
    for i in range(7): x = -.66 + .22 * i; m.cyl(.012, .13, (x, -.065, 1.70), 'white', seg=6, axis='Y', caps=(False, False)); m.turn([(.014, -.03), (.03, -.012), (.03, .012), (.014, .03)], (x, -.13, 1.70), ['blue', 'orange', 'teal', 'white'][i % 4], 8)
@model('Annex')
def DoorMat(m):
    o = rr(-.9, -.5, .9, .5, .22, 5); m.plate(o, 0, .008, 'charcoal', bev=.004); i0, i1 = inset(o, .045), inset(o, .075); n = len(o); m.add([(x, y, .0095) for x, y in i0 + i1], [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], 'orange', out=(0, 0, 1))
    for k in range(9): x = -.64 + .16 * k; m.bar2(x - .012, -.36, x + .012, .36, .0095, 'grey')
# ------------------------------------------------------------------ sofas and chairs
def sofa(m, x0, x1, yf, yb, seat=.45, back=.85, arm=.62, n=3, col='blue', cushions=('teal', 'white', 'orange'), leg=.10):
    """Seat front at yf, back at yb (yb > yf): a round shell round one long seat; loose cushions beside the seats."""
    w = .19; r = .34; P = [(x0, yf + .06), (x0, yb - r)] + arc(x0 + r, yb - r, r, r, 180, 90, 5)[1:] + [((x0 + x1) / 2, yb)] + arc(x1 - r, yb - r, r, r, 90, 0, 5) + [(x1, yf + .06)]
    q = len(P) - 1; k = lambda t: arm + (back - arm) * min(1, max(0, (min(t, 1 - t) * q - .3) / 4.2)) ** 1.3
    m.plate(rr(x0 + .07, yf + .09, x1 - .07, yb - .06, .2, 4), 0, leg + .02, 'orange', bev=.002, under=.02); m.ribbon(P, 0, w, leg, k, col, soft=.05)
    m.pad(x0 + w - .03, yf, x1 - w + .03, yb - w + .03, leg + .02, seat, col, r=.13, e=.05, k=4)
    for i in range(1, n): x = x0 + w + (x1 - x0 - 2 * w) * i / n; m.bar2(x - .004, yf + .06, x + .004, yb - w, seat + .0015, 'navy')
    xs = [x0 + w + .10, (x0 + x1) / 2 + (x1 - x0) * .165, x1 - w - .10]
    for x, c, yaw in zip(xs, cushions, (24, 0, -24)): m.place((x, yb - w - .035, seat - .01), yaw, lambda: tilt(m, c))
def tilt(m, c):
    n0 = len(m.parts['City'][0]); m.pad(-.17, -.17, .17, .17, 0, .10, c, r=.06, e=.04, k=2, bottom=False); P = m.parts['City'][0]
    for i in range(n0, len(P)): x, y, z = P[i]; a = math.radians(74); P[i] = V((x, -z * math.sin(a) + y * math.cos(a) + .06, (y + .17) * math.sin(a) + z * math.cos(a)))
@model('ClubItems')
def LoungeSofa(m): sofa(m, -1, 1, -.90, 0)
@model('Equipment')
def Lounge(m):
    sofa(m, -1.58, 1.28, -.40, .46, .47, .80, .62, 3, 'blue'); m.turn([(.16, 0), (.155, .02), (.03, .05), (.022, .80)], (1.62, .20, 0), 'white', 10, top=False)
    m.board(1.29, .79, 1.95, 1.21, .16, .23, 'white', 'glass', .06, .02, 4, back=True); m.bar(1.37, 1.08, 1.62, 1.13, .157, 'blue'); m.bar(1.37, .98, 1.75, 1.01, .157, 'glowT'); m.bar(1.37, .90, 1.68, .93, .157, 'light'); m.turn([(.02, 0), (.035, .03), (.02, .06)], (1.86, .16, .88), 'orange', 6)
@model('ClubItems')
def StaffChair(m):
    m.turn([(.18, 0), (.175, .014), (.04, .045), (.028, .2), (.05, .39), (.12, .405)], (0, -.235, 0), 'white', 12, top=False)
    m.place((0, -.235, 0), 0, lambda: m.shell([(-.225, .425), (-.19, .45), (-.03, .445), (.07, .455), (.13, .51), (.175, .64), (.222, .86)], [.34, .42, .44, .44, .43, .41, .28], .02, .018, 'blue', 'white'))
def tableset(m, cx, r, top, seats, backs, chair_r, chair_at, ztop, back_top, orange='orange'):
    m.turn([(.24, 0), (.235, .015), (.06, .06), (.045, .35), (.07, ztop - .06), (.18, ztop - .035)], (0, cx, 0), 'white', 12, top=False)
    m.turn([(r - .03, ztop - .035), (r, ztop - .018), (r - .008, ztop)], (0, cx, 0), [orange, top, top], 24)
    for i in range(4): a = 90 * i; q = math.radians(a - 90); m.place((chair_at * math.cos(q), cx + chair_at * math.sin(q), 0), a + 180, lambda: m.chair(seats[i], backs[i], chair_r, 10, .45, back_top))
@model('RoomFurniture')
def CafeTable(m): tableset(m, -.735, .40, 'white', ['orange', 'blue', 'teal', 'blue'], ['white'] * 4, .20, .53, .75, .75)
@model('ClubItems')
def StaffTable(m): tableset(m, -.72, .42, 'wood', ['blue', 'blue', 'blue', 'blue'], ['white', 'orange', 'white', 'orange'], .20, .515, .75, .84, 'white')
@model('Equipment')
def Bench(m):
    m.plate(rr(-1.1, -.18, 1.1, .18, .17, 6), .385, .44, 'wood', 'orange', .012, .03)
    for x in (-.75, 0, .75): m.turn([(.165, 0), (.16, .015), (.065, .10), (.065, .27), (.14, .385)], (x, 0, 0), 'white', 12, top=False)
@model('TournamentHall')
def TeamBench(m):
    for x in (-.72, .72): m.turn([(.21, 0), (.20, .015), (.07, .08), (.06, .28), (.12, .38)], (x, 0, 0), 'white', 10, top=False)
    m.box((1.7, .10, .04), (0, 0, .385), 'charcoal', bottom=True)
    for i, c in enumerate(('blue', 'blue', 'orange', 'blue', 'blue')):
        x = -.80 + .40 * i; m.shell([(-.225, .425), (-.18, .45), (.0, .445), (.09, .46), (.14, .53), (.18, .68), (.205, .85)], [.34, .385, .395, .395, .39, .37, .30], .02, .014, c, 'white', x)
# ------------------------------------------------------------------ café
def shelf_items(m, seq, y, z): [m.cup(x, y, z, c, h, r) for x, c, h, r in seq]
@model('RoomFurniture')
def CafeCounter(m):
    P = ([(1.0 - .02, -1.30), (.98, -1.62)] + arc(.66, -1.65, .32, .33, 0, -80, 4) + [(0, -1.985)] + arc(-.66, -1.65, .32, .33, -100, -180, 4) + [(-.98, -1.62), (-.98, -1.30)])[::-1]
    m.ribbon(inset(P, .05, False), 0, .04, 0, .10, 'glowO'); m.ribbon(P, 0, .06, .08, 1.0, 'white'); m.ribs(P[1:-1], 25, .032, .018, .16, .90, 'orange')
    m.plate([(-1, -1.30), (-1, -1.62)] + arc(-.66, -1.65, .34, .35, 180, 260, 4) + [(0, -2.0)] + arc(.66, -1.65, .34, .35, -80, 0, 4) + [(1, -1.62), (1, -1.30)], .995, 1.05, 'wood', 'wood', .01, bottom=True); m.box((1.86, .03, .92), (0, -1.335, .54), 'light')
    m.pad(-.80, -1.86, -.32, -1.44, 1.05, 1.40, 'white', r=.09, e=.05, k=3); m.box((.34, .06, .10), (-.56, -1.845, 1.14), 'dark'); m.box((.40, .012, .05), (-.56, -1.866, 1.30), 'orange'); m.cup(-.62, -1.83, 1.07, 'teal', .07, .03); m.cup(-.50, -1.83, 1.07, 'white', .07, .03) # coffee machine
    V0 = rr(.14, -1.82, .84, -1.47, .08, 3); m.plate(V0, 1.05, 1.075, 'white', bev=.004); n = len(V0); m.add([(x, y, z) for z in (1.075, 1.33) for x, y in V0], [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], '-', 'Glass', False); m.plate(V0, 1.325, 1.345, 'white', bev=.004)
    for i in range(6): x, y = .27 + .22 * (i % 3), -1.72 + .15 * (i // 3); m.turn([(.05, 0), (.055, .03), (.03, .07)], (x, y, 1.075), ['peach', 'orange', 'gold'][(i + i // 3) % 3], 8)
    # the back: a cabinet, an arch of wood, two shelves and a ring of light round the menu
    m.plate(rr(-.98, -.25, .98, -.01, .06, 3), .08, .86, 'white', bev=.01); m.box((1.86, .20, .08), (0, -.13, .04), 'charcoal', bottom=False); m.plate(rr(-1, -.26, 1, 0, .07, 3), .86, .90, 'wood', bev=.008)
    for i in range(4): x = -.93 + .47 * i; m.slab(rrect(x, .15, x + .45, .80, .05, 3), -.262, -.25, ['blue', 'white', 'white', 'blue'][i], back=False); m.bar(x + .15, .72, x + .30, .735, -.264, 'orange')
    m.slab(rrect(-.96, .90, .96, 2.0, (.0, .45, .45, .0), 6), -.03, 0, 'wood', back=False); m.slab(rrect(-.40, 1.40, .40, 1.86, .12, 4), -.06, -.03, 'white', back=False); m.slab(rrect(-.36, 1.44, .36, 1.82, .09, 4), -.064, -.064, 'navy', side=False, back=False)
    m.bar(-.22, 1.68, .22, 1.74, -.067, 'light'); m.bar(-.22, 1.60, .12, 1.63, -.067, 'glowO'); m.bar(-.22, 1.53, .16, 1.56, -.067, 'glowT')
    for x0, x1 in ((-.90, -.46), (.46, .90)):
        for z in (1.27, 1.60): m.box((x1 - x0, .17, .025), ((x0 + x1) / 2, -.11, z), 'white'); shelf_items(m, [(x0 + .09, 'orange', .085, .035), (x0 + .21, 'white', .085, .035), (x0 + .34, 'teal' if z < 1.5 else 'glass', .14, .04)], -.10, z + .012)
    m.pad(-.75, -.22, -.52, -.06, .90, 1.18, 'orange', r=.05, e=.03, k=2); shelf_items(m, [(-.2, 'white', .08, .035), (-.08, 'blue', .08, .035), (.35, 'glass', .22, .045), (.48, 'peach', .2, .045)], -.14, .90)
# ------------------------------------------------------------------ offices
def desk(m, x0, x1, y0, top='white', edge='orange', drawer=1, z=.75):
    m.plate(rr(x0, y0, x1, 0, .13, 4), z - .04, z, top, edge, .008, .012, bottom=True); s = drawer; a, b = sorted((s * (x1 - .05), s * (x1 - .33)))
    body(m, a, y0 + .09, 0, b, -.06, z - .04, 'white', .05, 3, .04); [m.slab(rrect(a + .02, .07 + .205 * i, b - .02, .255 + .205 * i, .03, 2), y0 + .078, y0 + .09, ['blue', 'white', 'orange'][i], back=False) for i in range(3)]; [m.bar((a + b) / 2 - .05, .20 + .205 * i, (a + b) / 2 + .05, .212 + .205 * i, y0 + .076, 'charcoal') for i in range(3)]
    x = -s * (x1 - .11); m.plate(rr(x - .035, y0 + .10, x + .035, -.08, .034, 3), 0, z - .04, 'white', bev=.002); m.box((x1 - x0 - .45, .02, .26), (-s * .06, -.09, z - .17), 'light')
@model('RoomFurniture')
def OfficeDesk(m):
    desk(m, -.7, .7, -.70); m.screen(.05, -.24, .54, .32, .85, .75); m.keys(.05, -.48, .75); m.bar2(-.55, -.55, -.33, -.25, .7525, 'light'); m.bar2(-.52, -.50, -.40, -.48, .754, 'blue'); m.cup(-.50, -.14, .75, 'blue'); m.place((0, -1.01, 0), 180, lambda: m.office('blue'))
@model('ClubItems')
def ComputerDesk(m):
    desk(m, -.6, .6, -.65, 'white', 'blue', -1); m.screen(0, -.24, .50, .30, .84, .75, 'charcoal'); m.keys(0, -.45, .75, .38, .27); body(m, .26, -.50, 0, .44, -.10, .42, 'charcoal', .03, 2, .02); m.bar(.29, .32, .41, .34, -.503, 'glowT'); m.cup(.46, -.16, .75, 'orange'); m.place((0, -.96, 0), 180, lambda: m.office('orange', 'charcoal'))
def lamp(m, x, y, z): m.turn([(.07, 0), (.065, .015)], (x, y, z), 'white', 10); m.tube([(x, y, z + .01), (x + .02, y, z + .22), (x - .03, y - .04, z + .36), (x - .12, y - .10, z + .40)], .011, 'white', seg=5, caps=False); m.turn([(.05, 0), (.045, .02), (.02, .05)], (x - .14, y - .115, z + .36), 'orange', 9); m.disc(.044, (x - .14, y - .115, z + .359), (0, 0, -1), 'glow', 8)
@model('ClubItems')
def OfficeTablePaper(m):
    desk(m, -.7, .7, -.70, 'white', 'teal', 1, .75); lamp(m, .10, -.12, .75); [m.book(.40 + .05 * i, -.26, -.03, .75, .28 - .02 * (i % 2), .042, c) for i, c in enumerate(('orange', 'white', 'blue', 'teal'))]
    m.bar2(-.32, -.56, -.04, -.34, .7525, 'light'); m.bar2(-.02, -.56, .26, -.34, .7525, 'white'); [m.bar2(-.28, -.52 + .05 * i, -.10, -.51 + .05 * i, .754, 'grey') for i in range(3)]; m.box((.24, .18, .03), (-.46, -.20, .765), 'charcoal', bottom=False); m.box((.20, .15, .03), (-.45, -.21, .795), 'blue', bottom=False); m.place((0, -1.01, 0), 180, lambda: m.office('teal'))
@model('ClubItems')
def OfficeTableScreen(m):
    desk(m, -.7, .7, -.70, 'wood', 'white', 1, .75); m.screen(-.12, -.20, .56, .33, .85, .75, 'charcoal'); m.keys(-.12, -.47, .75, .40, .28); [m.book(.40 + .05 * i, -.28, -.05, .75, .27 - .02 * (i % 2), .042, c) for i, c in enumerate(('blue', 'orange', 'white'))]; m.cup(-.55, -.18, .75, 'orange'); m.place((0, -1.01, 0), 180, lambda: m.office('orange', 'charcoal'))
@model('ClubItems')
def FilingCabinet(m):
    body(m, -.235, -.62, 0, .235, 0, 1.32, 'white', .06, 4, .05); [(m.slab(rrect(-.20, .09 + .30 * i, .20, .37 + .30 * i, .045, 3), -.636, -.62, c, back=False), m.slab(rrect(-.07, .29 + .30 * i, .07, .315 + .30 * i, .012, 2), -.642, -.636, 'charcoal' if c == 'white' else 'white', back=False)) for i, c in enumerate(('blue', 'white', 'orange', 'white'))]
@model('RoomFurniture')
def StorageShelf(m):
    for x in (-.48, .48): side(m, x)
    for z in (.105, .665, 1.255): m.box((.93, .39, .03), (0, -.21, z), 'white')
    m.box((.93, .30, .03), (0, -.21, 1.93), 'white'); m.bar(-.46, .10, .46, .12, -.4065, 'orange'); m.bar(-.46, .655, .46, .675, -.4065, 'orange'); m.bar(-.46, 1.245, .46, 1.265, -.4065, 'orange'); m.box((.92, .012, 1.80), (0, -.012, 1.0), 'light')
    m.old('RoomFurniture/export/StorageShelf', {'Wood': lambda lo, hi: None if hi[0] - lo[0] < .06 else ('sand' if lo[0] > 0 else 'orange' if lo[2] < .5 else 'beige'), 'White': lambda lo, hi: 'peach' if hi[2] - lo[2] < .06 else 'white'})
    [m.cyl(.042, .36, (-.215, -.19, 1.312 + .078 * i), c, seg=8, axis='X', caps=(True, True)) for i, c in enumerate(('blue', 'white', 'blue'))]; m.turn([(.10, 0), (.14, .20), (.12, .20)], (-.22, -.22, .68), ['blue', 'blue'], 12)
def side(m, x):
    o = rrect(-.42, 0, 0, 2.0, (.02, .14, .14, .02), 4); s = 1 if x > 0 else -1; v = [(x + d, a, b) for d in (-.02, .02) for a, b in o]; n = len(o)
    m.add(v, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [tuple(range(n)), tuple(range(n, 2 * n))], 'white')
@model('ClubItems')
def StaffKitchen(m):
    m.box((1.78, .54, .10), (-.30, -.31, .05), 'charcoal', bottom=False); m.box((1.79, .58, .76), (-.30, -.31, .48), 'white', bottom=False); m.plate(rr(-1.2, -.62, .62, 0, .05, 2), .86, .90, 'wood', bev=.008)
    for i, c in enumerate(('blue', 'white', None, 'orange')):
        x0, x1 = ((-1.18, -.76), (-.74, -.31), (-.29, .20), (.22, .58))[i]
        if c: m.slab(rrect(x0, .13, x1, .83, .05, 3), -.622, -.60, c, back=False); m.slab(rrect((x0 + x1) / 2 - .06, .775, (x0 + x1) / 2 + .06, .79, .007, 2), -.632, -.622, 'charcoal' if c == 'white' else 'white', back=False)
    m.board(-.29, .13, .20, .83, -.626, -.60, 'charcoal', 'glass', .05, .04, 3); m.box((.36, .02, .018), (-.045, -.64, .775), 'metal') # oven
    m.bar2(-1.12, -.47, -.76, -.16, .9025, 'charcoal'); m.tube([(-.94, -.09, .90), (-.94, -.09, 1.13), (-.94, -.14, 1.18), (-.94, -.23, 1.15)], .012, 'chrome', seg=6, caps=False); m.bar2(-.33, -.56, .23, -.08, .9025, 'dark'); [m.disc(.085, (x, -.32, .904), (0, 0, 1), 'glowO' if x < 0 else 'grey', 12, .06) for x in (-.19, .09)]
    m.pad(-.62, -.40, -.38, -.08, .90, 1.24, 'orange', r=.05, e=.03, k=2); m.box((.16, .03, .08), (-.50, -.405, .98), 'dark'); m.cup(-.50, -.415, .945, 'white', .06, .028); m.turn([(.06, 0), (.08, .04), (.075, .16), (.05, .20)], (.42, -.30, .90), 'white', 10)
    m.box((1.80, .02, .56), (-.30, -.012, 1.18), 'light'); m.slab(rrect(-1.2, 1.46, .60, 2.1, (.05, .05, .16, .05), 4), -.35, 0, 'white') # wall cupboards
    for i, c in enumerate(('white', 'orange', 'white', 'blue')): x = -1.17 + .44 * i; m.slab(rrect(x, 1.50, x + .42, 2.06, (.04, .04, .12 if i == 0 else .04, .04), 3), -.366, -.35, c if c != 'white' else 'light', back=False)
    m.add([(-1.1, -.30, 1.457), (.5, -.30, 1.457), (.5, -.26, 1.457), (-1.1, -.26, 1.457)], [(0, 1, 2, 3)], 'glow', out=(0, 0, -1))
    m.slab(rrect(.61, 0, 1.2, 2.1, (.05, .14, .05, .05), 4), -.60, 0, 'white'); m.slab(rrect(.64, .06, 1.17, 1.24, .05, 3), -.62, -.60, 'teal', back=False); m.slab(rrect(.64, 1.27, 1.17, 2.06, (.05, .11, .05, .05), 3), -.62, -.60, 'teal', back=False); [m.box((.022, .03, h), (.70, -.635, z), 'white') for z, h in ((.95, .4), (1.48, .3))]
@model('ClubItems')
def InfoScreen(m):
    m.board(-.31, 1.02, .31, 2.08, -.05, 0, 'white', 'navy', .11, .03, 5); m.slab(rrect(-.22, 1.80, .22, 1.96, .05, 3), -.056, -.05, 'orange', back=False); [m.bar(-.21, 1.66 - .10 * i, .20 - .07 * (i % 3), 1.69 - .10 * i, -.054, 'light' if i % 2 else 'glowT') for i in range(5)]; m.disc(.045, (.17, -.0665, 1.17), (0, -1, 0), 'orange', 10); m.box((.02, .012, .02), (.17, -.062, 1.17), 'orange')
@model('ClubItems')
def WallTv(m):
    m.board(-.625, 1.39, .625, 2.11, -.062, 0, 'white', 'glass', .10, .022, 5); m.bar(-.50, 1.90, -.10, 1.97, -.066, 'blue'); m.bar(-.50, 1.76, .10, 1.79, -.066, 'glowT'); m.bar(-.50, 1.66, .0, 1.69, -.066, 'light'); m.disc(.17, (.33, -.066, 1.76), (0, -1, 0), 'blue', 16); m.disc(.07, (.38, -.068, 1.80), (0, -1, 0), 'orange', 10); m.box((.05, .008, .012), (0, -.066, 1.402), 'orange')
@model('ClubItems')
def WaterCooler(m):
    m.turn([(.13, 0), (.14, .05), (.155, .08), (.16, .62)], (0, -.165, 0), ['charcoal', 'orange', 'white'], 14, top=False); m.turn([(.16, .84), (.155, 1.0), (.10, 1.06), (.07, 1.07)], (0, -.165, 0), 'white', 14, top=False)
    m.ribbon(arc(0, -.165, .16, .16, 215, -35, 10), 0, .02, .62, .84, 'white'); m.box((.24, .02, .22), (0, -.13, .73), 'dark'); m.disc(.15, (0, -.165, .622), (0, 0, 1), 'metal', 12); [m.box((.03, .05, .05), (x, -.165, .81), c) for x, c in ((-.05, 'blue'), (.05, 'orange'))]
    m.turn([(.05, 1.06), (.09, 1.10), (.145, 1.15), (.15, 1.33), (.12, 1.39), (.05, 1.40)], (0, -.165, 0), '-', 12, mat='Water')
# ------------------------------------------------------------------ machines, shop, shelves
def vending(m, c1, c2, goods):
    m.slab(rrect(-.45, .0, .45, 1.85, (.06, .20, .20, .06), 5), -.76, 0, c1); m.slab(rrect(-.42, .06, .42, 1.81, (.04, .16, .16, .04), 4), -.775, -.76, 'white', back=False)
    w = rrect(-.38, .50, .24, 1.72, (.05, .05, .13, .05), 4); m.slab(w, -.779, -.779, 'dark', side=False, back=False); sx = 0
    for r in range(4):
        z = .56 + .285 * r; m.bar(-.35, z - .012, .21, z, -.781, 'glow')
        for i in range(5): c = goods[(i + 2 * r) % len(goods)]; x = -.31 + .105 * i; h = (.19, .15)[i % 2 if goods is SNACK else 0]; m.box((.066, .012, h), (x, -.786, z + h / 2), c, bottom=False); m.bar(x - .028, z + h * .4, x + .028, z + h * .65, -.7925, 'white' if c != 'white' else 'blue')
    m.slab(rrect(.28, .95, .385, 1.50, .035, 3), -.786, -.775, 'charcoal', back=False); m.bar(.30, 1.38, .365, 1.45, -.788, 'glowT'); [m.disc(.012, (.313 + .04 * (i % 2), -.788, 1.29 - .055 * (i // 2)), (0, -1, 0), 'light', 6) for i in range(6)]; m.bar(.31, 1.0, .355, 1.06, -.788, c2)
    m.slab(rrect(-.30, .16, .24, .40, .06, 3), -.790, -.775, 'charcoal', back=False); m.slab(rrect(-.24, .20, .18, .33, .03, 2), -.7925, -.7925, 'dark', side=False, back=False); m.bar(-.38, .455, .38, .47, -.777, c2); m.box((.3, .008, .02), (-.03, -.796, .37), 'white')
DRINK, SNACK = ('orange', 'sky', 'teal', 'white', 'blue'), ('orange', 'gold', 'teal', 'peach', 'blue')
@model('ClubItems')
def VendingDrinks(m): vending(m, 'blue', 'orange', DRINK)
@model('ClubItems')
def VendingSnacks(m): vending(m, 'orange', 'blue', SNACK)
def arch(m, x0, x1, z1, y0, y1, w, cell='white', back='light', r=.2, foot=.06, k=5):
    """An open cabinet: a round-shouldered frame with a back wall."""
    o = rrect(x0, 0, x1, z1, (.03, r, r, .03), k); m.frame(o, (y0, y1), w, cell); m.slab(inset(o, w * .8), y1 - .02, y1 - .02, back, side=False, back=False); m.slab(o, y1 - .001, y1 - .001, cell, side=False, back=False); m.box((x1 - x0 - .06, y1 - y0 - .02, foot), ((x0 + x1) / 2, (y0 + y1) / 2 + .01, foot / 2), 'charcoal', bottom=False) if foot else 0
@model('ClubItems')
def ProShopRack(m):
    arch(m, -.6, .6, 1.8, -.47, 0, .055, 'white', 'light', .24); m.box((1.10, .42, .10), (0, -.22, .08), 'white', bottom=False)
    for z in (.38, .81, 1.22): m.box((1.10, .40, .04), (0, -.23, z), 'wood'); m.box((1.10, .012, .05), (0, -.436, z), 'orange')
    m.slab(rrect(-.36, 1.60, .36, 1.74, .06, 4), -.50, -.45, 'blue'); m.bar(-.22, 1.655, .22, 1.685, -.502, 'glow')
    m.old('ClubItems/export/ProShopRack', {'White': 'white', 'Rubber': lambda lo, hi: 'dark' if hi[2] < 1.6 or lo[2] > 1.2 else None, 'Accent': lambda lo, hi: None if hi[0] - lo[0] > .9 else 'orange' if lo[2] > 1.2 else 'blue', 'Wood': lambda lo, hi: 'wood' if lo[2] > 1.23 and hi[0] - lo[0] < .3 else None})
def cups(m, file, dy=0.): m.old(file, {'Gold': 'gold', 'Trophy': 'gold', 'Wood': lambda lo, hi: 'charcoal' if hi[0] - lo[0] < .4 and hi[2] - lo[2] < .08 and lo[2] > .3 else None})
def trophy(m, file, z1):
    arch(m, -.6, .6, z1, -.20, .23, .05, 'white', 'navy', .30); m.box((1.10, .37, .08), (0, .02, .11), 'white', bottom=False); m.bar(-.5, .13, .5, .145, -.166, 'orange')
    [m.box((1.10, .34, .018), (0, .03, z), 'light') for z in (.47, .89, 1.31)]; [m.bar(-.54, z - .008, .54, z + .008, -.1415, 'glow') for z in (.47, .89, 1.31)]; cups(m, file)
    m.add([(x, -.19, z) for x, z in inset(rrect(-.6, 0, .6, z1, (.03, .30, .30, .03), 5), .05)], [tuple(range(20))], '-', 'Glass', (0, -1, 0)); [m.cyl(.009, .16, (x, -.215, .95), 'gold', seg=6) for x in (-.03, .03)]; m.box((.01, .02, .3), (0, -.20, .95), 'white')
M['TournamentHall/TrophyCabinet'] = ('TournamentHall', 'TournamentHall', lambda m: trophy(m, 'TournamentHall/export/TrophyCabinet', 1.9))
# ------------------------------------------------------------------ gym, physio, showers
@model('RoomFurniture')
def ShowerStall(m):
    m.plate(rr(-.45, -.90, .45, 0, .10, 4), 0, .08, 'white', bev=.015); m.bar2(-.37, -.82, .37, -.08, .082, 'light'); m.disc(.045, (.22, -.67, .084), (0, 0, 1), 'charcoal', 10)
    P = [(-.45, -.88), (-.45, -.13)] + arc(-.33, -.12, .12, .12, 180, 90, 3)[1:] + [(.33, 0)] + arc(.33, -.12, .12, .12, 90, 0, 3)[1:] + [(.45, -.88)]; Q = [V(p) for p in P]; I = inset(P, .03, False)
    m.ribbon(P, 0, .03, .06, lambda t: 2.10 if .13 < t < .87 else 1.98, 'white'); shower_wall(m, I)
    m.tube([(0, -.05, 1.0), (0, -.06, 1.9), (0, -.12, 1.97), (0, -.24, 1.95)], .012, 'chrome', seg=6, caps=False); m.turn([(.11, 0), (.10, .02), (.03, .035)], (0, -.24, 1.90), 'chrome', 12); m.disc(.10, (0, -.24, 1.899), (0, 0, -1), 'light', 12); m.cyl(.035, .06, (0, -.075, 1.01), 'orange', seg=10, axis='Y', caps=(True, True)); m.box((.22, .10, .015), (.24, -.09, 1.2), 'white'); m.cup(.18, -.09, 1.207, 'orange', .15, .025); m.cup(.28, -.09, 1.207, 'blue', .12, .028)
def shower_wall(m, I):
    n = len(I)
    for i in range(n - 1):
        (x0, y0), (x1, y1) = I[i], I[i + 1]; c = V((-(x0 + x1) / 2, -.45 - (y0 + y1) / 2, 0))
        for z0, z1, k in ((.085, .80, 'teal'), (.80, .86, 'orange'), (.86, 1.95, 'mint')): m.add([(x0 * .995, y0 - .003, z0), (x1 * .995, y1 - .003, z0), (x1 * .995, y1 - .003, z1), (x0 * .995, y0 - .003, z1)], [(0, 1, 2, 3)], k, out=c)
@model('RoomFurniture')
def TreatmentBed(m):
    for x in (-.55, .55): m.plate(rr(x - .20, -.62, x + .20, -.08, .16, 4), 0, .04, 'charcoal', bev=.01); m.turn([(.15, .03), (.10, .10), (.09, .34), (.20, .48)], (x, -.35, 0), 'white', 12, top=False, sq=1.1)
    m.plate(rr(-.93, -.68, .93, -.02, .16, 5), .47, .54, 'white', 'orange', .01, .03); m.pad(-.50, -.70, .95, 0, .53, .62, 'blue', .15, .03, 4); m.pad(-.95, -.70, -.515, 0, .53, .62, 'blue', .12, .03, 4); m.pad(-.86, -.56, -.62, -.14, .615, .68, 'white', .07, .025, 3)
@model('RoomFurniture')
def GymMat(m):
    o = rr(-.45, -1.8, .45, 0, .10, 5); m.plate(o, 0, .028, 'blue', 'navy', .01); i0, i1 = inset(o, .05), inset(o, .065); n = len(o); m.add([(x, y, .0295) for x, y in i0 + i1], [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], 'white', out=(0, 0, 1)); [m.bar2(-.36, y - .012, .36, y + .012, .0295, 'teal') for y in (-.45, -.9, -1.35)]; m.disc(.07, (0, -.22, .03), (0, 0, 1), 'orange', 12)
@model('RoomFurniture')
def WeightBench(m):
    O = 'RoomFurniture/export/WeightBench'; m.old(O, {'Metal': lambda lo, hi: 'white' if hi[2] - lo[2] > .5 else 'charcoal', 'Rubber': 'dark'}); m.pad(-.17, -1.3, .17, -.10, .37, .45, 'orange', .10, .025, 4)
    m.group('Bar', (0, -.155, 1.093)); m.old(O, {'Metal': 'chrome', 'Rubber': lambda lo, hi: 'dark' if hi[2] - lo[2] > .28 else 'blue'}, 'Bar'); [m.disc(.10, (s * .621, -.155, 1.093), (s, 0, 0), 'blue', 12, .05) for s in (-1, 1)]; m.g = None
@model('RoomFurniture')
def ExerciseBike(m):
    O = 'RoomFurniture/export/ExerciseBike'; m.old(O, {'Metal': lambda lo, hi: 'white' if hi[2] - lo[2] > .2 and hi[0] - lo[0] < .2 else 'charcoal', 'Rubber': lambda lo, hi: 'charcoal' if hi[2] - lo[2] > .2 else 'dark', 'Screen': 'glass'})
    m.group('Crank', (0, -.405, .398)); m.old(O, {'Metal': 'orange'}, 'Crank'); m.group('PedalL', (.156, -.288, .453), 'Crank'); m.old(O, {'Rubber': 'dark'}, 'PedalL'); m.group('PedalR', (-.156, -.522, .343), 'Crank'); m.old(O, {'Rubber': 'dark'}, 'PedalR'); m.g = None
@model('ClubItems')
def Rower(m):
    O = 'ClubItems/export/Rower'; m.old(O, {'Metal': lambda lo, hi: 'white' if hi[0] - lo[0] > .15 or hi[2] - lo[2] > .2 else 'charcoal', 'Rubber': lambda lo, hi: 'white' if hi[0] - lo[0] > 1 else 'charcoal' if hi[2] - lo[2] > .3 else 'dark', 'Screen': 'glass', 'LoungeFabric': 'orange'})
    m.group('Handle', (.676, -.275, .484)); m.old(O, {'LoungeFabric': 'orange'}, 'Handle'); m.group('Seat', (-.45, -.275, .412)); m.old(O, {'LoungeFabric': 'blue', 'Metal': 'charcoal'}, 'Seat'); m.g = None
@model('ClubItems')
def Treadmill(m):
    O = 'ClubItems/export/Treadmill'; m.old(O, {'Metal': 'white', 'GymMat': lambda lo, hi: 'orange' if hi[1] - lo[1] > .8 else 'glowT', 'Rubber': lambda lo, hi: 'white' if lo[2] > 1.2 and hi[0] - lo[0] > .3 else 'charcoal', 'Screen': 'glass'})
    m.group('Belt', (0, -.857, .26)); m.old(O, {'Rubber': ('mat', 'Rubber')}, 'Belt'); m.g = None
@model('ClubItems')
def DumbbellRack(m):
    for x in (-.60, .60): side2(m, x)
    for z, y in ((.30, -.30), (.72, -.18)): m.box((1.17, .20, .03), (0, y, z), 'white'); m.box((1.17, .014, .05), (0, y - .105, z), 'orange')
    for z, y in ((.36, -.30), (.78, -.18)):
        for i in range(6): x = -.475 + .19 * i; c = ('blue', 'charcoal', 'orange')[i // 2]; m.cyl(.016, .20, (x, y, z), 'metal', seg=5, axis='Y', caps=(False, False)); [m.cyl(.055, .06, (x, y + d, z), c, seg=8, axis='Y', caps=(True, True)) for d in (-.085, .085)]
def side2(m, x):
    o = [(-.50, 0), (0, 0), (0, .10), (-.06, .82), (-.10, .90), (-.20, .90), (-.26, .84), (-.44, .30), (-.50, .10)]; n = len(o); v = [(x + d, a, b) for d in (-.05, .05) for a, b in o]; m.add(v, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [tuple(range(n)), tuple(range(n, 2 * n))], 'white')
# ------------------------------------------------------------------ hall and tournament
@model('Equipment')
def ScorerDesk(m):
    m.plate(rr(-.35, -.2, .35, .2, .12, 4), .67, .71, 'white', 'orange', .008, .012, bottom=True); m.turn([(.19, 0), (.18, .015), (.05, .06), (.04, .4), (.12, .67)], (0, 0, 0), 'white', 12, top=False); m.box((.40, .10, .03), (0, .055, .725), 'charcoal'); [m.board(x, .74, x + .165, .97, .03, .08, 'charcoal', c, .02, .014, 2, back=True) for x, c in ((-.175, 'white'), (.01, 'orange'))]
@model('Equipment')
def BallBasket(m): m.old(B4 + '/export/BallBasket', {'Metal': lambda lo, hi: 'orange' if hi[2] < .35 else 'white', 'Rubber': 'charcoal', 'Ball': 'peach'})
@model('TournamentHall')
def ScorerTable(m):
    m.plate(rr(-.6, -.25, .6, .25, .14, 4), .71, .75, 'white', 'orange', .008, .012, bottom=True); P = arc(0, .05, .53, .27, 190, 350, 10); m.ribbon(P, 0, .03, .10, .70, 'blue'); m.ribbon(P, -.004, .034, .30, .36, 'orange'); m.ribbon(P, .0, .03, .0, .10, 'charcoal')
    m.old('TournamentHall/export/ScorerTable', {'Rubber': 'charcoal', 'White': 'white', 'Metal': lambda lo, hi: 'metal' if lo[2] > .9 else None})
@model('TournamentHall')
def SpectatorStand(m):
    for i, (y0, z) in enumerate(((-1.05, .012), (-.35, .41), (.35, .81))):
        m.box((3.0, .70, max(.012, z)), (0, y0 + .35, z / 2), 'white', bottom=False); m.bar2(-1.48, y0 + .02, 1.48, y0 + .69, z + .002, 'charcoal'); i and m.bar(-1.46, z - .05, 1.46, z - .02, y0 - .003, 'glowO')
        for k in range(5):
            x = -1.12 + .56 * k; c = 'orange' if (k + i) % 5 == 2 else 'blue'; y = y0 + .35; m.box((.10, .14, .38), (x, y + .02, z + .20), 'light', bottom=False)
            m.place((x, y, z), 0, lambda: m.shell([(-.22, .43), (-.18, .45), (.06, .455), (.15, .49), (.22, .585)], [.38, .44, .46, .46, .40], .025, .015, c, c))
    for s in (-1, 1): m.tube([(s * 1.455, -.98, .01), (s * 1.455, -.97, .58), (s * 1.455, -.33, .97), (s * 1.455, .38, 1.38), (s * 1.455, 1.0, 1.385), (s * 1.455, 1.0, .82)], .02, 'white', seg=5, caps=False); [m.cyl(.014, h, (s * 1.455, y, z + h / 2), 'white', seg=4, caps=(False, False)) for y, z, h in ((-.33, .41, .55), (.37, .81, .56))]
    m.tube([(-1.455, 1.0, 1.385), (1.455, 1.0, 1.385)], .02, 'white', seg=5, caps=False)
@model('TournamentHall')
def CourtBarrier(m):
    o = rrect(-1, .05, 1, .70, (.10, .18, .10, .18), 4); m.frame(o, (-.018, .018), .035, 'white', 'White'); m.slab(inset(o, .03), -.004, .004, '-', 'Barrier', side=False)
    for sy in (-1, 1): v = [(x * -sy, sy * .006, z + d) for x, z in ((-.93, .13), (-.3, .11), (.3, .13), (.72, .18), (.94, .24)) for d in (0, .035)]; m.add(v, [(2 * k, 2 * k + 1, 2 * k + 3, 2 * k + 2) for k in range(4)], '-', 'White', (0, sy, 0))
    for x in (-.80, .80): m.box((.05, .06, .025), (x, 0, .0125), '-', 'Metal', bottom=False); m.box((.035, .03, .05), (x, 0, .045), '-', 'Metal', bottom=False)
@model('TournamentHall')
def WinnersPodium(m):
    for x, h, c in ((-.60, .28, 'blue'), (.60, .18, 'blue'), (0, .40, 'orange')):
        w = .30; o = rr(x - w, -.29, x + w, .30, .12, 5); m.plate(o, .03, h, c, 'white', .015); m.plate(inset(o, .025), 0, .035, 'glowO' if c == 'orange' else 'glowT', bev=.001)
    m.old('TournamentHall/export/WinnersPodium', {'Gold': 'gold'})
@model('ClubItems')
def UmpireChair(m):
    m.old('ClubItems/export/UmpireChair', {'Metal': 'white', 'Rubber': lambda lo, hi: 'charcoal', 'Wood': lambda lo, hi: 'orange' if hi[1] < -.5 else None})
    m.place((0, -.30, .62), 0, lambda: m.shell([(-.20, .43), (-.16, .455), (.0, .45), (.07, .47), (.11, .54), (.14, .78), (.155, 1.08)], [.44, .54, .56, .56, .55, .52, .40], .025, .02, 'blue', 'white'))
@model('ClubItems')
def Scoreboard(m):
    m.board(-.8, 1.36, .8, 2.2, -.28, -.16, 'white', 'dark', .14, .035, 5, back=True)
    for x in (-.55, .55): m.turn([(.215, 0), (.21, .02), (.06, .06), (.04, 1.40)], (x, -.225, 0), ['charcoal', 'white', 'white'], 10, top=False, sq=1.04)
    m.old('ClubItems/export/Scoreboard', {'Accent': lambda lo, hi: 'glowO' if hi[0] < 0 else 'glowT'}); m.box((1.2, .01, .02), (0, -.283, 1.44), 'orange'); m.box((.02, .01, .56), (0, -.284, 1.80), 'charcoal')
# ------------------------------------------------------------------ new shop items: the same clever shapes in the city colours
S = 'ShopItems/export/'
@model('ShopItems')
def IceBath(m): m.old(S + 'IceBath', {'Glass': ('mat', 'Glass'), 'Led': 'glowT', 'Metal': 'white', 'Rubber': 'charcoal', 'Screen': 'glass', 'Seat': 'blue', 'Water': ('mat', 'Water'), 'White': 'white', 'Wood': 'wood'})
@model('ShopItems')
def ChampionsWall(m):
    m.slab(rrect(-1.5, 0, 1.5, 2.4, (.05, .40, .40, .05), 5), -.07, -.01, 'navy'); m.frame(rrect(-1.5, 0, 1.5, 2.4, (.05, .40, .40, .05), 5), (-.10, -.07), .035, 'orange'); m.old(S + 'ChampionsWall', {'Accent': 'orange', 'Gold': lambda lo, hi: None if hi[0] - lo[0] > 2 or hi[2] - lo[2] > 1.5 else 'gold', 'GymMat': 'teal', 'LoungeFabric': 'blue', 'Seat': 'blue', 'White': 'white'})
    m.plate(rr(-1.45, -.41, 1.45, -.07, .15, 5), 0, .63, 'white', bev=.01); m.plate(rr(-1.48, -.43, 1.48, -.06, .16, 5), .625, .67, 'wood', bev=.01); m.bar(-1.05, 2.27, 1.05, 2.30, -.074, 'glow'); m.ribs([(-1.28, -.41), (1.28, -.41)], 12, .05, .012, .08, .56, 'orange')
@model('ShopItems')
def FanShop(m): m.old(S + 'FanShop', {'Accent': 'orange', 'Ball': lambda lo, hi: 'peach' if hi[2] < .75 else 'orange' if lo[0] < 0 else 'teal', 'Metal': lambda lo, hi: 'white' if hi[2] - lo[2] > .3 else 'metal', 'Rubber': 'charcoal', 'Screen': 'glass', 'Seat': lambda lo, hi: 'blue' if hi[2] - lo[2] < 1.2 and hi[0] - lo[0] < 1.5 else 'white', 'Velvet': 'navy', 'White': 'white', 'Wood': lambda lo, hi: 'wood' if hi[2] - lo[2] < .2 else 'light'})
@model('ShopItems')
def MassageChair(m): m.old(S + 'MassageChair', {'Led': 'glowT', 'LoungeFabric': 'orange', 'Metal': 'chrome', 'Rubber': 'charcoal', 'Screen': 'glass', 'White': 'white'})
@model('ShopItems')
def PressWall(m): m.old(S + 'PressWall', {'Accent': 'orange', 'Ball': 'orange', 'Glass': ('mat', 'Glass'), 'Gold': 'orange', 'Led': 'glowT', 'LoungeFabric': 'orange', 'Metal': lambda lo, hi: 'white' if hi[2] - lo[2] > 1 else 'metal', 'Rubber': 'charcoal', 'Seat': 'blue', 'Velvet': 'blue', 'White': 'white'})
@model('ShopItems')
def ReactionWall(m): m.old(S + 'ReactionWall', {'Ball': 'glowO', 'Gold': 'glowO', 'Led': 'glowT', 'Metal': lambda lo, hi: 'white', 'Rubber': lambda lo, hi: 'navy' if hi[2] - lo[2] > 1 else 'charcoal', 'Screen': 'glass', 'White': 'light'})
@model('ShopItems')
def RentalRack(m):
    arch(m, -.7, .7, 1.61, -.46, 0, .055, 'white', 'light', .26); m.slab(rrect(-.42, 1.40, .42, 1.55, .07, 4), -.50, -.44, 'blue'); m.bar(-.25, 1.462, .25, 1.49, -.502, 'glow'); [m.box((1.29, .34, .03), (0, -.20, z), 'wood') for z in (.22, .60, .98)]; [m.box((1.29, .012, .045), (0, -.375, z), 'orange') for z in (.22, .60, .98)]
    m.old(S + 'RentalRack', {'Accent': 'orange', 'Rubber': 'charcoal', 'Wood': lambda lo, hi: 'wood' if hi[0] - lo[0] < .12 and hi[2] - lo[2] < .25 else None})
@model('ShopItems')
def SmoothieBar(m): m.old(S + 'SmoothieBar', {'Accent': 'orange', 'Ball': lambda lo, hi: 'orange' if lo[0] < 0 else 'peach', 'Fresh': lambda lo, hi: 'teal' if hi[2] - lo[2] > .5 or hi[0] - lo[0] > .5 else 'green', 'Glass': ('mat', 'Glass'), 'Gold': 'gold', 'Marble': 'white', 'Rubber': 'charcoal', 'Screen': 'glass', 'White': 'white', 'Wood': lambda lo, hi: 'light' if hi[2] - lo[2] > 1.5 else 'wood' if hi[2] - lo[2] < .2 else 'white'})
@model('ShopItems')
def SpeedDisplay(m):
    m.board(-.75, 1.11, .75, 2.08, -.28, -.17, 'white', 'dark', .14, .035, 5, back=True); m.old(S + 'SpeedDisplay', {'Ball': 'glowO', 'Led': 'glowT', 'White': 'peach'}); [m.turn([(.05, .03), (.035, .08), (.035, 1.15)], (x, -.225, 0), 'white', 10, top=False) for x in (-.40, .40)]; m.plate(rr(-.75, -.50, .75, 0, .22, 5), 0, .05, 'charcoal', bev=.012)
# ------------------------------------------------------------------ Crown Bay: white, gold and night blue with orange
C = 'CrownBay/export/'
@model('CrownBay')
def AcademyStation(m): m.old(C + 'AcademyStation', {'Ball': 'orange', 'Gold': 'gold', 'Led': 'glowT', 'Metal': 'white', 'Net': 'white', 'Rubber': 'charcoal', 'Screen': 'glass', 'TableTop': 'blue', 'White': 'white'})
@model('CrownBay')
def BallChair(m): m.old(C + 'BallChair', {'Ball': 'orange', 'Gold': 'gold', 'White': 'white'})
@model('CrownBay')
def BatSculpture(m): m.old(C + 'BatSculpture', {'Accent': 'orange', 'Gold': 'gold', 'Marble': 'white', 'Rubber': 'navy', 'White': 'white', 'Wood': 'wood'})
@model('CrownBay')
def HotTub(m): m.old(C + 'HotTub', {'Ball': 'orange', 'Gold': 'gold', 'Marble': 'white', 'Water': ('mat', 'Water'), 'White': 'light'})
@model('CrownBay')
def LedWall(m): m.old(C + 'LedWall', {'Gold': 'gold', 'Rubber': 'dark'})
@model('CrownBay')
def RobotDock(m): m.old(C + 'RobotDock', {'Gold': 'orange', 'Led': 'glowT', 'Metal': 'chrome', 'Rubber': 'charcoal', 'Screen': 'glass', 'White': 'white'})
@model('CrownBay')
def Sauna(m): m.old(C + 'Sauna', {'Glass': ('mat', 'Glass'), 'Gold': 'gold', 'Led': 'glowO', 'Metal': 'grey', 'Rubber': 'charcoal', 'Wood': 'wood'})
@model('CrownBay')
def StudioCamera(m): m.old(C + 'StudioCamera', {'Ball': 'red', 'Glass': 'glass', 'Metal': 'white', 'Rubber': 'charcoal', 'Screen': 'sky'})
@model('CrownBay')
def StudioDesk(m): m.old(C + 'StudioDesk', {'Gold': 'gold', 'Led': 'glowT', 'Metal': 'white', 'Rubber': 'charcoal', 'Screen': 'glass', 'TableTop': 'white', 'Velvet': lambda lo, hi: 'navy' if hi[2] - lo[2] > 2 else 'orange', 'White': 'white'})
@model('CrownBay')
def TableBar(m): m.old(C + 'TableBar', {'Ball': 'orange', 'Glass': 'sky', 'Gold': 'gold', 'Led': 'glowO', 'Net': 'white', 'TableTop': 'blue', 'Velvet': 'navy', 'White': 'white'})
@model('CrownBay')
def TableCoffee(m): m.old(C + 'TableCoffee', {'Ball': 'orange', 'Gold': 'gold', 'Net': 'white', 'TableTop': 'blue', 'White': 'white', 'Wood': 'wood'})
# models that never had an earlier form: their size [low corner, high corner]
NEW = {'ReceptionSet': ([-1.15, -.40, 0], [1.15, 1.60, 2.0])}
if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; write = '--write' in a; pic = next((x[8:] for x in a if x.startswith('--sheet=')), None); names = [x for x in a if not x.startswith('--')] or list(M); bpy.ops.wm.read_factory_settings(use_empty=True); done = []; bad = 0
    for n in names:
        folder, src, fn = M[n]; m = F(n.split('/')[-1]); fn(m); o = {} if n in NEW else source(f'{src}/export/{m.name}'); P = NEW[n] if n in NEW else [q for L in o.values() for c in L for q in (c[3], c[4])]; lo = [min(p[i] for p in P) for i in range(3)]; hi = [max(p[i] for p in P) for i in range(3)]
        t0 = sum(len(f) - 2 for L in o.values() for c in L for f in c[1]); b0, b1 = m.bounds(); ok = m.fit(lo, hi); t = m.tris(); bad += not ok; p0, p1 = len(o), len(m.parts)
        print(f'MODEL {n}: triangles {t0} -> {t}{"  HEAVIER" if t > max(t0, 1500) else ""}, parts {p0} -> {p1}{"  MORE PARTS" if p1 > p0 else ""} {list(m.parts)}'); m.build(); done.append(m)
        if write: 
            for d in (os.path.join(MODELS, folder), os.path.join(os.path.dirname(__file__), '../export', folder)): os.makedirs(d, exist_ok=True); m.export(os.path.join(d, m.name + '.fbx'))
    print('ALL SIZES RIGHT' if not bad else f'{bad} MODELS OF THE WRONG SIZE')
    if pic: from sheet import sheet; sheet([m.root for m in done], pic, per=6)
