"""SHOP-001 part C: the 12 new shop items.

Run: blender -b -t 2 --python-exit-code 1 -P ArtSource/ShopItems/scripts/build_shop_items.py [-- --render]
Coordinates are (x, depth from the back, height) in metres, front = +depth. The three court items (TableOld, LedBoard,
CourtCamera) are built round depth 0 because they stand centred on their footprint or their add-on place.
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT.parent / 'CrownBay/scripts'))
from build_crown_bay import (Crown, xyz, COLORS, export_furniture, mesh_children, qa_check, run_and_exit, materials,
                             GOLD, WHITE, TOP, NET, GLASS, METAL, WOOD, DARK, WATER, LED, MARBLE, VELVET, BALL, SCREEN)

RED, FABRIC, GYM, BARRIER = 'Accent', 'LoungeFabric', 'GymMat', 'Barrier'
COLORS.setdefault(BARRIER, (.02, .03, .10, 1))
COLORS.setdefault('Seat', (.03, .12, .45, 1))
SEAT, FRESH = 'Seat', 'Fresh'
COLORS.setdefault(FRESH, (.08, .22, .05, 1))


class Shop(Crown):
    def disc(self, mat, x, d, z, r, t, n=14):
        """A round plate that faces the front: centre, radius, thickness."""
        self.loft(mat, [[xyz((x + r*math.cos(2*math.pi*k/n), e, z + r*math.sin(2*math.pi*k/n))) for k in range(n)]
                        for e in (d + t/2, d - t/2)])

    def bat(self, x, d, z, face, r=.078):
        """A racket seen from the front, handle down; z = the blade's centre."""
        self.disc(WOOD, x, d, z, r + .003, .008, 14)
        self.disc(face, x, d + .006, z, r, .006, 14)
        self.block(WOOD, x, d + .002, z - r - .045, .026, .022, .10, .004)

    def cup(self, x, d, z, s):
        self.profile(GOLD, x, d, [(z, .05*s), (z + .02*s, .05*s), (z + .035*s, .015*s), (z + .10*s, .013*s), (z + .13*s, .045*s),
                                  (z + .24*s, .065*s), (z + .25*s, .055*s)], 10)

    def digit(self, mat, x, d, z, w, h, on, t=.028):
        """Seven segments: a top, b/c right, d bottom, e/f left, g middle."""
        q = h/4
        seg = dict(a=(0, h/2, w, t), d=(0, -h/2, w, t), g=(0, 0, w, t), b=(w/2, q, t, h/2), c=(w/2, -q, t, h/2), e=(-w/2, -q, t, h/2), f=(-w/2, q, t, h/2))
        for s in on:
            sx, sz, sw, sh = seg[s]
            self.block(mat, x + sx, d, z + sz, sw - (.034 if sw > sh else 0), .012, sh - (.034 if sh > sw else 0))


def table_old(b):
    # A tired club table: faded top, wooden frame and crossed wooden legs, a strip of tape over a repair.
    b.table(0, 0, .76, 2.74, 1.525, .025, .02, .1525, centre=.010)
    for s in (-1, 1):
        b.block(WOOD, 0, s*.66, .705, 2.44, .03, .065, .004)
        b.block(WOOD, s*1.24, 0, .705, .03, 1.28, .065, .004)
        for t in (-1, 1):
            b.beam(WOOD, (s*1.12, t*.60, 0), (s*.94, t*.60, .672), .06, .045)
        b.block(WOOD, s*1.075, 0, .17, .035, 1.15, .06, .004)
        b.block(METAL, 0, s*.785, .80, .03, .045, .19, .004)
        b.block(METAL, 0, s*.755, .715, .05, .07, .035, .004)
    b.block(METAL, .72, .30, .7625, .20, .06, .004)
    b.block(DARK, -.98, -.42, .7625, .07, .16, .004)


def rental_rack(b):
    w, dep = 1.4, .5
    for s in (-1, 1):
        b.block(WOOD, s*(w/2 - .02), dep/2, .72, .04, dep, 1.44, .006)
    b.block(WOOD, 0, .03, .72, w - .07, .03, 1.40)
    for i, z in enumerate((.10, .50, .90)):
        b.block(WOOD, 0, .27, z, w - .07, .42, .03, .003)
        b.block(METAL, 0, .47, z + .05, w - .07, .012, .05)
        for k in range(6):
            b.bat(-.52 + k*.208, .30, z + .235, RED if (i + k) % 2 else DARK)
    b.block(BALL, 0, .25, 1.53, w, .46, .16, .02)
    b.block(WHITE, 0, .485, 1.53, .90, .012, .035)
    b.disc(WHITE, -.58, .487, 1.53, .045, .014)
    b.block(METAL, .50, .30, 1.13, .22, .18, .012, .003)


