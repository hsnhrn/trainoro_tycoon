"""DECOR-001: six wall posters (2:3) in one 1024x1024 sheet, and the neutral hall floor texture that the game tints.
Run from the project root: python3 ArtSource/ClubItems/posters/make_posters.py
Pictures: our own player renders (AppIcon/scripts/build_player_icon.py) and the plain bat of the icon."""
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import math
H='ArtSource/ClubItems/posters/'; W,T=341,512
F=lambda s,i=0: ImageFont.truetype('/usr/share/fonts/truetype/noto/NotoSans-Bold%s.ttf'%('Italic' if i else ''),s)
sheet=Image.new('RGB',(1024,1024),(20,24,40))
def text(im,s,y,col,maxw=310,size=200,shadow=(0,0,0)):
    d=ImageDraw.Draw(im)
    while d.textlength(s,F(size,1))>maxw: size-=2
    w=d.textlength(s,F(size,1)); x=(W-w)/2
    d.text((x+4,y+4),s,font=F(size,1),fill=shadow); d.text((x,y),s,font=F(size,1),fill=col)
def rays(c1,c2,cx=170,cy=300,n=14):
    im=Image.new('RGB',(W*2,T*2),c1); d=ImageDraw.Draw(im)
    for i in range(n):
        a=i*2*math.pi/n; b=a+math.pi/n
        d.polygon([(cx*2,cy*2)]+[(cx*2+2000*math.cos(q),cy*2+2000*math.sin(q)) for q in (a,b)],fill=c2)
    return im.resize((W,T),Image.LANCZOS)
def put(im,f,width,x,y,flip=False):
    p=Image.open(f).convert('RGBA'); p=p.crop(p.getbbox()); p=p.resize((width,int(p.height*width/p.width)),Image.LANCZOS)
    if flip: p=p.transpose(Image.FLIP_LEFT_RIGHT)
    im.paste(p,(x,y),p)
bat='ArtSource/AppIcon/export/icon_foreground_plain_432.png'
a=rays((236,110,20),(250,150,40)); put(a,H+'poster_man.png',350,-10,238); text(a,'SMASH',14,(255,255,255),shadow=(150,50,0))
b=rays((20,120,170),(40,160,205)); put(b,H+'poster_woman.png',330,6,230); text(b,'TOPSPIN',24,(255,240,120),shadow=(0,50,90))
c=Image.new('RGB',(W,T),(245,235,210)); d=ImageDraw.Draw(c); d.ellipse((20,120,321,421),fill=(200,40,40)); put(c,bat,270,36,140); text(c,'PING',6,(30,40,80),230,shadow=(245,235,210)); text(c,'PONG',400,(30,40,80),230,shadow=(245,235,210))
e=Image.new('RGB',(W,T),(18,70,60)); d=ImageDraw.Draw(e); q=lambda x,y:(170+(x-.5)*(300-150*y),440-250*y)   # a table seen from its end
d.polygon([q(0,0),q(1,0),q(1,1),q(0,1)],fill=(30,90,190),outline=(255,255,255),width=5); d.line([q(.5,0),q(.5,1)],fill=(255,255,255),width=3); d.line([q(-.06,.5),q(1.06,.5)],fill=(240,240,240),width=12)
for i in range(7): x=90+i*26; y=330-110*abs(math.sin(i*.62+.4))-i*12; r=5+i*1.2; d.ellipse((x-r,y-r,x+r,y+r),fill=(255,170+i*8,60))
text(e,'11 : 9',16,(255,255,255),280,shadow=(0,30,25))
f=rays((110,30,110),(140,45,135)); put(f,H+'poster_woman.png',250,-16,300); put(f,H+'poster_man.png',255,102,314,True); text(f,'TEAM',14,(255,200,60),250,shadow=(60,0,60))
g=Image.new('RGB',(W,T),(24,28,48)); d=ImageDraw.Draw(g)
for i,cc in enumerate([(236,110,20),(250,190,60),(40,160,205),(200,40,60)]): d.polygon([(0,420-i*60),(341,250-i*60),(341,310-i*60),(0,480-i*60)],fill=cc)
d.ellipse((120,150,330,360),fill=(250,250,250)); d.ellipse((145,170,270,290),fill=(255,255,255)); text(g,'SPIN',20,(255,255,255),260); text(g,'* * *',430,(250,190,60),150)
for i,p in enumerate([a,b,c,e,f,g]):
    ImageDraw.Draw(p).rectangle((0,0,W-1,T-1),outline=(250,250,250),width=7); sheet.paste(p,((i%3)*W,(i//3)*T))
sheet.save('Assets/Trainoro/Resources/Decor/Posters.png')
fl=Image.open('Assets/Trainoro/Art/Textures/Hall/T_SportsFloor.png').convert('L'); m=sum(k*v for k,v in enumerate(fl.histogram()))/(512*512)
fl.point(lambda v:max(0,min(255,int(225+(v-m)*3)))).save('Assets/Trainoro/Resources/Decor/FloorNeutral.png')
