"""DECOR-001 / CLUB-LOGO: six wall posters (2:3) in one 2048x2048 sheet (3 x 2 cells), the Trainoro sponsor sign (8:1) and the
neutral hall floor texture that the game tints. Run from the project root: python3 ArtSource/ClubItems/posters/make_posters.py
Pictures: our own player renders (AppIcon/scripts/build_player_icon.py). trainoro_app_icon.png is the icon of the owner's own
app Trainoro (copied from its folder, 2026-12-31), its colours are from that app's DESIGN.md. Font: Ubuntu (licence allows this)."""
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops, ImageOps
import math
H='ArtSource/ClubItems/posters/'; OUT='Assets/Trainoro/Resources/Decor/'; W,T=682,1024; Z=2
INK,CREAM=(14,18,38),(246,240,226)
def F(size,ital=False,wdth=75,wght=800):
    f=ImageFont.truetype('/usr/share/fonts/truetype/ubuntu/Ubuntu%s[wdth,wght].ttf'%('-Italic' if ital else ''),int(size)); f.set_variation_by_axes([wdth,wght]); return f
def new(c): im=Image.new('RGB',(W*Z,T*Z),c); return im
def poly(im,p,c): ImageDraw.Draw(im).polygon([(x*Z,y*Z) for x,y in p],fill=c)
def disc(im,x,y,r,c): ImageDraw.Draw(im).ellipse([(x-r)*Z,(y-r)*Z,(x+r)*Z,(y+r)*Z],fill=c)
def width(s,f,sp=0): return f.getlength(s)+sp*(len(s)-1)
def text(im,s,x,y,size,c,anchor='ls',ital=False,wdth=75,wght=800,fit=None,rot=0,sp=0):
    size*=Z; f=F(size,ital,wdth,wght)
    if fit: size*=fit*Z/f.getlength(s); f=F(size,ital,wdth,wght)
    if not rot and not sp: ImageDraw.Draw(im).text((x*Z,y*Z),s,font=f,fill=c,anchor=anchor); return size/Z
    if sp:
        X=x*Z-(width(s,f,sp*Z)/2 if anchor[0]=='m' else 0)
        for ch in s: ImageDraw.Draw(im).text((X,y*Z),ch,font=f,fill=c,anchor='l'+anchor[1]); X+=f.getlength(ch)+sp*Z
        return size/Z
    l=Image.new('L',(int(f.getlength(s))+40,int(size*1.3)),0); ImageDraw.Draw(l).text((20,size),s,font=f,fill=255,anchor='ls'); l=l.rotate(rot,expand=True,resample=Image.BICUBIC)
    im.paste(Image.new('RGB',l.size,c),(int(x*Z-l.width/2),int(y*Z-l.height/2)),l); return size/Z
def duo(im,f,w,x,y,dark,light,flip=False,clip=None):
    """A player render in two colours, with strong contrast."""
    p=Image.open(H+f).convert('RGBA'); p=p.crop(p.getbbox()); p=p.resize((w*Z,int(p.height*w*Z/p.width)),Image.LANCZOS)
    if flip: p=ImageOps.mirror(p)
    g=ImageOps.autocontrast(p.convert('L'),cutoff=4).point(lambda v:max(0,min(255,int((v-88)*2.1))))
    a=p.getchannel('A')
    im.paste(ImageOps.colorize(g,dark,light),(int(x*Z),int(y*Z)),a)
def glow(im,x,y,r,c,k=1.0):
    l=Image.new('L',(W,T),0); ImageDraw.Draw(l).ellipse((x-r,y-r,x+r,y+r),fill=int(255*k)); l=l.filter(ImageFilter.GaussianBlur(r*.55)).resize(im.size); im.paste(Image.new('RGB',im.size,c),(0,0),l)