def court_camera(b):
    # Tripod with a small camera and its screen, looking to the front.
    for i in range(3):
        a = math.radians(90 + 120*i)
        b.bar(DARK, (.30*math.cos(a), -.30*math.sin(a), .012), (.03*math.cos(a), -.03*math.sin(a), .95), .013, 6)
        b.blob(DARK, (.30*math.cos(a), -.30*math.sin(a), .018), (.025, .025, .018), 6, 4)
    b.profile(DARK, 0, 0, [(.90, .045), (.98, .045), (.985, .018), (1.30, .018), (1.305, .05), (1.33, .05)], 10)
    b.block(DARK, 0, 0, 1.385, .10, .20, .11, .012)
    b.loft(METAL, [[xyz((.040*math.cos(2*math.pi*k/12), e, 1.385 + .040*math.sin(2*math.pi*k/12))) for k in range(12)] for e in (.19, .095)])
    b.disc(GLASS, 0, .194, 1.385, .032, .006, 12)
    b.block(LED, .02, -.04, 1.446, .02, .05, .012)
    b.beam(DARK, (0, -.02, 1.10), (.20, -.05, 1.14), .02, .014)
    b.block(SCREEN, .30, -.05, 1.16, .24, .018, .16, .006)
    b.block(LED, .30, -.061, 1.16, .20, .006, .12)


def massage_chair(b):
    w = .92
    b.block(DARK, 0, .62, .09, .66, .86, .16, .03)
    b.cushion(FABRIC, 0, .66, .47, .56, .62, .16, .07)
    b.block(DARK, 0, .66, .25, .56, .62, .14, .02)
    for s in (-1, 1):   # wide arms with a light line
        b.block(WHITE, s*(w/2 - .085), .66, .36, .17, .90, .50, .06)
        b.cushion(DARK, s*(w/2 - .085), .68, .655, .13, .70, .05, .05)
        b.block(LED, s*(w/2 - .004), .66, .30, .012, .62, .02)
    # back, leaning; head wings
    b.beam(WHITE, (0, .24, .36), (0, .10, 1.24), .66, .10)
    b.beam(FABRIC, (0, .335, .45), (0, .205, 1.19), .52, .11)
    b.cushion(DARK, 0, .255, 1.16, .34, .16, .16, .05)
    for s in (-1, 1):
        b.beam(WHITE, (s*.32, .30, .78), (s*.32, .22, 1.22), .06, .20)
        b.blob(FABRIC, (s*.21, .33, .80), (.07, .06, .16), 8, 6)
    # leg rest with two shells
    b.beam(WHITE, (0, .965, .40), (0, 1.02, .09), .60, .07)
    for s in (-1, 1):
        b.beam(FABRIC, (s*.14, 1.012, .41), (s*.14, 1.062, .12), .20, .06)
    b.block(SCREEN, .375, .98, .74, .15, .02, .11, .006)
    b.bar(METAL, (.375, .98, .62), (.375, .98, .70), .012, 6)


def speed_display(b):
    b.block(DARK, 0, .25, .03, 1.1, .5, .06, .012)
    for s in (-1, 1):
        b.block(METAL, s*.42, .22, .58, .06, .06, 1.06, .008)
    b.block(DARK, 0, .22, 1.58, 1.5, .12, 1.0, .02)
    b.block(SCREEN, 0, .285, 1.53, 1.38, .012, .78)
    b.digit(BALL, -.32, .297, 1.55, .26, .52, 'abcdefg', .06)
    b.digit(BALL, .14, .297, 1.55, .26, .52, 'abc', .06)
    b.block(LED, .50, .295, 1.38, .16, .010, .03)     # "km/h" as bars and a little gauge
    for i in range(5):
        b.block(LED if i < 4 else BALL, .43 + i*.036, .295, 1.52 + i*.022, .024, .010, .06 + i*.044)
    b.block(BALL, 0, .287, 2.02, 1.38, .012, .055)
    for s in (-1, 1):   # the two radar eyes
        b.blob(METAL, (s*.55, .28, .98), (.055, .06, .055), 10, 6)
        b.blob(GLASS, (s*.55, .33, .98), (.035, .03, .035), 8, 5)
        b.bar(METAL, (s*.55, .22, .98), (s*.55, .22, 1.1), .02, 6)
    b.blob(WHITE, (0, .24, 2.15), (.075, .075, .075), 12, 7)


