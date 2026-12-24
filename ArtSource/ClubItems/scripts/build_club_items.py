"""Build ART-010 from the MODELS spec.

Run Blender -b -t 2 --python-exit-code 1 -P scripts/build_club_items.py.
Use -- --qa-only for an in-memory geometry check without writing the blend or FBXs.
Modelling coordinates below are (x, depth from the back, height), in metres.
"""
import math
import sys
import json
from pathlib import Path

import bpy
import bmesh
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT.parent / 'RoomFurniture/scripts'))
from build_furniture import Furniture, COLORS, export_furniture, mesh_children, qa_check, run_and_exit, transform

METAL, WOOD, RUBBER, WHITE = 'Metal', 'Wood', 'Rubber', 'White'
FABRIC, SCREEN, GLASS = 'LoungeFabric', 'Screen', 'Glass'
GYM, RED, BLUE = 'GymMat', 'Accent', 'Water'


def xyz(point):
    x, depth, height = point
    return Vector((x, -depth, height))


class Item(Furniture):
    def block(self, mat, x, d, z, w, length, h, bevel=0, mark=None):
        bm = self.bm(mat)
        start = len(bm.verts)
        bevel = min(bevel, min(w,length,h)*.40)
        self.box(mat, xyz((x, d, z)), (w, length, h), bevel=bevel)
        if mark:
            self.measure(mark, list(bm.verts)[start:])

    def cushion(self, mat, x, d, top, w, length, h, radius, mark=None):
        self.pad(mat, x, -d, top, w, length, h, radius, mark=mark)

    def bar(self, mat, a, end, r, segments=8, mark=None):
        bm = self.bm(mat)
        start = len(bm.verts)
        self.tube(mat, xyz(a), xyz(end), r, n=segments)
        if mark:
            self.measure(mark, list(bm.verts)[start:])

    def beam(self, mat, a, end, width, thickness, mark=None):
        bm = self.bm(mat)
        start = len(bm.verts)
        a, end = xyz(a), xyz(end)
        axis = end-a
        tr = Matrix.Translation((a+end)/2) @ axis.to_track_quat('Z','Y').to_matrix().to_4x4()
        self.box(mat, (0,0,0), (width,thickness,axis.length), tr)
        if mark:
            self.measure(mark, list(bm.verts)[start:])

    def measure(self, name, verts):
        low, high = [[round(fn(v.co[i] for v in verts), 5) for i in range(3)] for fn in (min,max)]
        self.landmarks[name] = dict(bounds_xyz=[low,high],
            centre_x_depth_top=[round((low[0]+high[0])/2,5), round(-(low[1]+high[1])/2,5), high[2]])

    def profile(self, mat, x, d, sections, segments=12):
        """Close a lathed shape from a sequence of (height, radius) rings."""
        rings = [[xyz((x+r*math.cos(2*math.pi*i/segments),
                       d-r*math.sin(2*math.pi*i/segments), z))
                  for i in range(segments)] for z,r in sections]
        self.loft(mat, rings)

    def loft(self, mat, rings):
        bm = self.bm(mat)
        rings = [[bm.verts.new(p) for p in ring] for ring in rings]
        bm.faces.new(rings[0][::-1])
        for low, high in zip(rings, rings[1:]):
            for i in range(len(low)):
                j = (i+1) % len(low)
                bm.faces.new([low[i],low[j],high[j],high[i]])
        bm.faces.new(rings[-1])
        return rings

    def coil(self, mat, x, d, z, radius):
        """Two turns of vending spiral with a triangular wire section."""
        rings = []
        steps = 12
        for i in range(steps+1):
            t = i/steps
            a = 4*math.pi*t
            rings.append([xyz((x+(radius+.004*math.cos(k))*math.sin(a),
                               d+.215*t+.004*math.sin(k),
                               z-(radius+.004*math.cos(k))*math.cos(a)))
                          for k in (0,2*math.pi/3,4*math.pi/3)])
        self.loft(mat, rings)

    def finish(self, origin=(0, 0, 0)):
        for bm in self.bms.values():
            bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        return super().finish(origin)


def vending(b, drinks):
    body, liner = (RED,RUBBER) if drinks else (RUBBER,METAL)
    # Full depth around the window, with a real recessed merchandise bay.
    b.block(body,0,.063,.925,.9,.126,1.85,.017)
    for x,w in [(-.409,.078),(.382,.132)]:
        b.block(body,x,.447,.922,w,.666,1.844,.010)
    b.block(body,-.041,.447,1.777,.734,.651,.125,.013)
    b.block(body,-.041,.449,.257,.734,.636,.501,.014)
    b.block(liner,-.067,.334,1.112,.627,.429,1.231,.008)
    # The frame surrounds a closed pane with an opaque recessed back behind it.
    b.block(liner,-.401,.764,1.111,.031,.057,1.229)
    b.block(liner,.285,.764,1.111,.084,.057,1.229)
    for z in (.508,1.71):
        b.block(liner,-.071,.761,z,.640,.063,.037)
    b.block(GLASS,-.071,.766,1.111,.640,.010,1.180)
    for row in range(4):
        z=.584+.282*row
        b.block(liner,-.07,.651,z-.015,.616,.247,.037,.005)
        if drinks:
            for i in range(5):
                x=-.315+.120*i
                if row in (0,2):
                    b.profile(WHITE if (i+row)%3==0 else RED,x,.688,[
                        (z,.033),(z+.120,.036),(z+.149,.016),(z+.179,.015),
                        (z+.184,.019),(z+.205,.019)],6)
                else:
                    b.profile(WHITE if i%2 else RED,x,.685,[
                        (z,.031),(z+.008,.036),(z+.100,.036),(z+.109,.030)],6)
        else:
            for i in range(3):
                x=-.279+.207*i
                b.coil(METAL,x,.526,z+.045,.045)
                mat = WHITE if (i+row)%3!=0 else RUBBER
                b.block(mat,x,.664,z+.059,.086,.033,.117,.008)
    trim = WHITE
    b.block(liner,.344,.781,1.269,.093,.027,.419,.011)
    b.block(trim,.344,.793,1.399,.064,.012,.048,.004)
    for col in range(3):
        for row in range(4):
            b.block(trim,.322+col*.022,.794,1.319-row*.029,.013,.012,.015)
    b.block(trim,.344,.791,1.126,.057,.010,.030,.004)
    b.block(liner,.344,.7955,1.126,.031,.009,.006)
    b.block(liner,-.049,.766,.283,.555,.050,.230,.025)
    b.block(body,-.049,.785,.293,.471,.016,.147,.006)
    b.block(trim,-.049,.794,.239,.23,.012,.012)
    b.landmarks['user_offset_from_front_m'] = .45


