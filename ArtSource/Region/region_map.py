"""REGION-001: renders the illustrated region map (top-down 3D relief). Run: blender -b --factory-startup -P region_map.py -- out.png [scale]
Town positions are the pins' averages in RegionClubs.Defaults() (0-1 from the bottom left); map plane = 16 x 9 units."""
import bpy, math, random, sys
from mathutils import noise, Vector
out = sys.argv[sys.argv.index('--') + 1]
scale = float(sys.argv[sys.argv.index('--') + 2]) if len(sys.argv) > sys.argv.index('--') + 2 else 1.0
random.seed(7)
W, H = 16.0, 9.0
P = lambda x, y: (x * W, y * H)
towns = dict(home=(.47,.47,1.0), village=(.32,.65,.45), hazelmoor=(.11,.665,.45), fernhollow=(.185,.17,.45), smalltown=(.38,.30,.6), brackenford=(.215,.445,.6),
 tidewell=(.66,.155,.65), suburb=(.595,.345,.8), unitown=(.545,.77,.9), eastmere=(.27,.88,.8), larkspur=(.48,.11,.8), silverbrook=(.71,.475,.9),
 caldermouth=(.745,.85,1.0), city=(.605,.575,1.25), ironvale=(.405,.92,1.0), vesper=(.845,.65,1.15), crownbay=(.88,.33,1.0))
river = [(.02,.80),(.12,.77),(.20,.72),(.26,.755),(.36,.77),(.45,.71),(.53,.68),(.62,.70),(.70,.76),(.78,.77),(.86,.80),(.95,.82)]
river2 = [(.28,.53),(.34,.50),(.40,.40),(.48,.34),(.52,.25),(.57,.17),(.60,.08),(.61,-.02)]

def coast(y):  # x (0-1) of the shore at height y
    return .925 + .025*math.sin(y*9+1) + .015*math.sin(y*23) - .10*max(0,1-abs(y-.03)/.16) - .035*max(0, 1-abs(y-.46)/.09)
def south(x):  # shore on the south side near Tidewell
    return .085*max(0, min(1,(x-.55)/.1)) + .012*math.sin(x*40)
def seg(p, a, b):
    ax, ay = a; bx, by = b; px, py = p
    dx, dy = bx-ax, by-ay; t = max(0, min(1, ((px-ax)*dx+(py-ay)*dy)/(dx*dx+dy*dy)))
    return math.hypot(px-ax-t*dx, py-ay-t*dy)
def smooth(pts, n=8):
    r = []
    for i in range(len(pts)-1):
        p0, p1, p2, p3 = pts[max(0,i-1)], pts[i], pts[i+1], pts[min(len(pts)-1,i+2)]
        for k in range(n):
            t = k/n
            r.append(tuple(.5*((2*p1[j])+(-p0[j]+p2[j])*t+(2*p0[j]-5*p1[j]+4*p2[j]-p3[j])*t*t+(-p0[j]+3*p1[j]-3*p2[j]+p3[j])*t**3) for j in (0,1)))
    return r+[pts[-1]]
R1 = [P(*p) for p in smooth(river)]; R2 = [P(*p) for p in smooth(river2)]
def rd(x, y): return min(min(seg((x,y),a,b) for a,b in zip(R1,R1[1:])) - .07, min(seg((x,y),a,b) for a,b in zip(R2,R2[1:])) - .045)
def flat(x, y):
    f = 1.0
    for tx, ty, s in towns.values():
        d = math.hypot(x-tx*W, y-ty*H); f = min(f, max(0, min(1, (d-.45*s-.1)/.8)))
    return f
def height(x, y):
    u, v = x/W, y/H
    land = min((coast(v)-u)*W, (v-south(u))*H)
    if land < 0: return max(-.35, land*.5) - .04
    h = min(.05, land*.2)
    n = noise.fractal(Vector((x*.55, y*.55, 3.1)), 1.0, 2.1, 5)
    hills = max(0, 1-u/.40)*.75 + max(0,(v-.84)/.16)*max(0,1-abs(u-.55)/.2)*.7
    h += (.05*(n+.6) + hills*max(0, n*.9+.42)) * min(1, land/1.2) * flat(x, y)
    r = rd(x, y)
    if r < .30: h = min(h, h*max(0, r)/.30 + (-.05 if r < 0 else .008))
    return h

scene = bpy.context.scene
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
def mat(name, col, rough=.85, vcol=False):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough
    if vcol:
        a = m.node_tree.nodes.new('ShaderNodeVertexColor'); a.layer_name = 'Col'
        m.node_tree.links.new(a.outputs['Color'], b.inputs['Base Color'])
    return m
def mesh(name, v, f, ms, idx=None):
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f)
    for m in ms: me.materials.append(m)
    if idx: me.polygons.foreach_set('material_index', idx)
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); return o

