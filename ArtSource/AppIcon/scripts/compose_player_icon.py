"""python3 compose_player_icon.py PLAYER.png HALL.png TITLE.png : Android layers, store picture (export/) and a preview (review/sheet_player.png)."""
import sys, os
from PIL import Image, ImageDraw, ImageFilter
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); L = Image.LANCZOS
fg = Image.open(sys.argv[1]).convert('RGBA'); bg = Image.open(sys.argv[2]).convert('RGBA'); N = fg.width; bg = bg.resize((N, N), L)
m = Image.new('L', (108, 108)); ImageDraw.Draw(m).ellipse((12, 8, 96, 50), fill=205); bg.alpha_composite(Image.merge('RGBA', [Image.new('L', (N, N), v) for v in (6, 16, 58)] + [m.filter(ImageFilter.GaussianBlur(9)).resize((N, N), Image.BICUBIC)]))  # calm behind the title
s = Image.new('RGBA', (N, N)); s.paste((4, 10, 36, 255), (0, 0), fg.getchannel('A').filter(ImageFilter.GaussianBlur(N / 45)).point(lambda v: int(v * .6)))  # dark edge: player off the hall
s.alpha_composite(fg)
ti = Image.open(sys.argv[3]).convert('RGBA').resize((N, N), L); fg = Image.new('RGBA', (N, N)); fg.paste((4, 10, 36, 255), (0, round(N / 130)), ti.getchannel('A').filter(ImageFilter.GaussianBlur(N / 110)).point(lambda v: int(v * .7)))
fg.alpha_composite(ti); fg.alpha_composite(s); A = bg.copy(); A.alpha_composite(fg)   # hall, title, player
fg.resize((432, 432), L).save(f'{root}/export/icon_foreground_player_432.png'); bg.convert('RGB').resize((432, 432), L).save(f'{root}/export/icon_background_hall_432.png')
c = N * .62; x, y = (N - c) / 2, (N - c) / 2 - N * .005
st = A.convert('RGB').crop((round(x), round(y), round(x + c), round(y + c))).resize((512, 512), L); st.save(f'{root}/export/icon_store_player_512.png')
def cut(shape, px):  # a launcher shows the middle 72 of 108 dp
    k = round(N / 6); im = A.crop((k, k, N - k, N - k)).resize((px * 4, px * 4), L); m = Image.new('L', im.size); d = ImageDraw.Draw(m); q = (0, 0, px * 4 - 1, px * 4 - 1)
    d.ellipse(q, fill=255) if shape == 'circle' else d.rounded_rectangle(q, px, fill=255); im.putalpha(m); return im.resize((px, px), L)
o = Image.new('RGB', (1500, 550), (236, 238, 242)); o.paste(st, (20, 19)); X = 550
for shape in ('circle', 'square'):
    for px in (260, 96, 48): q = cut(shape, px); o.paste(q, (X, 19 + (260 - px) // 2), q); X += px + 14
ImageDraw.Draw(o).rectangle((550, 310, 1480, 530), fill=(24, 27, 34)); X = 580
for px in (180, 144, 96, 72, 48): q = cut('square', px); o.paste(q, (X, 420 - px // 2), q); X += px + 40
o.save(f'{root}/review/sheet_player.png')