def sofa(b):
    for x in (-.852,.852):
        for d in (.129,.768):
            b.block(METAL,x,d,.063,.09,.11,.126,.008)
    b.cushion(FABRIC,0,.446,.350,1.94,.885,.234,.071)
    b.cushion(FABRIC,0,.103,.85,1.96,.206,.604,.064)
    for x in (-.938,.938):
        b.cushion(FABRIC,x,.488,.643,.124,.813,.402,.049)
    for i,x in enumerate((-.6,0,.6),1):
        b.cushion(FABRIC,x,.544,.45,.582,.712,.118,.053,mark=f'seat_{i}')
        tr=Matrix.Translation(xyz((x,.161,.617))) @ Matrix.Rotation(.15,4,'X')
        b.box(FABRIC,(0,0,0),(.572,.150,.428),tr,bevel=.043)


def wall_display(b, width, depth, height, centre, portrait=False):
    b.block(METAL,0,.010,centre,width*.45,.020,height*.5,.005)
    b.block(RUBBER,0,depth*.53,centre,width,depth*.70,height,.011)
    b.block(SCREEN,0,depth-.008,centre,width-.029,.016,height-.030,.004,mark='screen')
    if portrait:
        for i,w in enumerate((.343,.273,.365,.309,.218)):
            b.block(GYM,(-.405+w)/2,depth+.003,centre+.137-i*.117,w,.008,.052,.003)
        b.block(METAL,0,depth+.003,centre+.337,.427,.008,.109,.003)
    else:
        b.block(METAL,.542,depth-.002,centre-height/2+.011,.041,.009,.010,.002)


def computer(b):
    b.cushion(WOOD,0,.325,.74,1.2,.65,.043,.024,mark='desktop')
    for x in (-.558,.558):
        for d in (.062,.585):
            b.block(METAL,x,d,.351,.052,.054,.702,.004)
        b.block(METAL,x,.321,.258,.049,.561,.039)
    b.block(METAL,0,.09,.658,1.091,.033,.086)
    b.block(RUBBER,.421,.261,.251,.199,.371,.442,.014)
    b.block(METAL,.421,.447,.253,.170,.022,.411,.006)
    for z in (.228,.258,.288,.318):
        b.block(RUBBER,.42,.460,z,.100,.007,.010)
    b.block(SCREEN,.466,.460,.411,.021,.008,.017,.002)
    b.block(RUBBER,0,.151,.748,.267,.158,.023,.007)
    b.block(METAL,0,.118,.858,.043,.040,.224,.005)
    b.block(RUBBER,0,.150,1.005,.511,.050,.290,.010)
    b.block(SCREEN,0,.176,1.010,.476,.016,.249,.005)
    b.block(RUBBER,-.016,.428,.751,.366,.133,.034,.008)
    for row in range(4):
        for i in range(12):
            b.block(METAL,-.175+i*.029,.383+row*.026,.767,.021,.019,.008)
    b.cushion(RUBBER,.271,.451,.778,.078,.115,.040,.032)
    b.cushion(RUBBER,0,.95,.45,.448,.420,.071,.066,mark='chair_seat')
    b.bar(METAL,(0,.95,.080),(0,.95,.405),.037)
    for i in range(5):
        a=math.tau*i/5
        x,d=.213*math.sin(a),.95-.213*math.cos(a)
        b.bar(METAL,(x*.09,.95+(d-.95)*.09,.104),(x,d,.054),.019)
        b.block(RUBBER,x,d,.028,.040,.036,.056,.005)
    for x in (-.139,.139):
        b.bar(METAL,(x,1.094,.405),(x,1.162,.709),.019)
    b.block(RUBBER,0,1.167,.681,.438,.066,.302,.026)
    b.landmarks['chair_facing_blender_xyz']=[0,1,0]


def filing(b):
    b.block(METAL,0,.301,.66,.47,.602,1.32,.014)
    b.block(RUBBER,0,.597,.662,.432,.017,1.242,.003)
    for i in range(4):
        z=.193+i*.309
        b.block(WHITE,0,.608,z,.421,.017,.298,.006)
        for x in (-.055,.055):
            b.block(METAL,x,.619,z-.013,.012,.023,.023)
        b.block(METAL,0,.631,z-.013,.130,.016,.016,.003)
        b.block(METAL,0,.618,z+.078,.095,.010,.040,.003)
        b.block(WHITE,0,.624,z+.078,.074,.005,.020)