def icon(size):
    """The app icon's racket, brightened away from its dark ground so it can be laid over any dark colour (screen)."""
    p=Image.open(H+'trainoro_app_icon.png').convert('RGB').resize((size,size),Image.LANCZOS); p=ImageChops.subtract(p,Image.new('RGB',p.size,(16,10,34)))
    m=Image.new('L',p.size,0); b=int(size*.05); ImageDraw.Draw(m).rectangle((b,b,size-b,size-b),fill=255); return ImageChops.multiply(p,Image.merge('RGB',[m.filter(ImageFilter.GaussianBlur(b*.6))]*3))
def screen(im,p,x,y):
    box=(x,y,x+p.width,y+p.height); im.paste(ImageChops.screen(im.crop(box),p),box)

def smash():
    im=new((255,92,40)); poly(im,[(0,640),(682,250),(682,1024),(0,1024)],INK); poly(im,[(0,560),(682,170),(682,212),(0,602)],CREAM)
    duo(im,'poster_man.png',640,20,330,INK,(255,150,90)); poly(im,[(0,905),(682,840),(682,1024),(0,1024)],INK)
    text(im,'SMASH',341,238,200,CREAM,'ms',True,fit=620); text(im,'HIT IT LIKE YOU MEAN IT',341,975,40,(255,92,40),'ms',fit=560); return im
def trainoro():
    im=new((14,7,22)); glow(im,560,120,260,(74,28,140),.9); glow(im,60,960,230,(74,28,140),.9)
    poly(im,[(0,742),(682,640),(682,652),(0,754)],(168,85,247)); poly(im,[(0,762),(682,660),(682,666),(0,768)],(255,107,107))
    text(im,'TRAIN',44,150,120,(255,255,255),ital=True,fit=330); text(im,'SMARTER',44,250,120,(168,85,247),ital=True,fit=440)
    screen(im,icon(620*Z),30*Z,205*Z)
    text(im,'trainoro.com',341,872,110,(255,255,255),'ms',fit=590); text(im,'VIDEO ANALYSIS  ·  DRILLS  ·  TRAINING',341,940,34,(233,213,255),'ms',wght=700,fit=560); return im
def spin():
    im=new((22,190,170)); poly(im,[(0,0),(682,0),(682,330),(0,720)],(16,60,110)); d=ImageDraw.Draw(im)
    for i,c in enumerate([(255,205,60),CREAM,(22,190,170)]):
        r=300-i*52; d.arc([(341-r)*Z,(560-r)*Z,(341+r)*Z,(560+r)*Z],150+i*18,392-i*22,fill=c,width=30*Z)
    disc(im,341,560,118,CREAM); disc(im,300,520,34,(255,255,255)); ImageDraw.Draw(im).arc([(341-100)*Z,(560-100)*Z,(341+100)*Z,(560+100)*Z],20,80,fill=(214,206,188),width=9*Z)
    text(im,'SPIN',341,222,240,CREAM,'ms',True,fit=470); text(im,'READ IT. RETURN IT.',341,965,44,(16,60,110),'ms',fit=500); return im
def score():
    im=new(CREAM); poly(im,[(0,560),(682,440),(682,1024),(0,1024)],(214,30,60))
    text(im,'11',341,480,520,INK,'ms',fit=430); text(im,'9',341,885,520,CREAM,'ms',fit=222)
    disc(im,560,560,34,(255,170,40)); disc(im,122,620,34,(255,170,40))
    text(im,'NEVER GIVE UP',341,985,40,CREAM,'ms',fit=420); return im
def team():
    im=new((108,58,214)); poly(im,[(0,0),(420,0),(180,1024),(0,1024)],(255,196,46)); poly(im,[(420,0),(448,0),(208,1024),(180,1024)],CREAM)
    duo(im,'poster_woman.png',520,-70,425,(46,16,88),(255,226,150)); duo(im,'poster_man.png',540,205,430,(30,12,70),(196,160,255),True)
    poly(im,[(0,880),(682,800),(682,1024),(0,1024)],INK); text(im,'TEAM',341,268,250,INK,'ms',True,fit=610); text(im,'WIN TOGETHER',341,962,60,CREAM,'ms',fit=520); return im