# Terrain
NX, NY = 480, 270
hs = [[height((i/NX*1.06-.03)*W, (j/NY*1.06-.03)*H) for i in range(NX+1)] for j in range(NY+1)]
v = [((i/NX*1.06-.03)*W, (j/NY*1.06-.03)*H, hs[j][i]) for j in range(NY+1) for i in range(NX+1)]
f = [(j*(NX+1)+i, j*(NX+1)+i+1, (j+1)*(NX+1)+i+1, (j+1)*(NX+1)+i) for j in range(NY) for i in range(NX)]
land = mesh('Land', v, f, [mat('Land', (.2,.4,.12), .95, True)])
ca = land.data.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
mix = lambda a, b, t: tuple(a[k]+(b[k]-a[k])*max(0,min(1,t)) for k in range(3))
for k, (x, y, z) in enumerate(v):
    n = noise.noise(Vector((x*1.3, y*1.3, 9)))*.5+.5
    c = mix((.17,.34,.08), (.33,.46,.13), n)
    cell = noise.cell(Vector((math.floor(x*1.7+y*.4), math.floor(y*2.0-x*.3), 1)))
    if x/W > .22 and cell > .15: c = mix(c, (.62,.55,.22) if cell > .6 else (.40,.52,.16), .6)   # fields
    if z > .28: c = mix(c, (.36,.33,.26), (z-.28)/.3)
    if z > .62: c = mix(c, (.92,.93,.95), (z-.62)/.12)
    if z < .035 and rd(x, y) > .2: c = mix((.84,.74,.50), c, (z-.012)/.023)                         # beach
    ca.data[k].color = (*c, 1)
for p in land.data.polygons: p.use_smooth = True

# Sea and rivers
mesh('Sea', [(-1,-1,0),(W+1,-1,0),(W+1,H+1,0),(-1,H+1,0)], [(0,1,2,3)], [mat('Sea', (.045,.25,.38), .25)])

# Roads
def ground(x, y): return height(x, y)
def road(a, b, w, m, bend=.12):
    ax, ay = P(*towns[a][:2]); bx, by = P(*towns[b][:2]); n = 40; vs, fs = [], []
    dx, dy = bx-ax, by-ay; L = math.hypot(dx, dy); px, py = -dy/L, dx/L
    pts = [(ax+dx*t/n+px*math.sin(t/n*math.pi)*bend*L*.6, ay+dy*t/n+py*math.sin(t/n*math.pi)*bend*L*.6) for t in range(n+1)]
    for i, (x, y) in enumerate(pts):
        q = pts[min(n, i+1)]; r = pts[max(0, i-1)]; l = math.hypot(q[0]-r[0], q[1]-r[1]); ox, oy = -(q[1]-r[1])/l*w, (q[0]-r[0])/l*w
        z = max(.02, max(ground(x+ox*k, y+oy*k) for k in (-1,0,1))) + .018
        vs += [(x-ox, y-oy, z), (x+ox, y+oy, z)]
    for i in range(n): fs.append((2*i, 2*i+1, 2*i+3, 2*i+2))
    mesh('Road', vs, fs, [m]); return pts
rm = mat('Road', (.80,.74,.60)); hw = mat('Highway', (.93,.80,.42))
roads = []
for a, b, w, m, bend in [('home','city',.034,hw,.1),('city','vesper',.034,hw,-.1),('city','unitown',.03,hw,.1),('home','brackenford',.024,rm,-.15),('home','smalltown',.024,rm,.1),
  ('home','village',.024,rm,-.1),('brackenford','hazelmoor',.02,rm,.15),('village','eastmere',.02,rm,.1),('eastmere','ironvale',.024,rm,-.1),('ironvale','unitown',.026,rm,-.15),('unitown','caldermouth',.026,rm,-.1),
  ('smalltown','fernhollow',.02,rm,.1),('smalltown','larkspur',.024,rm,-.1),('larkspur','tidewell',.024,rm,.15),('suburb','home',.024,rm,.1),('suburb','silverbrook',.026,rm,.1),
  ('silverbrook','crownbay',.030,hw,-.1),('silverbrook','city',.026,rm,.1),('suburb','tidewell',.022,rm,.1),('vesper','silverbrook',.022,rm,-.15)]:
    roads += road(a, b, w, m, bend)

# Towns: little blocks with roofs (one mesh)
bv, bf, bi = [], [], []
bm = [mat('Wall', (.86,.82,.74)), mat('RoofRed', (.55,.17,.09)), mat('RoofBrown', (.36,.20,.12)), mat('RoofBlue', (.17,.27,.40)), mat('Tower', (.62,.72,.80), .35), mat('Gold', (.95,.66,.16), .35)]
def block(x, y, sx, sy, h, ang, roof, flat_roof=False):
    z = max(0, ground(x, y)) - .02; b = len(bv); c, s = math.cos(ang), math.sin(ang)
    q = lambda a, d, e: bv.append((x+a*c-d*s, y+a*s+d*c, z+e))
    for a, d in ((-sx,-sy),(sx,-sy),(sx,sy),(-sx,sy)): q(a, d, 0)
    for a, d in ((-sx,-sy),(sx,-sy),(sx,sy),(-sx,sy)): q(a, d, h)
    for i in range(4): bf.append((b+i, b+(i+1)%4, b+4+(i+1)%4, b+4+i)); bi.append(4 if flat_roof else 0)
    if flat_roof: bf.append((b+4,b+5,b+6,b+7)); bi.append(roof); return
    q(-sx, 0, h+sy*.8); q(sx, 0, h+sy*.8)
    bf.extend([(b+4,b+5,b+9,b+8),(b+7,b+8,b+9,b+6)]); bi.extend([roof, roof]); bf.extend([(b+4,b+8,b+7),(b+5,b+6,b+9)]); bi.extend([0,0])