def pro_shop(b):
    b.block(WOOD,0,.032,.971,1.194,.064,1.658,.012)
    b.block(RED,0,.086,1.755,1.194,.062,.090,.009)
    b.cushion(WOOD,0,.25,.133,1.2,.50,.133,.029)
    for x in (-.573,.573):
        b.block(WOOD,x,.218,.818,.046,.320,1.402,.007)
    for z in (.395,.825,1.241):
        b.cushion(WOOD,0,.247,z,1.145,.44,.037,.014)
        b.block(RED,0,.467,z-.022,1.155,.017,.032,.004)
    # Packaged rubber and ball boxes on the lower shelves.
    for i,x in enumerate((-.39,-.15,.09,.33)):
        b.block(RUBBER,x,.254,.501,.187,.047,.220,.005)
        b.block(RED if i%2==0 else WHITE,x,.279,.505,.127,.013,.141,.003)
    for x in (-.390,-.178,.034,.246,.432):
        b.block(WHITE,x,.272,.864,.157,.239,.088,.008)
        b.block(RED,x,.394,.863,.095,.013,.036,.003)
    # Three upright blades, each braced by a wood display block.
    b.block(WOOD,-.269,.220,1.272,.510,.198,.072,.008)
    for i,x in enumerate((-.445,-.268,-.091)):
        b.block(WOOD,x,.238,1.348,.033,.027,.093,.004)
        b.bar(WOOD,(x,.220,1.469),(x,.249,1.469),.075,14)
        b.bar(RUBBER if i%2 else RED,(x,.243,1.469),(x,.257,1.469),.071,14)

    # A sewn-shirt silhouette hanging from a low-profile hook on the back panel.
    x,z=.277,1.520
    outline=[(-.054,.129),(-.116,.115),(-.190,.061),(-.151,-.002),(-.109,.021),
             (-.109,-.143),(.109,-.143),(.109,.021),(.151,-.002),(.190,.061),
             (.116,.115),(.054,.129),(.026,.108),(-.026,.108)]
    b.loft(RED,[[xyz((x+px,d,z+pz)) for px,pz in outline] for d in (.282,.314)])
    b.bar(RUBBER,(x,.060,1.640),(x,.293,1.674),.010)
    b.bar(RUBBER,(x,.293,1.667),(x,.293,1.624),.008)
    for sign in (-1,1):
        b.bar(RUBBER,(x,.293,1.632+sign*.004),(x+sign*.118,.293,1.608),.010)


def treadmill(b):
    for d,length in ((.119,.238),(1.634,.170)):
        b.cushion(RUBBER,0,d,.082,.728,length,.082,.026)
    b.cushion(METAL,0,.864,.216,.773,1.627,.155,.066)
    belt = b.part('Treadmill_Belt', (0,-.857,.26))
    belt.cushion(RUBBER,0,.857,.26,.515,1.514,.061,.027,mark='running_belt')
    bm = belt.bm(RUBBER)
    bm.normal_update()
    uv = bm.loops.layers.uv.verify()
    for face in bm.faces:
        if face.normal.z <= .1:
            continue
        # V increases toward the console. The running deck has one continuous
        # projection across its top and upper bevel. Sidewalls keep stock UVs.
        for loop in face.loops:
            x, y, _ = loop.vert.co
            loop[uv].uv = (x/.515+.5, (-y-.1)/1.514)
        belt.explicit[face] = True
    for x in (-.324,.324):
        b.cushion(GYM,x,.862,.267,.123,1.506,.064,.023)
    b.cushion(METAL,0,1.687,.330,.762,.226,.195,.054)
    for side,x in enumerate((-.342,.342),1):
        b.beam(METAL,(x,1.663,.245),(x,1.520,1.211),.081,.075,mark=f'upright_{side}')
        b.bar(RUBBER,(x,1.540,1.134),(x,1.425,1.142),.031)
        b.bar(RUBBER,(x,1.427,1.142),(x,1.122,1.071),.031)
    # Incline the console towards the runner and leave the belt clear at the rear.
    tr=Matrix.Translation(xyz((0,1.574,1.308))) @ Matrix.Rotation(.43,4,'X')
    b.pad(RUBBER,0,0,.075,.800,.343,.174,.057,tr,mark='console')
    b.pad(SCREEN,0,.015,.083,.349,.203,.016,.026,tr)
    for x in (-.258,.258):
        b.pad(GYM,x,.022,.079,.088,.114,.008,.018,tr)
    b.landmarks['stance_x_depth_height'] = [0,.9,.26]
    b.landmarks['stance_facing_blender_xyz']=[0,-1,0]


