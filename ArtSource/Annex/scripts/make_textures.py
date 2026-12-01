"""Deterministic, self-authored procedural textures. Run with system python3."""
from pathlib import Path
import json, shutil
import numpy as np
from PIL import Image, ImageDraw
ROOT=Path(__file__).resolve().parents[1]
def main():
    out=ROOT/'export/textures';rev=ROOT/'review'
    out.mkdir(parents=True,exist_ok=True);rev.mkdir(parents=True,exist_ok=True)
    n=512;y,x=np.mgrid[0:n,0:n]/(n-1)
    rng=np.random.default_rng(3003);grain=np.zeros((n,n))
    for _ in range(45):
        a,b=rng.integers(1,110,2);grain+=np.sin(2*np.pi*(a*x+b*y)+rng.uniform(0,6.28))/45
    # Seamless speckled commercial vinyl, one repeat = 2 metres; no non-integral tile grid.
    a=np.clip(np.array([.70,.72,.72])+grain[:,:,None]*.10,0,1)
    Image.fromarray(np.uint8(a*255)).save(out/'T_AnnexFloor.png')
    # Longitudinal ash grain, periodic in both axes.
    g=np.sin(2*np.pi*(x*28+.15*np.sin(y*2*np.pi)))
    a=np.clip(np.array([.62,.43,.26])+g[:,:,None]*.025+grain[:,:,None]*.05,0,1)
    Image.fromarray(np.uint8(a*255)).save(out/'T_Wood.png')
    # Existing self-authored ART-001 wall albedo; copied only into this delivery.
    shutil.copyfile(ROOT.parent/'Hall/export/textures/T_Wall_Block.png',out/'T_Wall_Block.png')
    # Atlas: two square pictograms across width. No font/text assets.
    im=Image.new('RGBA',(256,256),(22,73,91,255));d=ImageDraw.Draw(im)
    for x0 in (0,128):d.rounded_rectangle((x0+5,67,x0+122,189),radius=10,outline=(224,236,231),width=3)
    d.ellipse((54,87,74,107),fill='white');d.rounded_rectangle((57,115,71,166),radius=3,fill='white')
    d.ellipse((183,86,201,104),fill='white')
    d.polygon([(177,110),(207,110),(218,139),(209,143),(202,127),(202,153),(198,177),(189,177),(188,150),(184,177),(175,175),(181,149),(181,128),(172,143),(165,138)],fill='white')
    # Hanger silhouette beside torso.
    d.line([(215,107),(219,101),(224,104),(222,112),(233,124),(211,124),(222,112)],fill='white',width=3)
    im.save(out/'T_Signs.png')
    # One opaque central leaf with transparent perimeter; UV cards use full atlas.
    im=Image.new('RGBA',(128,128),(19,68,31,0));d=ImageDraw.Draw(im)
    d.polygon([(64,2),(90,23),(104,59),(92,91),(65,126),(37,96),(24,62),(38,26)],fill=(45,105,49,255))
    d.line([(64,8),(63,122)],fill=(126,153,73,255),width=3)
    for j in range(26,104,16):
        d.line([(64,j+10),(39,j-5)],fill=(70,125,51,255),width=2);d.line([(64,j+10),(90,j-5)],fill=(70,125,51,255),width=2)
    im.save(out/'T_Plant.png')
    report={}
    for p in sorted(out.glob('T_*.png')):
        a=np.array(Image.open(p));periodic=p.stem in ('T_AnnexFloor','T_Wood','T_Wall_Block')
        if periodic:
            a[:,-1]=a[:,0];a[-1]=a[0];Image.fromarray(a).save(p)
        Image.fromarray(np.tile(a,(3,3,1))).save(rev/(p.stem+'_3x3.png'))
        report[p.name]={'size':list(Image.open(p).size),'bytes':p.stat().st_size,'periodic':periodic,'edge_max_delta':int(max(np.abs(a[:,0].astype(int)-a[:,-1]).max(),np.abs(a[0].astype(int)-a[-1]).max()))}
    (rev/'texture_report.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
if __name__=='__main__':main()