houses = []
for name, (tx, ty, s) in towns.items():
    cx, cy = P(tx, ty); big = s >= .95; tries = 0; want = int(50*s*s)+8; placed = 0
    while placed < want and tries < 4000:
        tries += 1
        r = (random.random()**.7)*.72*s; a = random.random()*math.tau; x, y = cx+r*math.cos(a)*1.25, cy+r*math.sin(a)*.8
        if ground(x, y) < .012 or rd(x, y) < .1 or not .1 < y < H-.1: continue
        if any(math.hypot(x-hx, y-hy) < .125 for hx, hy in houses) or any(math.hypot(x-px, y-py) < .06 for px, py in roads): continue
        houses.append((x, y)); placed += 1
        if big and r < .34*s and name != 'home': block(x, y, .04, .04, random.uniform(.10,.34)*s, .2, 4, True)
        else: block(x, y, random.uniform(.045,.065), random.uniform(.03,.042), random.uniform(.035,.06), random.choice((.2,.2+math.pi/2)), random.choice((1,1,2,3)))
cx, cy = P(*towns['crownbay'][:2]); block(cx+.05, cy-.12, .2, .12, .16, .1, 5, True)
mesh('Houses', bv, bf, bm, bi)

# Trees: cones, thick in the Fernhollow forest
tv, tf, ti = [], [], []
def tree(x, y, s, k):
    z = ground(x, y)-.01; b = len(tv)
    for i in range(6): a = i/6*math.tau; tv.append((x+s*math.cos(a), y+s*math.sin(a), z))
    tv.append((x, y, z+s*2.3))
    for i in range(6): tf.append((b+i, b+(i+1)%6, b+6)); ti.append(k)
def free(x, y): return .02 < ground(x, y) < .55 and rd(x, y) > .06 and all(math.hypot(x-a, y-b) > .1 for a, b in houses) and all(math.hypot(x-a, y-b) > .07 for a, b in roads)
n = 0
while n < 2600:
    x, y = random.random()*W, random.random()*H; u, v_ = x/W, y/H
    d = .10 + .9*max(0, 1-math.hypot((u-.17)/.2, (v_-.2)/.28)) + .5*max(0, 1-math.hypot((u-.07)/.16, (v_-.5)/.4)) + .5*max(0, noise.noise(Vector((x*.8,y*.8,5))))
    if random.random() > d*.7: continue
    n += 1
    if free(x, y): tree(x, y, random.uniform(.03,.055), random.choice((0,0,1)))
mesh('Trees', tv, tf, [mat('Tree', (.055,.17,.05)), mat('Tree2', (.12,.26,.06))], ti)

# Boats
bv, bf, bi = [], [], []
for x, y in [(.965,.55),(.975,.25),(.93,.14),(.80,.045),(.97,.75),(.955,.40)]:
    X, Y = P(x, y); b = len(bv); a = random.random()*6; c, s = math.cos(a), math.sin(a)
    for p, q in ((-.07,-.025),(.05,-.03),(.11,0),(.05,.03),(-.07,.025)): bv.append((X+p*c-q*s, Y+p*s+q*c, .03))
    bf.append((b,b+1,b+2,b+3,b+4)); bi.append(0)
mesh('Boats', bv, bf, [mat('Boat', (.95,.95,.95))], bi)

# Light, camera, render
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); sun.data.energy = 3.6; sun.data.angle = .03; sun.data.color = (1,.94,.84)
sun.rotation_euler = (math.radians(52), 0, math.radians(-140)); scene.collection.objects.link(sun)
w = bpy.data.worlds.new('W'); scene.world = w; w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.62,.75,.95,1); bg.inputs[1].default_value = .55
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); cam.data.type = 'ORTHO'; cam.data.ortho_scale = W; cam.location = (W/2, H/2, 10); scene.collection.objects.link(cam); scene.camera = cam
scene.render.engine = 'CYCLES'; scene.cycles.samples = 24; scene.cycles.use_denoising = True; scene.cycles.device = 'CPU'; scene.render.threads_mode = 'FIXED'; scene.render.threads = max(2, (__import__('os').cpu_count() or 4) - 2)
scene.render.resolution_x, scene.render.resolution_y = int(2048*scale), int(1152*scale)
scene.view_settings.view_transform = 'Standard'
scene.render.image_settings.file_format = 'PNG'; scene.render.image_settings.color_mode = 'RGB'; scene.render.filepath = out
bpy.ops.render.render(write_still=True)