def rower(b):
    for x,w in [(-1.032,.136),(.991,.157)]:
        b.cushion(RUBBER,x,.275,.066,w,.55,.066,.030)
        b.block(METAL,x,.275,.113,.09,.441,.112,.010)
    b.beam(METAL,(-1.032,.275,.135),(-.934,.275,.332),.057,.069)
    b.cushion(METAL,-.329,.275,.360,1.360,.083,.070,.022)
    b.cushion(RUBBER,-.373,.275,.365,1.273,.055,.014,.017)
    seat = b.part('Rower_Seat', (-.45,-.275,.412))
    seat.block(METAL,-.45,.275,.372,.177,.116,.061,.009)
    seat.cushion(FABRIC,-.45,.275,.439,.269,.306,.054,.053,mark='sliding_seat')
    b.beam(METAL,(.276,.275,.314),(.933,.275,.211),.117,.115)
    b.beam(METAL,(.999,.275,.124),(.849,.275,.339),.062,.062)
    b.bar(RUBBER,(.837,.164,.312),(.837,.386,.312),.263,28,mark='flywheel')
    for d,sign in ((.161,-1),(.389,1)):
        b.bar(METAL,(.837,d-sign*.006,.312),(.837,d+sign*.023,.312),.213,24)
        b.bar(RUBBER,(.837,d+sign*.016,.312),(.837,d+sign*.029,.312),.161,24)
        for k in range(8):
            a=math.tau*k/8
            x,z=.837+.183*math.cos(a),.312+.183*math.sin(a)
            b.block(RUBBER,x,d+sign*.025,z,.014,.009,.014)
    b.bar(METAL,(.46,.141,.277),(.46,.409,.277),.020)
    for side,d in enumerate((.141,.409),1):
        tr=Matrix.Translation(xyz((.495,d,.300))) @ Matrix.Rotation(-.73,4,'Y')
        b.pad(RUBBER,0,0,.018,.235,.109,.036,.024,tr,mark=f'footplate_{side}')
        b.box(FABRIC,(.013,0,.020),(.045,.109,.009),tr)
    b.bar(METAL,(.678,.275,.471),(.505,.275,.541),.014)
    b.block(RUBBER,.480,.275,.561,.084,.144,.078,.013)
    b.block(SCREEN,.478,.275,.599,.057,.105,.009,.003)
    b.bar(METAL,(.698,.275,.493),(.675,.275,.482),.028)
    handle = b.part('Rower_Handle', (.676,-.275,.484))
    handle.bar(FABRIC,(.676,.108,.484),(.676,.442,.484),.020)
    b.landmarks['seat_facing_blender_xyz']=[1,0,0]
    b.landmarks['rail_axis_blender_xyz']=[1,0,0]


def dumbbells(b):
    for x in (-.614,.614):
        b.cushion(RUBBER,x,.25,.045,.072,.50,.045,.021)
        b.beam(METAL,(x,.398,.028),(x,.182,.867),.045,.055)
        b.beam(METAL,(x,.102,.030),(x,.171,.862),.039,.044)
    for row,(d,z) in enumerate(((.309,.364),(.211,.793))):
        b.block(METAL,0,d,z,1.261,.177,.052,.009)
        for delta in (-.080,.082):
            b.block(METAL,0,d+delta,z+.027,1.213,.022,.025)
        for pair in range(5):
            r=(.029+pair*.003) if row else (.035+pair*.003)
            for x in (-.543+pair*.218,-.451+pair*.218):
                # Heads sit across the sloped-rack lip and frame the steel grip.
                for head_d in (d-.058,d+.056):
                    b.bar(RUBBER,(x,head_d-.024,z+.021+r),(x,head_d+.024,z+.021+r),r,6)
                b.bar(METAL,(x,d-.042,z+.021+r),(x,d+.039,z+.021+r),.011,8)
    b.landmarks['standing_clearance_m']=.40


def cooler(b):
    b.block(METAL,0,.166,.027,.308,.310,.054,.011)
    b.block(WHITE,0,.164,.442,.330,.328,.790,.017)
    b.block(WHITE,0,.079,.937,.311,.151,.208,.012)
    for x in (-.135,.135):
        b.block(WHITE,x,.226,.930,.059,.161,.193,.011)
    b.block(WHITE,0,.163,1.0425,.328,.326,.065,.012)
    b.block(METAL,0,.246,.835,.203,.168,.027,.007)
    for d in (.198,.222,.246,.270,.294):
        b.block(RUBBER,0,d,.849,.148,.009,.009)
    b.bar(METAL,(0,.151,.970),(0,.224,.970),.022)
    b.bar(METAL,(0,.222,.982),(0,.222,.934),.017)
    b.block(BLUE,0,.221,.987,.051,.035,.021,.005)
    b.profile(METAL,0,.149,[(1.064,.079),(1.095,.071)],12)
    b.profile(BLUE,0,.149,[(1.087,.041),(1.131,.041),(1.151,.063),
        (1.189,.131),(1.220,.146),(1.251,.146),(1.258,.137),(1.268,.146),
        (1.358,.146),(1.382,.135),(1.4,.109)],12)


def scoreboard(b):
    for x in (-.596,.596):
        b.cushion(RUBBER,x,.225,.070,.236,.450,.070,.030)
        b.block(METAL,x,.171,.734,.081,.090,1.376,.006)
        b.beam(METAL,(x,.341,.051),(x,.186,.344),.046,.048)
    b.block(METAL,0,.175,1.269,1.144,.051,.055,.006)
    b.block(RUBBER,0,.181,1.750,1.6,.147,.800,.023)
    b.block(SCREEN,0,.255,1.750,1.519,.024,.715,.010)
    b.block(METAL,0,.190,2.165,1.563,.143,.070,.012)
    for i,x in enumerate((-.396,.396)):
        b.block(METAL,x,.268,1.751,.636,.011,.451,.010)
        b.block(SCREEN,x,.275,1.752,.594,.011,.409,.008)
        b.block(RED,x,.276,2.034,.477,.026,.041,.005)
        for col in range(5):
            b.block(RED,x+(col-2)*.072,.281,1.757,.048,.011,.047+(.016*col if i else 0),.004)


