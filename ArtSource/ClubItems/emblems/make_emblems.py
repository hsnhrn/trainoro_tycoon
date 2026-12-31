"""CLUB-LOGO: the shapes, symbols and letters of the club logo designer, as distance fields (sharp at every size).
Run from the project root: python3 ArtSource/ClubItems/emblems/make_emblems.py [preview.png]
All drawn here; the letters are Noto Sans Bold (OFL), the font the game already ships.
Sheet: 8 x 8 cells of 128 px, one channel, 0.5 = edge, +-SPREAD px. Cell order must match EmblemArt.cs:
0-5 shapes, 8-19 symbols, 20.. letters."""
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt as edt
import numpy as np, math, sys
CELL, SPREAD, S = 128, 16, 1024           # drawn at S, measured, scaled down to CELL
LETTERS = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789ÄÖÜ'
def new(): im=Image.new('L',(S,S),0); return im,ImageDraw.Draw(im)
def P(pts): return [(x*S,y*S) for x,y in pts]
def bez(a,b,c,d,n=24):
    r=[]
    for i in range(n+1):
        t=i/n; u=1-t
        r.append(tuple(u**3*a[k]+3*u*u*t*b[k]+3*u*t*t*c[k]+t**3*d[k] for k in (0,1)))
    return r
def mirror(p): return p+[(1-x,y) for x,y in reversed(p)]
def circ(d,x,y,r,f=255): d.ellipse(((x-r)*S,(y-r)*S,(x+r)*S,(y+r)*S),fill=f)
def poly(d,p,f=255): d.polygon(P(p),fill=f)
def line(d,p,w,f=255):
    d.line(P(p),fill=f,width=int(w*S),joint='curve')
    for x,y in (p[0],p[-1]): circ(d,x,y,w/2,f)
def rot(p,a,cx=.5,cy=.5):
    c,s=math.cos(math.radians(a)),math.sin(math.radians(a)); return [(cx+(x-cx)*c-(y-cy)*s,cy+(x-cx)*s+(y-cy)*c) for x,y in p]
def star(cx,cy,R,r,n=5,a0=-90): return [(cx+(R if i%2==0 else r)*math.cos(math.radians(a0+i*180/n)),cy+(R if i%2==0 else r)*math.sin(math.radians(a0+i*180/n))) for i in range(2*n)]

# ---------------- shapes (margin .125)
def shield():
    im,d=new(); poly(d,mirror([(.5,.125),(.14,.125)]+[(.14,.5)]+bez((.14,.5),(.14,.72),(.33,.82),(.5,.885)))); return im
def crest():
    im,d=new(); poly(d,mirror([(.5,.12)]+bez((.5,.12),(.40,.20),(.28,.21),(.17,.155))+bez((.17,.155),(.10,.45),(.13,.74),(.5,.885)))); return im
def rounded():
    im,d=new(); circ(d,.5,.5,.38); return im
def hexagon():
    im,d=new(); poly(d,[(.5+.39*math.cos(math.radians(a)),.5+.39*math.sin(math.radians(a))) for a in range(-90,270,60)]); return im
def square():
    im,d=new(); d.rounded_rectangle((.145*S,.145*S,.855*S,.855*S),radius=.13*S,fill=255); return im
def pennant():
    im,d=new(); poly(d,[(.16,.125),(.84,.125),(.84,.86),(.5,.70),(.16,.86)]); return im

# ---------------- symbols (they fill the cell up to .1)
def racket(d,cx,cy,a,s=1.0,gap=False):
    im,e=new()
    e.ellipse(((.5-.215)*S,.07*S,(.5+.215)*S,.55*S),fill=255)
    poly(e,[(.385,.49),(.615,.49),(.548,.64),(.548,.93),(.452,.93),(.452,.64)])
    line(e,[(.29,.545),(.71,.545)],.028,0)
    return im.rotate(a,resample=Image.BICUBIC,center=(cx*S,cy*S))
def over(a,b,gap=.022):               # b on a, with a thin gap round b
    A,B=np.array(a)>127,np.array(b)>127
    near=edt(~B)<gap*S
    return Image.fromarray(((A&~near)|B).astype('uint8')*255)