def pingpong():
    im=new((20,96,232)); poly(im,[(0,512),(682,392),(682,1024),(0,1024)],(250,214,60))
    for w,y,c,o in (('PING',392,CREAM,None),('PONG',880,INK,None)): text(im,w,341,y,330,c,'ms',fit=610)
    for i in range(12): x=48+i*50; yy=612-abs(math.sin(i*.52+.3))*120; disc(im,x,yy,6+i*2.1,(255,92,40))
    text(im,'ONE TABLE  ·  TWO BATS  ·  ALL IN',341,965,40,INK,'ms',fit=560); return im

def club_masks():
    """UI-021: SMASH and TEAM without people, for the game to colour and put the club's own players on: red = second club colour,
    green = light lettering and lines, blue = dark plates (the lower one is drawn in front of the players, see ClubPicture)."""
    R,G,B=(255,0,0),(0,255,0),(0,0,255); a=new((0,0,0)); poly(a,[(0,640),(682,250),(682,1024),(0,1024)],R); poly(a,[(0,560),(682,170),(682,212),(0,602)],G)
    poly(a,[(0,905),(682,840),(682,1024),(0,1024)],B); text(a,'SMASH',335,182,200,G,'ms',True,fit=500); text(a,'HIT IT LIKE YOU MEAN IT',341,975,40,G,'ms',fit=560)
    b=new(R); poly(b,[(0,0),(420,0),(180,1024),(0,1024)],(0,0,0)); poly(b,[(420,0),(448,0),(208,1024),(180,1024)],G); poly(b,[(0,0),(682,0),(682,250),(0,320)],B)
    poly(b,[(0,880),(682,800),(682,1024),(0,1024)],B); text(b,'TEAM',341,236,190,G,'ms',True,fit=540); text(b,'WIN TOGETHER',341,962,60,G,'ms',fit=520)
    m=Image.new('RGB',(768,576))
    for i,im in enumerate((a,b)):
        ImageDraw.Draw(im).rectangle((0,0,W*Z-1,T*Z-1),outline=G,width=9*Z); m.paste(im.resize((384,576),Image.LANCZOS),(i*384,0))
    m.save(OUT+'ClubPosters.png')

if __name__=='__main__':
    club_masks()
    sheet=Image.new('RGB',(2048,2048),INK)
    for i,p in enumerate([smash,trainoro,spin,score,team,pingpong]):
        im=p().resize((W,T),Image.LANCZOS); ImageDraw.Draw(im).rectangle((0,0,W-1,T-1),outline=(250,250,250),width=9); sheet.paste(im,((i%3)*W,(i//3)*T))
    sheet.save(OUT+'Posters.png')
    # The sponsor sign: one row of the sponsor sheet.
    w,h=1024,128; s=Image.new('RGB',(w,h)); d=ImageDraw.Draw(s)
    for x in range(w): k=min(1,max(0,(x-150)/500)); d.line((x,0,x,h),fill=tuple(int(a+(b-a)*k) for a,b in zip((22,9,40),(124,58,237))))
    p=icon(190).crop((25,12,170,175)).resize((116,130),Image.LANCZOS); screen(s,p.crop((0,0,116,128)),62,0)
    f=F(92,False,100,800); d.text((575,66),'trainoro.com',font=f,fill=(255,255,255),anchor='mm'); s.save(OUT+'TrainoroSign.png')
    fl=Image.open('Assets/Trainoro/Art/Textures/Hall/T_SportsFloor.png').convert('L'); m=sum(k*v for k,v in enumerate(fl.histogram()))/(512*512)
    fl.point(lambda v:max(0,min(255,int(225+(v-m)*3)))).save(OUT+'FloorNeutral.png')