def umpire(b):
    for x in (-.314,.314):
        for d in (.050,.837):
            b.cushion(RUBBER,x,d,.048,.072,.100,.048,.014)
    for sign in (-1,1):
        b.beam(METAL,(sign*.314,.050,.029),(sign*.251,.172,1.579),.038,.036)
        b.beam(METAL,(sign*.314,.837,.029),(sign*.251,.440,1.097),.038,.036)
        b.beam(METAL,(sign*.281,.111,.366),(sign*.278,.709,.366),.029,.028)
        b.beam(METAL,(sign*.257,.148,.984),(sign*.258,.488,.984),.041,.039)
        b.beam(METAL,(sign*.241,.425,1.019),(sign*.241,.541,1.300),.031,.030)
        b.beam(METAL,(sign*.241,.540,1.277),(sign*.241,.733,1.277),.032,.027)
    for z,d in ((.346,.720),(.699,.588)):
        b.block(METAL,0,d,z,.602-(z-.346)*.15,.059,.038,.004)
        b.block(RUBBER,0,d+.018,z+.025,.493,.100,.025,.004)
    b.block(METAL,0,.274,1.039,.514,.290,.062,.008)
    b.cushion(WOOD,0,.292,1.10,.556,.393,.051,.023,mark='seat')
    b.block(WOOD,0,.172,1.516,.542,.061,.368,.022)
    b.block(WOOD,0,.655,1.314,.609,.252,.055,.009)
    b.block(METAL,0,.767,1.341,.594,.018,.024,.003)


# STAFF-003 / ART-024: the staff chair, two office tables with their equipment, and the newspaper staff read.
def office_chair(b, d):
    """Swivel chair facing the back (the table) with its seat centre at depth d, seat top 0.45 m."""
    b.cushion(RUBBER,0,d,.45,.448,.420,.071,.066,mark='chair_seat')
    b.bar(METAL,(0,d,.080),(0,d,.405),.037)
    for i in range(5):
        a=math.tau*i/5
        x,dd=.213*math.sin(a),d-.213*math.cos(a)
        b.bar(METAL,(x*.09,d+(dd-d)*.09,.104),(x,dd,.054),.019)
        b.block(RUBBER,x,dd,.028,.040,.036,.056,.005)
    for x in (-.139,.139):
        b.bar(METAL,(x,d+.144,.405),(x,d+.212,.709),.019)
    b.block(RUBBER,0,d+.217,.681,.438,.066,.302,.026)
    b.landmarks['chair_facing_blender_xyz']=[0,1,0]


def staff_chair(b):
    # Four steel legs, a padded seat and back: the backrest is at the back (depth 0), the sitter faces the front.
    for x in (-.19,.19):
        for d in (.06,.44):
            b.bar(METAL,(x,d,0),(x,d,.405),.013)
        b.bar(METAL,(x*.9,.03,.40),(x*.9,.012,.86),.012) # inside the backrest's width, clear of its rounded sides
    for d in (.06,.44):
        b.bar(METAL,(-.19,d,.12),(.19,d,.12),.009)
    b.block(METAL,0,.25,.385,.40,.40,.018,.004)
    b.cushion(FABRIC,0,.265,.465,.44,.42,.055,.03,mark='seat')
    b.cushion(FABRIC,0,.032,.84,.42,.045,.30,.018)


def table_frame(b):
    b.cushion(WOOD,0,.35,.75,1.4,.7,.04,.022,mark='desktop')
    for x in (-.66,.66):
        for d in (.05,.65):
            b.block(METAL,x,d,.355,.05,.05,.71,.004)
        b.block(METAL,x,.35,.08,.045,.62,.035)
    b.block(METAL,0,.07,.62,1.27,.025,.18)


def office_table_screen(b):
    table_frame(b)
    # Monitor on a stand, keyboard with keys, mouse.
    b.block(RUBBER,-.12,.16,.757,.24,.16,.014,.006)
    b.block(METAL,-.12,.13,.86,.045,.035,.21,.005)
    b.block(RUBBER,-.12,.155,1.01,.56,.05,.33,.010)
    b.block(SCREEN,-.12,.181,1.012,.525,.010,.292,.004,mark='screen')
    b.block(RUBBER,-.12,.46,.762,.40,.14,.024,.007)
    for row in range(4):
        for i in range(13):
            b.block(METAL,-.297+i*.0295,.414+row*.028,.776,.022,.020,.008)
    b.cushion(RUBBER,.17,.47,.784,.06,.10,.034,.028)
    # Folder stand with three coloured folders, a pen cup.
    b.block(METAL,.47,.2,.758,.30,.24,.016,.004)
    for x in (.33,.61):
        b.block(METAL,x,.2,.86,.012,.24,.20,.003)
    for i,mat in enumerate((RED,BLUE,RED)):
        b.block(mat,.40+i*.07,.2,.905,.05,.23,.30,.006)
    b.profile(METAL,.47,.47,[(.75,.035),(.85,.038),(.86,.026),(.87,.012)],10)


def office_table_paper(b):
    table_frame(b)
    # Open notebook (cover and two page blocks), a pen.
    b.block(RUBBER,-.18,.45,.756,.44,.30,.010,.003)
    for x in (-.285,-.075):
        b.block(WHITE,x,.45,.766,.198,.28,.012,.002)
    b.bar(BLUE,(-.03,.40,.776),(.04,.52,.776),.005,6)
    # A stack of files, two lever-arch folders standing, a paper tray, a desk lamp.
    for i in range(5):
        b.block(WHITE if i%2 else METAL,.18,.32,.757+i*.016,.24,.31,.014,.002)
    for i,mat in enumerate((RED,BLUE)):
        b.block(mat,.40+i*.085,.14,.905,.075,.26,.31,.008)
        b.block(WHITE,.40+i*.085,.008,.96,.032,.004,.12,.001)
    b.block(RUBBER,-.45,.17,.775,.30,.24,.05,.006)
    b.block(WHITE,-.45,.17,.785,.24,.2,.02,.001)
    b.profile(METAL,.58,.48,[(.75,.065),(.77,.065),(.77,.016),(.79,.014)],10)
    b.bar(METAL,(.58,.48,.79),(.53,.44,1.07),.011)
    b.bar(METAL,(.53,.44,1.07),(.42,.45,1.14),.011)
    b.profile(RUBBER,.40,.45,[(1.04,.075),(1.10,.06),(1.15,.03),(1.16,.012)],12)