def champions_wall(b):
    w = 3.0
    b.block(VELVET, 0, .04, 1.2, w, .07, 2.4, .008)
    for s in (-1, 1):
        b.block(GOLD, s*(w/2 - .02), .09, 1.2, .04, .03, 2.38)
    b.block(GOLD, 0, .09, 2.37, w - .09, .03, .04)
    b.block(LED, 0, .085, 2.29, w - .24, .02, .03)
    # framed photos: a player's bust on a coloured ground
    for i in range(5):
        x = -1.14 + i*.57
        b.block(GOLD, x, .085, 1.80, .46, .018, .62, .004)
        b.block((SEAT, RED, FABRIC, GYM, SEAT)[i], x, .098, 1.80, .40, .010, .56)
        b.disc(WHITE, x, .107, 1.87, .075, .008, 14)
        b.block(WHITE, x, .107, 1.66, .25, .008, .20, .003)
        b.block(GOLD, x, .085, 1.41, .20, .016, .05)
    # the big bat and ball in the middle of the plinth, cups on both sides
    b.block(MARBLE, 0, .24, .32, w - .1, .34, .64, .01)
    b.block(GOLD, 0, .415, .58, w - .1, .012, .03)
    b.block(WOOD, 0, .24, .655, w - .06, .37, .03, .006)
    for i, s in enumerate((.9, 1.2, 1.5, 1.9, 1.5, 1.2, .9)):
        b.cup(-1.2 + i*.4, .25, .67, s)
    b.disc(RED, 0, .42, .32, .13, .012, 18)
    b.block(WOOD, 0, .42, .145, .05, .022, .14, .004)
    b.disc(WHITE, .20, .422, .40, .03, .012, 10)


def fan_shop(b):
    w, dep = 3.0, 1.45
    b.block(SEAT, 0, .04, 1.2, w, .06, 2.4, .006)
    for s in (-1, 1):
        b.block(SEAT, s*(w/2 - .03), .36, 1.165, .06, .60, 2.33, .006)
    # striped awning
    for i in range(10):
        b.beam(WHITE if i % 2 else RED, (-1.35 + i*.30, .05, 2.52), (-1.35 + i*.30, .98, 2.30), .299, .03)
        b.block(WHITE if i % 2 else RED, -1.35 + i*.30, .985, 2.225, .299, .02, .14)
    # shirts on a rail
    b.bar(METAL, (-1.40, .34, 1.92), (.35, .34, 1.92), .014, 8)
    for i in range(6):
        x, mat = -1.22 + i*.28, (RED, WHITE, SEAT, BALL, RED, WHITE)[i]
        b.block(mat, x, .34, 1.62, .045, .40, .52, .015)
        for t in (-1, 1):
            b.block(mat, x, .34 + t*.22, 1.76, .04, .12, .20, .012)
        b.bar(METAL, (x, .34, 1.87), (x, .34, 1.93), .006, 4)
    # a shelf with folded shirts and caps under it
    b.block(WOOD, -.52, .34, 1.17, 1.80, .52, .03, .004)
    b.block(WOOD, -.52, .34, .62, 1.80, .52, .03, .004)
    b.block(WOOD, -.52, .34, .05, 1.80, .52, .09, .004)
    for s in (-1.40, .36):
        b.block(WOOD, s, .34, .59, .03, .52, 1.18)
    for i in range(5):
        x = -1.20 + i*.34
        for k in range(3):
            b.block((RED, WHITE, SEAT, BALL, VELVET)[(i + k) % 5], x, .37, .657 + k*.047, .25, .32, .048, .012)
        b.blob((WHITE, RED, SEAT, BALL, WHITE)[i], (x, .34, .165), (.10, .11, .068), 10, 6)
        b.block((WHITE, RED, SEAT, BALL, WHITE)[i], x, .48, .128, .13, .12, .014, .004)
    # scarves and rackets on the wall
    for i in range(4):
        b.block((RED, WHITE, BALL, RED)[i], .62 + i*.23, .085, 1.62, .13, .02, .80, .004)
        b.block(WHITE if i != 1 else RED, .62 + i*.23, .098, 1.35, .13, .008, .06)
    # till counter in front on the right, a bin of balls
    b.block(WHITE, .80, 1.10, .46, 1.10, .48, .92, .012)
    b.block(RED, .80, 1.345, .60, 1.10, .010, .12)
    b.block(WOOD, .80, 1.10, .94, 1.18, .56, .04, .008)
    b.block(SCREEN, 1.08, 1.08, 1.12, .28, .02, .20, .006)
    b.block(DARK, 1.08, 1.08, .99, .10, .12, .06, .004)
    b.blob(WHITE, (.55, 1.12, 1.03), (.07, .07, .07), 10, 6)
    b.bat(.36, 1.14, 1.145, RED)
    b.profile(METAL, -.95, 1.12, [(0, .20), (.02, .24), (.50, .27), (.505, .25)], 14)
    for i in range(9):
        a = i*2.4
        b.blob(WHITE if i % 3 else BALL, (-.95 + .15*math.cos(a)*(i > 0), 1.12 + .15*math.sin(a)*(i > 0), .53 + (.02 if i == 0 else 0)), (.065, .065, .065), 8, 5)


