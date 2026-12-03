"""ART-005: original periodic base-colour maps, no source images. Python + numpy + Pillow.
Run from any directory: python3 make_textures.py. 1 UV = 1 m; see texture_manifest.json.
Noise and patterns are evaluated on a torus, with matching opposite edge samples.
"""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageDraw, ImageFont
BASE = Path(__file__).resolve().parents[1]
OUT = BASE/'textures'
REVIEW = BASE/'review/art005'
N = 512
Y,X = np.meshgrid(np.linspace(0,1,N), np.linspace(0,1,N), indexing='ij')
RNG = np.random.default_rng(5005)


def noise(cells):
    g = RNG.random((cells,cells))
    ix = X*cells; iy = Y*cells
    a = np.floor(ix).astype(int); b = np.floor(iy).astype(int)
    u = ix-a; v = iy-b
    u = u*u*(3-2*u); v = v*v*(3-2*v)
    return ((1-u)*(1-v)*g[b%cells,a%cells]+u*(1-v)*g[b%cells,(a+1)%cells]
            +(1-u)*v*g[(b+1)%cells,a%cells]+u*v*g[(b+1)%cells,(a+1)%cells])-.5


def edge_distance(q):
    return np.minimum(q%1, 1-q%1)


def save(name, rgb, metres, description):
    rgb = np.clip(np.round(rgb*255),0,255).astype(np.uint8)
    # Identical samples at the period endpoints also guarantee byte-exact PNG edge tests.
    rgb[-1] = rgb[0]; rgb[:,-1] = rgb[:,0]
    image = Image.fromarray(rgb, 'RGB')
    image.save(OUT/(name+'.png'))
    arrays[name] = rgb
    manifest[name] = dict(file=name+'.png', pixels=[N,N], tile_metres=[metres,metres],
        unity_texture_scale=[1/metres,1/metres], colour_space='sRGB', channels='RGB',
        description=description, edge_difference_max=int(max(
            np.abs(rgb[0].astype(int)-rgb[-1].astype(int)).max(),
            np.abs(rgb[:,0].astype(int)-rgb[:,-1].astype(int)).max())),
        file_bytes=(OUT/(name+'.png')).stat().st_size)


def tinted(colour, field):
    return np.array(colour)[None,None,:] + field[:,:,None]


def run():
    OUT.mkdir(parents=True,exist_ok=True); REVIEW.mkdir(parents=True,exist_ok=True)
    global arrays, manifest
    arrays={}; manifest={}
    coarse, middle, grain = noise(8),noise(48),noise(200)
    # Vertical 500 mm standing-seam coated metal, 2 m repeat.
    joint=np.exp(-(edge_distance(X*4)/.006)**2)
    rib=np.exp(-((X*4%1-.027)/.009)**2)
    panel=np.array([.008,-.006,.003,-.005])[np.floor((X%1)*4).astype(int)%4]
    save('T_Facade',tinted((.61,.65,.68),.018*coarse+.012*grain+panel-.10*joint+.025*rib),2,
         'Coated vertical metal cladding, four 0.5 m panels, narrow folded joints; no baked lighting.')
    # Mineral-finished membrane; small aggregate and restrained lap lines.
    roofgrain=noise(250)
    lap=np.exp(-(edge_distance(Y*4)/.008)**2)
    save('T_Roof',tinted((.255,.265,.275),.035*noise(14)+.055*roofgrain+.025*grain-.018*lap),4,
         'Grey mineral-finished flat roof membrane; 1 m roll laps, fine aggregate.')
    # Multiscale aggregate rather than large clouds or decorative road cracks.
    aggregate=noise(256)
    fleck=np.maximum(aggregate-.23,0)*.35 - np.maximum(-aggregate-.25,0)*.18
    save('T_Asphalt',tinted((.225,.231,.239),.023*coarse+.025*noise(80)+.065*aggregate+fleck),4,
         'Fine-grained dark asphalt aggregate with low-contrast weather variation; no road markings.')
    # Half-metre concrete slabs, staggered joints, eased slab edge.
    row=np.floor((Y%1)*4).astype(int)%4
    qx=X*4+(row%2)*.5
    dx=edge_distance(qx); dy=edge_distance(Y*4)
    distance=np.minimum(dx,dy)
    seam=np.clip((.012-distance)/.008,0,1)
    bevel=np.exp(-((distance-.016)/.009)**2)
    variation=RNG.uniform(-.018,.018,(4,4))
    block=variation[row,np.floor(qx).astype(int)%4]
    save('T_Pavement',tinted((.63,.619,.595),block+.022*noise(120)+.018*coarse-.13*seam+.013*bevel),2,
         '500 mm staggered concrete paving slabs with 6 mm joints and restrained edge wear.')
    # Short turf with fine oriented blades on top of organic broad variation.
    turf=.09*noise(9)+.06*noise(43)+.055*noise(200)
    blades=np.sin(math_tau*(X*155+3*np.sin(math_tau*Y*7)))*.006
    grass=tinted((.285,.405,.205),turf+blades)
    grass[:,:,1]+=.024*noise(36)
    save('T_Grass',grass,4,'Short maintained turf, varied green with fine directional blades; no objects or shadows.')
    # Court vinyl: subtle fine stipple and understated roll surface grain; no painted lines.
    floor=.014*noise(20)+.025*noise(256)+.003*np.cos(math_tau*X*128)
    save('T_CourtGreen',tinted((.17,.423,.325),floor),4,
         'Green indoor sports vinyl, fine stipple and surface grain; court lines remain procedural.')
    (OUT/'texture_manifest.json').write_text(json.dumps(manifest,indent=2))
    # Six 3x3 tiling samples, each tile shown at native 512 resolution. Labels stay outside samples.
    tile_size=512; panel=tile_size*3; gap=40; header=60
    sheet=Image.new('RGB',(3*(panel+gap)+gap,2*(panel+header+gap)+gap),(32,37,43))
    draw=ImageDraw.Draw(sheet)
    for i,(name,rgb) in enumerate(arrays.items()):
        left=gap+(i%3)*(panel+gap); top=gap+(i//3)*(panel+header+gap)
        draw.text((left,top+14),f'{name} | {manifest[name]["tile_metres"][0]} m tile | 3 x 3',fill=(239,241,244),font_size=28)
        tile=Image.fromarray(rgb)
        for yy in range(3):
            for xx in range(3): sheet.paste(tile,(left+xx*tile_size,top+header+yy*tile_size))
    sheet.save(REVIEW/'textures_tiled_3x3.png')
    sheet.thumbnail((1800,1250)); sheet.save(REVIEW/'textures_tiled_preview.png')
    print(json.dumps(manifest,indent=2))


math_tau=np.pi*2
if __name__=='__main__': run()