def newspaper(b):
    # A broadsheet held open: two pages meeting at the spine (depth 0), opening towards the reader (+depth).
    for side in (-1,1):
        # Each page turns about the spine (x 0, depth 0), so the two meet there.
        tr=Matrix.Translation(xyz((0,.002,0))) @ Matrix.Rotation(side*-.28,4,'Z') @ Matrix.Translation(xyz((side*.143,0,.20)))
        b.box(WHITE,(0,0,0),(.29,.004,.40),tr)
        for k,(w,h,z) in enumerate(((.24,.03,.15),(.11,.10,.03),(.24,.012,-.06),(.24,.012,-.10),(.24,.012,-.14))):
            x0=-.01 if k==1 else 0
            b.box(RUBBER,(x0,.0027,z),(w,.0012,h),tr)


# STAFF-004: a staff kitchen (fridge, sink, hob over an oven, coffee machine, kettle, wall cupboards, microwave)
# and a staff table with 4 chairs laid out exactly like the café table (seats 0.45 m, 0.6 m from the table centre).
def staff_kitchen(b):
    # Base run: x -1.2…0.6 (worktop 0.90 m), the fridge column x 0.6…1.2.
    b.block(RUBBER,-.3,.32,.05,1.78,.56,.10)
    b.block(WHITE,-.3,.31,.48,1.80,.58,.76)
    for x in (-.975,-.525):
        b.block(WOOD,x,.606,.48,.43,.012,.70)
        b.block(METAL,x+.17,.616,.79,.10,.008,.016)
    b.block(METAL,-.05,.607,.48,.52,.014,.68)
    b.block(SCREEN,-.05,.617,.50,.42,.006,.30)
    b.block(METAL,-.05,.622,.78,.40,.012,.018)
    b.block(WOOD,.40,.606,.48,.37,.012,.70)
    b.block(METAL,.27,.616,.79,.08,.008,.016)
    b.block(WOOD,-.3,.31,.88,1.80,.62,.04,mark='worktop')
    # Sink with its rim, a dark basin and a tap.
    b.block(METAL,-.95,.30,.905,.46,.40,.01)
    b.block(RUBBER,-.95,.30,.9115,.34,.30,.003)
    for dx,dd,w,l in ((0,-.175,.46,.05),(0,.175,.46,.05),(-.205,0,.05,.30),(.205,0,.05,.30)):
        b.block(METAL,-.95+dx,.30+dd,.92,w,l,.02)
    b.bar(METAL,(-.95,.07,.90),(-.95,.07,1.16),.014)
    b.bar(METAL,(-.95,.07,1.16),(-.95,.24,1.13),.012)
    # Coffee machine with its spout, drip tray and a cup.
    b.block(RUBBER,-.50,.22,1.08,.24,.32,.36)
    b.block(METAL,-.50,.40,1.14,.05,.04,.05)
    b.block(METAL,-.50,.41,.915,.18,.06,.03)
    b.profile(WHITE,-.50,.41,[(.93,.026),(1.0,.036),(1.0,.030),(.94,.022)],10)
    # Two-ring hob over the oven, a kettle.
    b.block(RUBBER,-.05,.32,.905,.56,.50,.01)
    for x in (-.19,.09):
        b.profile(METAL,x,.32,[(.91,.085),(.918,.085),(.918,.065),(.912,.05)],12)
    b.profile(RED,.42,.30,[(.90,.07),(1.04,.078),(1.09,.06),(1.12,.03),(1.13,.012)],12)
    # Tiled splashback, wall cupboards, the microwave under them.
    b.block(WHITE,-.3,.01,1.175,1.80,.02,.55)
    b.block(WHITE,-.3,.18,1.775,1.80,.36,.65)
    for x in (-.975,-.525,-.075,.375):
        b.block(WOOD,x,.366,1.775,.43,.012,.60)
        b.block(METAL,x+(.17 if x<0 else -.17),.376,1.55,.016,.008,.10)
    b.block(WHITE,-.62,.19,1.30,.46,.34,.30)
    b.block(SCREEN,-.66,.361,1.30,.30,.006,.20)
    b.block(RUBBER,-.44,.361,1.30,.08,.006,.24)
    # Fridge column with a cupboard on top.
    b.block(WHITE,.90,.31,.925,.60,.62,1.85)
    b.block(RUBBER,.90,.622,1.20,.58,.006,.012)
    b.bar(METAL,(.66,.64,1.32),(.66,.64,1.70),.012)
    b.bar(METAL,(.66,.64,.60),(.66,.64,1.05),.012)
    for z in (1.40,1.62):
        b.bar(METAL,(.66,.62,z),(.66,.64,z),.008)
    for z in (.70,.95):
        b.bar(METAL,(.66,.62,z),(.66,.64,z),.008)
    b.block(WHITE,.90,.18,1.975,.60,.36,.25)
    b.block(WOOD,.90,.366,1.975,.56,.012,.21)
    b.landmarks['tidy_root_x_depth']=[-.05,.81]


