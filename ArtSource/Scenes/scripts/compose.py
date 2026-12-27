"""ART-033: puts a people layer on the hall with light rays. python3 compose.py  -> Assets/Trainoro/Resources/UI/Scenes/*.jpg"""
import os, numpy as np
from PIL import Image, ImageFilter
HERE = os.path.dirname(os.path.abspath(__file__)); EX = os.path.join(HERE, '../export'); OUT = os.path.join(HERE, '../../../Assets/Trainoro/Resources/UI/Scenes'); os.makedirs(OUT, exist_ok=True)
W, H = 1600, 800

def rays(cx, cy, n, warm):
    y, x = np.mgrid[0:H, 0:W].astype(np.float32); a = np.arctan2(y - cy, x - cx); r = np.hypot(x - cx, y - cy) / W
    s = np.clip(np.sin(a * n) * 6, -1, 1) * .5 + .5; fall = np.clip(1.15 - r * 1.25, 0, 1)
    glow = np.exp(-(r / .30) ** 2)
    return s[..., None] * fall[..., None] * np.array(warm) * .62 + glow[..., None] * (s[..., None] * .85 + .15) * np.array(warm) * .55

def scene(people, out, warm=(1, .66, .14), cy=.46, foot=.80, width=W):
    hall = Image.open(f'{EX}/hall.png').convert('RGB').resize((1600, 900)).crop((0, 40, W, 40 + H)).filter(ImageFilter.GaussianBlur(5))
    lum = np.asarray(hall.convert('L'), np.float32)[..., None] / 255
    bg = np.array([.05, .17, .50]) * (.45 + 1.5 * lum)                                                     # the hall in club blue
    r = np.clip(rays(W / 2, H * cy, 14, (1, 1, 1))[..., :1], 0, 1) ** .8; bg = bg * (1 - r) + np.array(warm) * r * (.85 + .3 * lum)
    p = Image.open(f'{EX}/{people}.png').convert('RGBA').resize((W, H), Image.LANCZOS); al = p.getchannel('A')
    halo = np.asarray(al.filter(ImageFilter.GaussianBlur(22)), np.float32)[..., None] / 255
    bg = bg * (1 - halo * .55) + np.array([.02, .05, .16]) * halo * .55                                     # a soft dark edge keeps the people clear of the rays
    a = np.asarray(al, np.float32)[..., None] / 255; rgb = np.asarray(p.convert('RGB'), np.float32) / 255
    im = bg * (1 - a) + rgb * a
    y = np.linspace(0, 1, H)[:, None, None]; low = np.clip((y - .62) / .38, 0, 1) ** 1.2 * foot                # dark foot for the lettering and the button
    im = im * (1 - low) + np.array([.02, .05, .17]) * low
    Image.fromarray((np.clip(im, 0, 1) * 255).astype(np.uint8)).resize((width, width // 2), Image.LANCZOS).save(f'{OUT}/{out}.jpg', quality=93)

def header(name):
    """A strip for the top of a window: the people layer (4 : 1) in the middle of a wider picture."""
    w, h = 1500, 260; y, x = np.mgrid[0:h, 0:w].astype(np.float32); a = np.arctan2(y - h * .55, x - w / 2); s = np.clip(np.sin(a * 16) * 8, -1, 1)[..., None] * .5 + .5
    bg = np.array([.05, .20, .62]) * (1 - s) + np.array([.10, .34, .88]) * s; g = np.exp(-(np.hypot((x - w / 2) / 420, (y - h * .55) / 170)) ** 2)[..., None]; bg = bg * (1 - .55 * g) + np.array([1, .70, .18]) * .55 * g
    im = Image.fromarray((np.clip(bg, 0, 1) * 255).astype(np.uint8)).convert('RGBA'); p = Image.open(f'{EX}/{name}.png').convert('RGBA').resize((h * 4, h), Image.LANCZOS); q = Image.new('RGBA', (w, h)); q.paste(p, ((w - h * 4) // 2, 0)); p = q
    sh = Image.new('RGBA', (w, h), (4, 12, 40, 0)); sh.putalpha(p.getchannel('A').filter(ImageFilter.GaussianBlur(10)).point(lambda v: v // 2)); im.alpha_composite(sh); im.alpha_composite(p); im.convert('RGB').resize((1200, 208), Image.LANCZOS).save(f'{OUT}/{name}.jpg', quality=93)

if __name__ == '__main__':
    scene('win_people', 'win')
    GOLD, COOL, GREEN, RED = (1, .66, .14), (.30, .52, .95), (.45, .85, .30), (.72, .26, .30)
    scene('lose', 'lose', COOL); scene('trophy', 'trophy')                                                # full screen
    for n, c in (('promotion', GREEN), ('relegation', RED), ('season', GOLD), ('club', GOLD), ('player', COOL)): scene(n, n, c, foot=.35, width=1200)   # photos of the newspaper
    for n, c in (('people', GOLD), ('things', COOL), ('injury', COOL), ('press', GOLD), ('rivals', RED), ('quarrel', COOL)): scene(n, 'letter_' + n, c, foot=.25, width=1000)
    header('delivery')
    Image.open(f'{EX}/desk.png').convert('RGB').save(f'{OUT}/desk.jpg', quality=92)
