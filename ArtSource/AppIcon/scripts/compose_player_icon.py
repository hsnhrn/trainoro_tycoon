"""python3 compose_player_icon.py PLAYER.png HALL.png : Android layers, store picture (export/) and a preview (review/sheet_player.png)."""
import sys, os
from PIL import Image, ImageDraw, ImageFilter
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); L = Image.LANCZOS
fg = Image.open(sys.argv[1]).convert('RGBA'); bg = Image.open(sys.argv[2]).convert('RGBA'); N = fg.width; bg = bg.resize((N, N), L)
s = Image.new('RGBA', (N, N)); s.paste((4, 10, 36, 255), (0, 0), fg.getchannel('A').filter(ImageFilter.GaussianBlur(N / 45)).point(lambda v: int(v * .6)))  # dark edge: player off the hall
s.alpha_composite(fg); fg = s; A = bg.copy(); A.alpha_composite(fg)
fg.resize((432, 432), L).save(f'{root}/export/icon_foreground_player_432.png'); bg.convert('RGB').resize((432, 432), L).save(f'{root}/export/icon_background_hall_432.png')
c = N * .68; x, y = (N - c) / 2, (N - c) / 2 + N * .03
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