def smoothie_bar(b):
    w = 2.5
    # back shelf
    b.block(WOOD, 0, .04, 1.15, w, .06, 2.3, .006)
    for z in (1.25, 1.65):
        b.block(WOOD, 0, .18, z, w - .2, .24, .03, .004)
        for i in range(9):
            x = -1.0 + i*.25
            if (i + int(z*10)) % 3 == 0:
                b.profile(GLASS, x, .18, [(z + .014, .045), (z + .16, .05), (z + .19, .025), (z + .23, .025)], 8)
            else:
                b.blob((BALL, FRESH, RED, GOLD)[(i + int(z*10)) % 4], (x, .18, z + .075), (.062, .062, .062), 9, 6)
    b.block(BALL, 0, .085, 2.08, w - .3, .03, .24, .01)
    b.disc(WHITE, -.72, .107, 2.08, .07, .012)
    b.block(WHITE, .12, .107, 2.10, 1.30, .012, .05)
    b.block(WHITE, .02, .107, 2.02, 1.10, .012, .025)
    # counter in front
    b.block(FRESH, 0, 1.16, .50, w, .50, .92, .012)
    for i in range(8):
        b.block(WOOD, -1.09 + i*.3115, 1.418, .50, .20, .016, .84, .004)
    b.block(DARK, 0, 1.15, .02, w - .06, .46, .04)
    b.block(MARBLE, 0, 1.16, .985, w + .06, .60, .05, .01)
    for i, x in enumerate((-.95, -.68)):   # blenders
        b.block(DARK, x, 1.10, 1.075, .16, .17, .13, .02)
        b.profile(GLASS, x, 1.10, [(1.142, .05), (1.36, .075), (1.365, .07)], 10)
        b.profile(BALL if i else RED, x, 1.10, [(1.150, .042), (1.27, .058)], 10)
        b.profile(DARK, x, 1.10, [(1.363, .077), (1.395, .06)], 10)
    b.profile(WOOD, .02, 1.14, [(1.012, .10), (1.03, .16), (1.08, .19), (1.085, .16)], 14)   # fruit bowl
    for i in range(6):
        a = i*1.05
        b.blob((BALL, RED, GOLD)[i % 3], (.02 + .095*math.cos(a), 1.14 + .095*math.sin(a), 1.12), (.058, .058, .058), 9, 6)
    b.blob(FRESH, (.02, 1.14, 1.17), (.06, .06, .06), 9, 6)
    for i, m in enumerate((RED, GOLD, BALL)):   # smoothies to take
        x = .46 + i*.15
        b.profile(m, x, 1.24, [(1.012, .032), (1.14, .042)], 10)
        b.profile(WHITE, x, 1.24, [(1.143, .046), (1.155, .046), (1.17, .025)], 10)
        b.bar(WHITE, (x, 1.24, 1.165), (x + .025, 1.24, 1.26), .005, 5)
    b.block(SCREEN, 1.05, 1.10, 1.15, .26, .02, .18, .006)
    b.block(DARK, 1.05, 1.10, 1.035, .09, .12, .05, .004)


