"""Google Play feature graphic, 1024 x 500, no transparency. python3 compose_banner.py PLAYER.png HALL_2048x1000.png TITLE.png
Layers: ../../AppIcon/scripts (build_player_icon.py man player / hall with a height, build_title.py still).
"compose_banner.py line" only lays "powered by Trainoro" (BRAND-001) on a finished banner that has none yet."""
import sys, os
from PIL import Image, ImageDraw, ImageFilter
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); L = Image.LANCZOS; W, H = 2048, 1000
def line(out):
    im = Image.open(f'{root}/../ClubItems/barriers/powered_by.png').convert('RGBA'); k = out.width / 1024; w = round(250 * k); im = im.resize((w, round(im.height * w / im.width)), L); x, y = round(150 * k), round(341 * k)
    f = Image.new('L', out.size); f.paste(im.getchannel('A'), (x, y + round(5 * k))); out.paste((4, 10, 36), (0, 0), f.filter(ImageFilter.GaussianBlur(7 * k)).point(lambda v: int(v * .7))); out.paste(im, (x, y), im); return out
if sys.argv[1] == 'line': p = f'{root}/export/feature_graphic_1024x500.png'; line(Image.open(p).convert('RGB')).save(p); sys.exit()
player, hall, title = (Image.open(p).convert('RGBA') for p in sys.argv[1:])
out = hall.resize((W, H), L)
def shade(shape, blur, strength):
    m = Image.new('L', (W, H)); ImageDraw.Draw(m).ellipse(shape, fill=strength); out.paste((6, 16, 58, 255), (0, 0), m.filter(ImageFilter.GaussianBlur(blur)))
def put(im, box, size, blur, dark, drop=0):
    im = im.crop(im.getbbox()); im = im.resize((round(im.width * size / im.width), round(im.height * size / im.width)), L); f = Image.new('L', (W, H)); f.paste(im.getchannel('A'), (box[0], box[1] + drop))
    out.paste((4, 10, 36, 255), (0, 0), f.filter(ImageFilter.GaussianBlur(blur)).point(lambda v: int(v * dark))); lay = Image.new('RGBA', (W, H)); lay.paste(im, box); out.alpha_composite(lay)
shade((20, 180, 1130, 820), 110, 190)
put(title, (70, 270), 960, 18, .75, 16)
w = 1060; b = player.getbbox(); put(player, (W - w + 110, H - round((b[3] - b[1]) * w / (b[2] - b[0])) + 12), w, 26, .6)
line(out.convert('RGB')).resize((1024, 500), L).save(f'{root}/export/feature_graphic_1024x500.png')