def rackets():
    im=over(racket(None,.5,.56,40),racket(None,.5,.56,-40)); d=ImageDraw.Draw(im); circ(d,.5,.875,.068); return im
def bat():
    im=racket(None,.5,.5,32); d=ImageDraw.Draw(im); circ(d,.80,.30,.092); return im
def ball():
    im,d=new(); circ(d,.62,.40,.27)
    for y,x0,x1,w in ((.52,.08,.27,.055),(.655,.14,.36,.055),(.785,.24,.50,.055)): line(d,[(x0,y+.05),(x1,y-.02)],w)
    m,e=new(); e.arc((.42*S,.20*S,.80*S,.58*S),195,265,fill=255,width=int(.035*S)); return Image.fromarray(np.where(np.array(m)>127,0,np.array(im)).astype('uint8'))
def star5():
    im,d=new(); poly(d,star(.5,.54,.45,.185)); return im
def crown():
    im,d=new(); poly(d,[(.12,.30),(.31,.52),(.5,.20),(.69,.52),(.88,.30),(.80,.70),(.20,.70)]); d.rounded_rectangle((.20*S,.745*S,.80*S,.835*S),radius=.03*S,fill=255)
    for x,y in ((.12,.26),(.5,.16),(.88,.26)): circ(d,x,y,.055)
    return im
def lion():
    im,d=new(); poly(d,star(.5,.50,.45,.345,13,-90))
    poly(d,mirror([(.5,.215),(.36,.235),(.30,.20),(.245,.25),(.27,.33),(.265,.47),(.33,.62),(.40,.745),(.5,.79)]),0)           # gap round the face
    poly(d,mirror([(.5,.25),(.375,.268),(.305,.24),(.283,.262),(.305,.335),(.30,.46),(.36,.60),(.425,.715),(.5,.752)]))
    poly(d,[(.335,.405),(.455,.455),(.43,.49),(.36,.47)],0); poly(d,[(.665,.405),(.545,.455),(.57,.49),(.64,.47)],0)            # eyes
    poly(d,[(.425,.565),(.575,.565),(.525,.63),(.475,.63)],0); line(d,[(.5,.62),(.5,.675)],.02,0)                              # nose
    line(d,[(.42,.685),(.5,.672),(.58,.685)],.02,0)
    for s in (-1,1): line(d,[(.5+s*.045,.545),(.5+s*.05,.36)],.014,0)
    return im
def eagle():
    im,d=new()
    for s in (0,1):
        w=[(.5,.36),(.43,.33),(.33,.22),(.20,.16),(.05,.16),(.10,.25),(.04,.27),(.12,.35),(.08,.385),(.17,.45),(.145,.49),(.25,.535),(.24,.575),(.36,.60),(.5,.62)]
        poly(d,[(1-x,y) for x,y in w] if s else w)
    poly(d,mirror([(.5,.34),(.40,.38),(.375,.52),(.43,.68),(.5,.72)]),0); poly(d,mirror([(.5,.33),(.425,.385),(.40,.52),(.452,.67),(.5,.70)]))
    poly(d,[(.455,.70),(.545,.70),(.63,.90),(.56,.865),(.5,.92),(.44,.865),(.37,.90)])                                         # tail
    circ(d,.5,.245,.088); poly(d,[(.44,.27),(.42,.38),(.58,.38),(.58,.27)]); poly(d,[(.555,.185),(.665,.235),(.655,.315),(.61,.275),(.56,.285)]); circ(d,.525,.225,.018,0)
    return im
def bolt():
    im,d=new(); poly(d,[(.60,.07),(.20,.56),(.455,.56),(.37,.93),(.80,.41),(.535,.41)]); return im
