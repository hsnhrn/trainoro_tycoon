"""Store screenshots, 1920 x 1080: a caption above a picture taken in the release build (captures/, 2340 x 1080 phone screen)."""
import os
from PIL import Image, ImageDraw, ImageFont
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); L = Image.LANCZOS; W, H, BAR = 1920, 1080, 194
font = ImageFont.truetype(os.path.join(root, '../../Assets/Trainoro/Fonts/NotoSans/NotoSans-Bold.ttf'), 76)
HUD = (60, 158, 60 + 1998, 158 + 922)   # without the top bar and side buttons
SHOTS = [('hall', 'Build a table tennis palace', None), ('match', 'Lead your team on match day', None), ('youth', 'Raise your own young stars', (150, 240, 1970, 1080)),
         ('walk', 'Walk through your own hall', (60, 290, 1772, 1080)), ('coach', 'Coach your players at the table', HUD),
         ('map', 'Buy clubs across the region', None), ('shop', 'Tables, rooms and furniture', None), ('league', 'Climb four divisions', None)]   # 8 = the store's limit
sheet = Image.new('RGB', (1920, (len(SHOTS) + 2) // 3 * 360))
for i, (name, text, box) in enumerate(SHOTS):
    im = Image.open(f'{root}/captures/{name}.png').convert('RGB'); im = im.crop(box) if box else im
    o = Image.new('RGB', (W, H)); d = ImageDraw.Draw(o)
    for y in range(BAR): t = y / BAR; d.line((0, y, W, y), fill=(round(12 + 10 * t), round(28 + 26 * t), round(78 + 52 * t)))
    d.text((W / 2, BAR / 2 - 4), text, font=font, fill=(255, 255, 255), anchor='mm', stroke_width=5, stroke_fill=(4, 10, 36))
    o.paste(im.resize((W, H - BAR), L), (0, BAR)); d.rectangle((0, BAR - 8, W, BAR - 1), fill=(255, 150, 30))
    o.save(f'{root}/export/screenshot_{i + 1}_{name}.png'); sheet.paste(o.resize((640, 360), L), (i % 3 * 640, i // 3 * 360))
os.makedirs(root + '/review', exist_ok=True); sheet.save(f'{root}/review/screenshots.png')
