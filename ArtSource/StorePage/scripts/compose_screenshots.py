"""Store screenshots, 1920 x 1080: a caption in the game's arcade lettering above a picture of the game (captures/, 2340 x 1080)."""
import glob, math, os
from PIL import Image, ImageDraw, ImageFilter, ImageFont
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); L = Image.LANCZOS; W, H, BAR, Q = 1920, 1080, 194, 2
font = ImageFont.truetype(os.path.join(root, '../../Assets/Trainoro/Fonts/NotoSans/NotoSans-Bold.ttf'), 84 * Q)
SHOTS = [('first', 'Start small, dream big', 'Klein anfangen, groß träumen'), ('hall', 'Build a table tennis palace', 'Bau einen Tischtennis-Palast'),
         ('trophy', 'Win the big trophies', 'Gewinne die großen Pokale'), ('edit', 'Design your own hall', 'Gestalte deine eigene Halle'),
         ('match', 'Lead your team live', 'Führe dein Team live'), ('walk', 'Walk through your own club', 'Geh durch deinen eigenen Verein'),
         ('shop', 'Unlock 95 items for your club', '95 Teile für deinen Verein'), ('map', 'Buy clubs across the region', 'Kaufe Vereine in der ganzen Region')]   # 8 = the store's limit


def bar(text):
    """Blue with rays, an orange edge below; letters like the game's Title3D: dark edge, orange side, gold front."""
    w, h = W * Q, BAR * Q
    o = Image.new('RGB', (w, h)); d = ImageDraw.Draw(o)
    for y in range(h):
        t = y / h; d.line((0, y, w, y), fill=(round(20 + 14 * t), round(66 + 34 * t), round(176 + 44 * t)))
    rays = Image.new('L', (w, h), 0); r = ImageDraw.Draw(rays); cx, cy = w / 2, h * 0.55
    for i in range(0, 48, 2):
        a, b = (math.tau * (i + k) / 48 for k in (0, 1)); r.polygon([(cx, cy), (cx + 2 * w * math.cos(a), cy + 2 * w * math.sin(a)), (cx + 2 * w * math.cos(b), cy + 2 * w * math.sin(b))], fill=46)
    o.paste((110, 190, 255), mask=rays); d = ImageDraw.Draw(o)
    x, y, e = w / 2, h / 2 - 8 * Q, 9 * Q
    d.text((x, y + 9 * Q), text, font=font, fill=(8, 18, 51), anchor='mm', stroke_width=e, stroke_fill=(8, 18, 51))
    d.text((x, y), text, font=font, fill=(8, 18, 51), anchor='mm', stroke_width=e, stroke_fill=(8, 18, 51))
    d.text((x, y + 5 * Q), text, font=font, fill=(184, 56, 5), anchor='mm')
    face = Image.new('L', (w, h), 0); ImageDraw.Draw(face).text((x, y), text, font=font, fill=255, anchor='mm')
    top, low = (y - 34 * Q), (y + 32 * Q); gold = Image.new('RGB', (w, h)); g = ImageDraw.Draw(gold)
    for k in range(h):
        t = min(1, max(0, (k - top) / (low - top))); g.line((0, k, w, k), fill=(255, round(237 - 84 * t), round(107 - 81 * t)))
    o.paste(gold, mask=face)
    d = ImageDraw.Draw(o); d.rectangle((0, h - 9 * Q, w, h), fill=(255, 150, 30)); d.rectangle((0, h - 11 * Q, w, h - 9 * Q), fill=(8, 18, 51))
    return o.resize((W, BAR), L)


os.makedirs(root + '/review', exist_ok=True)
for k, sub in enumerate(('', '/de')):   # English, German
    os.makedirs(f'{root}/export{sub}', exist_ok=True)
    for old in glob.glob(f'{root}/export{sub}/screenshot_*.png'): os.remove(old)
    sheet = Image.new('RGB', (1920, (len(SHOTS) + 2) // 3 * 360))
    for i, shot in enumerate(SHOTS):
        im = Image.open(f'{root}/captures{sub}/{shot[0]}.png').convert('RGB')
        o = Image.new('RGB', (W, H)); o.paste(im.resize((W, H - BAR), L), (0, BAR)); o.paste(bar(shot[1 + k]), (0, 0))
        o.save(f'{root}/export{sub}/screenshot_{i + 1}_{shot[0]}.png'); sheet.paste(o.resize((640, 360), L), (i % 3 * 640, i // 3 * 360))
    sheet.save(f'{root}/review/screenshots{sub.replace("/", "_")}.png')