def ice_bath(b):
    cd, n = .62, 28
    def ring(rx, rd, z):
        return [xyz((-.25 + rx*math.cos(2*math.pi*k/n), cd - rd*math.sin(2*math.pi*k/n), z)) for k in range(n)]
    b.loft(WHITE, [ring(.80, .48, 0), ring(.90, .56, .10), ring(.92, .58, .66), ring(.95, .61, .68), ring(.95, .61, .73), ring(.82, .48, .73), ring(.79, .45, .30), ring(.70, .38, .16)])
    b.loft(WATER, [ring(.800, .46, .50), ring(.808, .468, .60)])
    b.loft(LED, [ring(.925, .585, .08), ring(.925, .585, .11)])
    for i in range(16):   # floating ice
        a, r = i*2.4, .16 + .58*((i*7) % 16)/16
        b.block(GLASS if i % 2 else WHITE, -.25 + r*.95*math.cos(a), cd + r*.52*math.sin(a), .612, .10, .09, .07, .015)
    # step in front, cooler and thermometer on the right
    b.block(WOOD, -.25, 1.36, .16, .74, .26, .05, .008)
    for s in (-1, 1):
        b.block(WOOD, -.25 + s*.32, 1.36, .070, .05, .24, .140)
    b.block(METAL, 1.02, .45, .42, .50, .72, .82, .02)
    for i in range(6):
        b.block(DARK, 1.02, .814, .26 + i*.055, .36, .012, .025)
    b.block(SCREEN, 1.02, .813, .69, .30, .012, .16)
    b.digit(LED, .97, .822, .69, .055, .10, 'afgcd', .014)
    b.block(LED, 1.07, .822, .735, .025, .010, .025)
    for z in (.20, .34):
        b.bar(DARK, (.62, .45, z), (.80, .45, z), .03, 8)
    b.block(WHITE, 1.02, .42, .862, .34, .30, .07, .03)      # folded towels
    b.block(SEAT, 1.02, .42, .922, .32, .28, .06, .028)


def reaction_wall(b):
    w = 2.4
    b.block(DARK, 0, .06, 1.13, w, .10, 2.14, .015)
    for s in (-1, 1):
        b.block(METAL, s*(w/2 + .02), .09, 1.13, .04, .16, 2.22, .008)
        b.block(DARK, s*(w/2 - .1), .22, .025, .30, .44, .05, .01)
    b.block(METAL, 0, .09, 2.23, w, .16, .04, .006)
    lit = {(1, 0): LED, (3, 1): BALL, (0, 2): LED, (4, 2): GOLD, (2, 3): LED, (5, 0): BALL}
    for i in range(6):
        for k in range(4):
            x, z = -1.0 + i*.40, .62 + k*.36 + (.09 if i % 2 else -.03)
            m = lit.get((i, k), WHITE)
            b.disc(METAL, x, .118, z, .115, .022, 18)
            b.disc(m, x, .138, z, .092, .024, 18)
    b.block(SCREEN, 0, .118, 2.08, .60, .016, .20)
    for x, on in ((-.10, 'abged'), (.06, 'abcfgd')):
        b.digit(LED, x, .130, 2.08, .07, .13, on, .018)
    b.block(LED, 0, .118, .12, w - .16, .016, .03)


def led_board(b):
    # A court barrier that is one long screen: same length and height as the separators, so lines join up.
    b.block(DARK, 0, 0, .385, 1.49, .052, .74, .006)
    for s in (-1, 1):
        b.block(SCREEN, 0, s*.028, .40, 1.44, .006, .62)
        b.block(LED, 0, s*.029, .725, 1.44, .008, .018)
        b.block(LED, 0, s*.029, .075, 1.44, .008, .018)
        b.block(DARK, s*.55, 0, .012, .06, .34, .024, .004)
        b.block(BARRIER, s*.735, 0, .40, .012, .066, .62)
        b.block(WHITE, s*.60, 0, .758, .05, .054, .008)