def flame():
    im,d=new(); poly(d,bez((.5,.07),(.60,.26),(.86,.38),(.80,.66))+bez((.80,.66),(.76,.86),(.62,.93),(.5,.93))+bez((.5,.93),(.32,.93),(.19,.80),(.20,.62))+bez((.20,.62),(.21,.50),(.27,.42),(.32,.35))+bez((.32,.35),(.33,.45),(.37,.49),(.42,.49))+bez((.42,.49),(.50,.42),(.44,.22),(.5,.07)))
    poly(d,bez((.53,.50),(.56,.62),(.68,.66),(.655,.78))+bez((.655,.78),(.63,.86),(.57,.875),(.5,.875))+bez((.5,.875),(.40,.875),(.34,.82),(.35,.73))+bez((.35,.73),(.38,.64),(.50,.63),(.53,.50)),0); return im
def cup():
    im,d=new(); poly(d,mirror([(.5,.12),(.27,.12)]+bez((.27,.12),(.27,.42),(.34,.54),(.455,.58))+[(.455,.70),(.36,.76),(.36,.80),(.5,.80)])); d.rounded_rectangle((.28*S,.82*S,.72*S,.90*S),radius=.02*S,fill=255)
    for s in (0,1):
        p=bez((.27,.20),(.08,.16),(.08,.42),(.345,.46)); line(d,[(1-x,y) for x,y in p] if s else p,.05)
    poly(d,star(.5,.31,.115,.048),0); return im
def peaks():
    im,d=new(); poly(d,[(.04,.82),(.38,.20),(.53,.47),(.63,.33),(.96,.82)]); poly(d,[(.38,.20),(.265,.41),(.335,.375),(.385,.44),(.43,.385),(.4835,.386)],0); poly(d,[(.38,.225),(.30,.385),(.335,.345),(.385,.405),(.43,.345),(.448,.36)]); return im
def wreath():
    im,d=new()
    for s in (-1,1):
        for i in range(7):
            a=math.radians(100+i*23); x,y=.5+s*.36*-math.cos(a)*-1,.5+.36*math.sin(a)
            x=.5-s*abs(.36*math.cos(a)) if i<7 else x
            t=math.degrees(a)+90; q=[(-.085,0)]+[(-.03,-.038),(.03,-.036),(.095,0),(.03,.036),(-.03,.038)]
            th=t+18; pts=[(x0*math.cos(math.radians(th))-y0*math.sin(math.radians(th)),x0*math.sin(math.radians(th))+y0*math.cos(math.radians(th))) for x0,y0 in q]
            cx=.5+.36*math.cos(a); cy=.5+.36*math.sin(a)
            pts=[(cx+u,cy+v) for u,v in pts]
            poly(d,pts if s<0 else [(1-u,v) for u,v in pts])
    circ(d,.5,.5,.17); return im
def letter(ch):
    im,d=new(); f=ImageFont.truetype('/usr/share/fonts/truetype/noto/NotoSans-Bold.ttf',int(S*.74)); w=d.textlength(ch,f); d.text(((S-w)/2,S*.82),ch,font=f,fill=255,anchor='ls'); return im,w/S

def field(im):
    m=np.array(im)>127; f=(edt(m)-edt(~m))*CELL/S; f=np.clip(.5+f/(2*SPREAD),0,1)
    k=S//CELL; return f.reshape(CELL,k,CELL,k).mean(axis=(1,3))
shapes=[shield,crest,rounded,hexagon,square,pennant]
symbols=[rackets,bat,ball,star5,crown,lion,eagle,bolt,flame,cup,peaks,wreath]
sheet=np.zeros((1024,1024))
def put(i,im): r,c=divmod(i,8); sheet[r*CELL:(r+1)*CELL,c*CELL:(c+1)*CELL]=field(im)
for i,f in enumerate(shapes): put(i,f())
for i,f in enumerate(symbols): put(8+i,f())
widths=[]
for i,ch in enumerate(LETTERS): im,w=letter(ch); put(20+i,im); widths.append(round(w,3))
Image.fromarray((sheet*255+.5).astype('uint8')).save('Assets/Trainoro/Resources/Decor/Emblems.png')
print('letters',LETTERS,'\nwidths',', '.join(f'{w}f' for w in widths))
if len(sys.argv)>1: Image.fromarray((np.clip((sheet-.5)*SPREAD*2+.5,0,1)*255).astype('uint8')).save(sys.argv[1])
