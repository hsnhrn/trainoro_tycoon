import sys; sys.path.insert(0, __import__('os').path.dirname(__file__)); from furniture import *
FINAL = '--final' in sys.argv; start(); sky(44, 215, clouds=False); mat('stage', (.72, .69, .64), .6)
box((60, 30, .1), (0, 0, -.05), 'stage', 0); box((60, .2, 40), (0, 9, 10), 'stage', 0)
CW = 3.9
def cell(i, name, size): 
    r, c = divmod(i, 5); x, y = (c - 2) * CW, 4.4 - r * 7.6; plate(superell(1.72, 1.35, 2.8, 100, (x, y)), .10, 'white', .1); band(superell(1.72, 1.35, 2.8, 100, (x, y)), 0, .05, ('orange', 'blue', 'teal', 'orange', 'blue')[(c + r) % 5], thick=.06, out=.03)
    label(name, size, (x, y - 1.75, 0)); return x, y, .10
def fit(e, p, s, dy=0, rot=0): e.location = (p[0], p[1] + dy, p[2]); e.scale = (s,) * 3; e.rotation_euler.z = math.radians(rot)
fit(lamp(), cell(0, 'STREET LAMP', '5.6 m'), .56, .2, 28)
fit(tree('round', (0, 0, 0), 1), cell(1, 'TREE', '5.5 m'), .56)
fit(totem((0, 0, 0), 0, 'SPIN CLUB'), cell(2, 'CLUB SIGN', '3.6 m'), .84, 0, 22)
fit(portal((0, 0, 0), 1.7), cell(3, 'DOOR', '3.0 m'), .84, .2, 18)
fit(arch_window((0, 0, 0), 3.4, 2.8, accent='orange', r=1.0), cell(4, 'WINDOW', '3.4 x 2.8 m'), .84, .2, 14)
fit(bench(), cell(5, 'BENCH', '2.4 m'), 1.02, 0, 24)
fit(planter(a=1.3, b=.85, plant=''), cell(6, 'PLANTER', '2.6 m'), 1.08)
fit(bikes(n=4), cell(7, 'BIKE RACK', '4 bikes'), 1.0, 0, 30)
fit(charger(), cell(8, 'CHARGING POST', '1.6 m'), 1.35, 0, 24)
p = cell(9, 'WALL PANEL', 'wood or white')
with grab('panel') as g: rib_panel((-.62, 0, 0), 1.2, 2.2, mt='wood', step=.12, phase=1.0); rib_panel((.64, 0, 0), 1.2, 2.2, mt='white', step=.12, phase=3.4)
fit(g.e, p, 1.0, .3, 14)
camera((0, -32, 21), (0, .3, .4), 61); render('7_objects', FINAL)