def press_wall(b):
    w = 3.42
    b.block(VELVET, 0, .05, 1.2, w, .08, 2.4, .008)
    for i in range(7):       # the repeating pattern of badges behind the speakers
        for k in range(5):
            x, z = -1.5 + i*.5, .45 + k*.42
            if (i + k) % 2:
                b.disc(GOLD, x, .094, z, .075, .010, 14)
                b.disc(WHITE, x + .10, .094, z + .07, .022, .010, 8)
            else:
                b.block(WHITE, x, .094, z + .03, .28, .010, .045)
                b.block(LED, x, .094, z - .04, .20, .010, .025)
    for s in (-1, 1):
        b.block(METAL, s*(w/2 - .02), .16, 1.212, .05, .16, 2.4, .008)
        b.block(DARK, s*(w/2 - .02), .30, .02, .10, .50, .04, .006)
        # spotlights on arms
        b.bar(DARK, (s*1.2, .08, 2.42), (s*1.2, .50, 2.52), .016, 6)
        b.block(DARK, s*1.2, .52, 2.50, .16, .10, .10, .02)
        b.block(WHITE, s*1.2, .53, 2.445, .12, .07, .012)
    # table with cloth, three microphones, name plates and water
    b.block(SEAT, 0, 1.45, .37, 2.4, .60, .74, .015)
    b.block(WHITE, 0, 1.45, .755, 2.46, .66, .035, .008)
    b.block(GOLD, 0, 1.756, .40, 2.0, .010, .05)
    b.disc(WHITE, 0, 1.758, .40, .13, .016, 18)
    b.disc(RED, 0, 1.768, .40, .10, .014, 18)
    for i in range(3):
        x = -.78 + i*.78
        b.profile(DARK, x, 1.50, [(.774, .05), (.79, .05), (.795, .008), (.80, .008)], 8)
        b.bar(DARK, (x, 1.50, .79), (x, 1.36, 1.02), .007, 6)
        b.blob((RED, LED, BALL)[i], (x, 1.345, 1.045), (.03, .038, .038), 8, 6)
        b.block(WHITE, x + .02, 1.68, .810, .26, .03, .08, .004)
        b.profile(GLASS, x + .24, 1.40, [(.774, .028), (.90, .030), (.95, .012), (.97, .012)], 8)
        # chair behind the table
        b.cushion(FABRIC, x, .90, .47, .44, .44, .07, .05)
        b.beam(FABRIC, (x, .70, .42), (x, .64, .92), .42, .05)
        b.bar(METAL, (x, .90, .03), (x, .90, .41), .025, 8)
        b.profile(METAL, x, .90, [(0, .21), (.025, .21), (.035, .03)], 14)


MODELS = dict(TableOld=table_old, RentalRack=rental_rack, CourtCamera=court_camera, MassageChair=massage_chair,
              SpeedDisplay=speed_display, ChampionsWall=champions_wall, FanShop=fan_shop, SmoothieBar=smoothie_bar,
              IceBath=ice_bath, ReactionWall=reaction_wall, LedBoard=led_board, PressWall=press_wall)


def main():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    materials()
    for name, colour in COLORS.items():
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.diffuse_color = colour
    report, bad = {}, []
    for i, (name, make) in enumerate(MODELS.items()):
        b = Shop(name)
        make(b)
        root = b.finish()
        parts = mesh_children(root)
        for o in parts:
            o.data.shade_smooth()
            o.data.set_sharp_from_angle(angle=math.radians(42))
        qa = qa_check.run(objects=[o.name for o in parts], profile='game')
        bpy.context.view_layer.update()
        pts = [o.matrix_world @ v.co for o in parts for v in o.data.vertices]
        dims = [round(max(p[k] for p in pts) - min(p[k] for p in pts), 3) for k in range(3)]
        tris = sum(len(p.vertices) - 2 for o in parts for p in o.data.polygons)
        report[name] = dict(size=dims, low=[round(min(p[k] for p in pts), 3) for k in range(3)], triangles=tris, parts=len(parts), errors=qa['errors'])
        print('CHECK', name, report[name], flush=True)
        if qa['errors']:
            bad.append(name)
        assert export_furniture(root, ROOT / 'export' / f'{name}.fbx')['ok']
        root.location = ((i % 4 - 1.5)*4.0, -(i // 4)*3.6, 0)
    (ROOT / 'review/qa.json').write_text(json.dumps(report, indent=1))
    print('BAD', bad)
    if '--render' in sys.argv:
        sc = bpy.context.scene
        sc.render.engine = 'BLENDER_WORKBENCH'
        sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = True
        sc.render.resolution_x, sc.render.resolution_y = 1800, 1250
        cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
        cam.data.type = 'ORTHO'; cam.data.ortho_scale = 16
        look = Vector((0, -4.3, .6)); cam.location = look + Vector((6, -16, 11)); cam.rotation_euler = (look - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = str(ROOT / 'review/overview.png'); bpy.ops.render.render(write_still=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'ShopItems.blend'))


if __name__ == '__main__':
    run_and_exit(main)