def dining_chair(b, x, y, angle, idx):
    tr = transform(x, y, angle)
    # Seat 0.26 m deep in front of the back (local +y, away from the table), back edge at local y 0.12.
    b.pad(FABRIC,0,-.0125,.45,.38,.255,.05,.04,tr,'chair_'+str(idx))
    for sx in (-1,1):
        for sy in (-1,1):
            b.tube(METAL,tr@Vector((sx*.16,sy*.10-.01,0)),tr@Vector((sx*.16,sy*.10-.01,.42)),.012,n=8)
        b.tube(METAL,tr@Vector((sx*.16,.105,.43)),tr@Vector((sx*.16,.105,.82)),.011,n=8)
    b.box(WOOD,(0,.105,.72),(.38,.03,.24),tr,bevel=.01)


def staff_table(b):
    b.pad(WOOD,0,-.72,.75,.80,.80,.04,.03,mark='tabletop')
    for sx in (-1,1):
        for sy in (-1,1):
            b.box(METAL,(sx*.35,-.72+sy*.35,.355),(.04,.04,.71))
    for idx,(x,y,angle) in enumerate([(0,-.12,0),(0,-1.32,math.pi),(-.6,-.72,math.pi/2),(.6,-.72,-math.pi/2)],1):
        dining_chair(b,x,y,angle,idx)


MODELS = {
    'VendingDrinks': (lambda b: vending(b, True),(.90,.80,1.85)),
    'VendingSnacks': (lambda b: vending(b, False),(.90,.80,1.85)),
    'LoungeSofa': (sofa,(2,.90,.85)),
    'WallTv': (lambda b: wall_display(b,1.25,.07,.72,1.75),(1.25,.07,.72)),
    'ComputerDesk': (computer,(1.2,1.2,1.15)),
    'InfoScreen': (lambda b: wall_display(b,.62,.06,1.06,1.55,True),(.62,.06,1.06)),
    'FilingCabinet': (filing,(.47,.62,1.32)),
    'ProShopRack': (pro_shop,(1.2,.50,1.8)),
    'Treadmill': (treadmill,(.8,1.8,1.45)),
    'Rower': (rower,(2.2,.55,.60)),
    'DumbbellRack': (dumbbells,(1.3,.50,.90)),
    'WaterCooler': (cooler,(.33,.33,1.4)),
    'Scoreboard': (scoreboard,(1.6,.45,2.2)),
    'UmpireChair': (umpire,(.70,.90,1.7)),
    'StaffChair': (staff_chair,(.44,.48,.86)),
    'OfficeTableScreen': (lambda b: (office_table_screen(b), office_chair(b,1.0)),(1.4,1.25,1.18)),
    'OfficeTablePaper': (lambda b: (office_table_paper(b), office_chair(b,1.0)),(1.4,1.25,1.16)),
    'Newspaper': (newspaper,(.56,.10,.40)),
    'StaffKitchen': (staff_kitchen,(2.4,.65,2.1)),
    'StaffTable': (staff_table,(1.44,1.44,.84)),
}
# STAFF-003: office tables carry coloured folders (6 materials).
MANY_MATERIALS = {'OfficeTableScreen','OfficeTablePaper','StaffKitchen'}
WALLS = {'WallTv','InfoScreen'}
SMALL = WALLS | {'FilingCabinet','WaterCooler','StaffChair','Newspaper'}


def materials():
    palette = dict(COLORS, GymMat=(.038,.169,.181,1),
                   Accent=(.72,.16,.13,1), Water=(.21,.52,.78,1))
    for name in (METAL,WOOD,RUBBER,WHITE,FABRIC,SCREEN,GLASS,GYM,RED,BLUE):
        colour=palette[name]
        mat=bpy.data.materials.new(name)
        mat.diffuse_color=colour
        mat.use_nodes=True
        bs=mat.node_tree.nodes.get('Principled BSDF')
        bs.inputs['Base Color'].default_value=colour
        bs.inputs['Metallic'].default_value=.8 if name==METAL else 0
        bs.inputs['Roughness'].default_value={METAL:.27,GLASS:.22,SCREEN:.47,BLUE:.35}.get(name,.65)
        if name==GLASS:
            # Thin closed pane. Two surfaces share the opacity.
            bs.inputs['Alpha'].default_value=.085


def landmarks(b, lo):
    data=b.landmarks
    depth=-lo[1]
    if 'user_offset_from_front_m' in data:
        data['user_position_x_depth_height']=[0,round(depth+data['user_offset_from_front_m'],5),0]
    if 'standing_clearance_m' in data:
        data['standing_position_x_depth_height']=[0,round(depth+data['standing_clearance_m'],5),0]
    if 'screen' in data:
        lower,upper=data['screen']['bounds_xyz']
        data['screen']['centre_height_m']=round((lower[2]+upper[2])/2,5)
    return data


def close(actual, expected):
    return abs(actual-expected)<.001


