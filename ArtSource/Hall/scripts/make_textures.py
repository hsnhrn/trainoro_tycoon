"""Deterministic periodic albedos; python3 ArtSource/Hall/scripts/make_textures.py."""
from pathlib import Path
import json
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parents[1]
def main():
    for d in [ROOT/'export/textures',ROOT/'review']:d.mkdir(parents=True,exist_ok=True)
    n=512
    y,x=np.mgrid[0:n,0:n]/n
    rng=np.random.default_rng(1001)
    # Integer Fourier frequencies: continuous across the periodic domain.
    grain=np.zeros((n,n))
    for _ in range(70):
        a,b=rng.integers(-95,96,2);grain+=np.sin(2*np.pi*(a*x+b*y)+rng.uniform(0,2*np.pi))/70
    def seam(t, width):
        return np.exp(-(np.minimum(t%1,1-t%1)/width)**2)
    row=np.floor(y*10)
    mortar=np.maximum(seam(y*10,.025),seam(x*5+(row%2)*.5,.018))
    block=.006*np.sin(2*np.pi*(x*5+row*.17))
    wall=np.array([.72,.71,.67])+grain[:,:,None]*.06+block[:,:,None]-mortar[:,:,None]*.085
    pad=seam(x*2,.013)
    wain=np.array([.075,.115,.18])+grain[:,:,None]*.025-pad[:,:,None]*.035
    # 2 m cannot contain an integral number of 0.6 m bays: 0.6, 0.6, 0.8 m closure.
    joints=np.zeros_like(x)
    for axis in (x,y):
        for p in (0,.3,.6): joints=np.maximum(joints,seam(axis-p,.003))
    pores=(np.sin(2*np.pi*x*109)*np.sin(2*np.pi*y*113)>.89)*.026
    ceil=np.array([.83,.825,.79])+grain[:,:,None]*.055-joints[:,:,None]*.17-pores[:,:,None]
    floor=np.array([.43,.18,.13])+grain[:,:,None]*.035
    report={}
    for name,a in [('Wall_Block',wall),('Wainscot',wain),('Ceiling',ceil),('SportsFloor',floor)]:
        arr=np.uint8(np.clip(a,0,1)*255)
        arr[:,-1]=arr[:,0];arr[-1]=arr[0]  # identical opposite edge samples
        path=ROOT/'export/textures'/f'T_{name}.png';Image.fromarray(arr,'RGB').save(path)
        Image.fromarray(np.tile(arr,(3,3,1)),'RGB').save(ROOT/'review'/f'T_{name}_3x3.png')
        report[path.name]={'size':[512,512],'bytes':path.stat().st_size,'edge_max_channel_delta':int(max(np.abs(arr[:,0].astype(int)-arr[:,-1]).max(),np.abs(arr[0].astype(int)-arr[-1]).max()))}
    (ROOT/'review/texture_report.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
if __name__=='__main__':main()