def positions_ok(name, data):
    if name.startswith('Vending'):
        return close(data['user_offset_from_front_m'],.45)
    if name=='LoungeSofa':
        return all(close(data[f'seat_{i}']['centre_x_depth_top'][0],x) and
                   close(data[f'seat_{i}']['centre_x_depth_top'][2],.45)
                   for i,x in enumerate((-.6,0,.6),1))
    if name in WALLS:
        return close(data['screen']['centre_height_m'],1.75 if name=='WallTv' else 1.55)
    if name=='ComputerDesk':
        _,d,z=data['chair_seat']['centre_x_depth_top']
        return close(d,.95) and close(z,.45)
    if name=='Treadmill':
        lo,hi=data['running_belt']['bounds_xyz']
        front_parts = ('console','upright_1','upright_2')
        return (lo[1]<-.9<hi[1] and close(hi[2],.26) and
                all(1.55 <= data[key]['centre_x_depth_top'][1] <= 1.70 for key in front_parts))
    if name=='Rower':
        x,_,z=data['sliding_seat']['centre_x_depth_top']
        return (close(x,-.45) and .42<=z<=.45 and
                data['flywheel']['centre_x_depth_top'][0]>.75 and
                all(abs(data[f'footplate_{i}']['centre_x_depth_top'][0]-.5)<.05 for i in (1,2)))
    if name in MANY_MATERIALS and 'chair_seat' in data:
        _,d,z=data['chair_seat']['centre_x_depth_top']
        return close(d,1.0) and close(z,.45) and close(data['desktop']['centre_x_depth_top'][2],.75)
    if name=='StaffKitchen':
        return close(data['worktop']['centre_x_depth_top'][2],.90)
    if name=='StaffTable':
        _,d,z=data['tabletop']['centre_x_depth_top']
        return close(d,.72) and close(z,.75) and all(close(data[f'chair_{i}']['centre_x_depth_top'][2],.45) for i in range(1,5))
    if name=='StaffChair':
        return abs(data['seat']['centre_x_depth_top'][2]-.465)<.001
    if name=='DumbbellRack':
        return data['standing_position_x_depth_height'][1]>.5
    return True


def main():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj,do_unlink=True)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    materials()
    bpy.context.scene.unit_settings.system='METRIC'
    qa_only='--qa-only' in sys.argv
    for folder in ('review','export'):
        (ROOT/folder).mkdir(exist_ok=True)
    report={}
    only=None
    if '--only' in sys.argv:
        only=set(sys.argv[sys.argv.index('--only')+1].split(','))
    for i,(name,(make,goal)) in enumerate(MODELS.items()):
        if only is not None and name not in only:
            continue
        builder=Item(name)
        make(builder)
        root=builder.finish()
        parts=mesh_children(root)
        # ART-007's projected UVs are retained. The materials use flat colours.
        result=qa_check.run(objects=[o.name for o in parts],profile='game')
        bpy.context.view_layer.update()
        points=[o.matrix_world @ v.co for o in parts for v in o.data.vertices]
        lo,hi=[[round(fn(p[k] for p in points),5) for k in range(3)] for fn in (min,max)]
        dims=[round(h-l,5) for l,h in zip(lo,hi)]
        tris=sum(len(o.data.polygons) for o in parts)
        landmark_data=landmarks(builder,lo)
        budget=800 if name in SMALL else 2500
        material_names=sorted({o.data.materials[0].name for o in parts})
        limits_ok=(all(abs(d-g)<=.05001 for d,g in zip(dims,goal)) and
                   abs(hi[1])<.001 and abs(lo[0]+hi[0])<.001 and lo[2]>=0 and
                   (name in WALLS or close(lo[2],0)) and tris<=budget and len(material_names)<=(6 if name in MANY_MATERIALS else 4))
        boundary=sum(o['boundary_edges'] for o in result['objects'].values())
        nonmanifold=sum(o['nonmanifold_edges'] for o in result['objects'].values())
        report[name]=dict(dimensions_m=dims,target_dimensions_m=goal,bounds_xyz=[lo,hi],
            triangles=tris,triangle_budget=budget,materials=material_names,
            root=name,children=[o.name for o in parts],landmarks_m=landmark_data,
            within_limits=limits_ok,positions_pass=positions_ok(name,landmark_data),
            qa_pass=result['pass'],errors=result['errors'],warnings=result['warnings'],
            boundary_edges=boundary,nonmanifold_edges=nonmanifold)
        print('CHECK',name,dims,tris,len(parts),limits_ok,result['errors'],result['warnings'],flush=True)
        if not qa_only:
            path=ROOT/'export'/f'{name}.fbx'
            assert export_furniture(root,path)['ok']
            report[name]['fbx_bytes']=path.stat().st_size
        root.location=((i%5-2)*2.65,(1-i//5)*2.65,0)

    total=sum(item['triangles'] for item in report.values())
    passed=total<=22000 and all(r['within_limits'] and r['positions_pass'] and r['qa_pass']
               and not r['boundary_edges'] and not r['nonmanifold_edges'] for r in report.values())
    print('TOTAL',total,'PASS',passed,flush=True)
    if not qa_only and only is not None:
        tag=sys.argv[sys.argv.index('--tag')+1] if '--tag' in sys.argv else 'staff003'
        (ROOT/f'review/qa_{tag}.json').write_text(json.dumps(dict(total_triangles=total,pass_all=passed,models=report),indent=2)+'\n')
        bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/('review/StaffItems.blend' if tag=='staff003' else f'review/StaffItems_{tag}.blend')))
    elif not qa_only:
        (ROOT/'review/qa.json').write_text(json.dumps(dict(total_triangles=total,pass_all=passed,profile='game',
            uv_check=True,texture_count=0,models=report),indent=2)+'\n')
        bpy.ops.object.select_all(action='DESELECT')
        for screen in bpy.data.screens:
            for space in (area.spaces.active for area in screen.areas if area.type=='VIEW_3D'):
                space.shading.color_type='MATERIAL'
                if space.region_3d:
                    space.region_3d.view_location=(0,0,.7)
                    space.region_3d.view_distance=15
                    space.region_3d.view_rotation=Vector((.35,-1,.7)).to_track_quat('Z','Y')
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'ClubItems.blend'))
    assert passed


if __name__=='__main__':
    run_and_exit(main)
