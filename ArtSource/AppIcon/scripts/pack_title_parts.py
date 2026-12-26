"""Crops the title parts and packs them into one texture for the start screen. python3 pack_title_parts.py PARTS_DIR OUT.png
Prints each part's place in the texture (pixels, from the bottom left) and its centre in the title (dp, from the title's centre)."""
import sys, os
from PIL import Image
src, out = sys.argv[1:]; names = ['table', 'tennis'] + ['big%d' % i for i in range(6)]; W, H, PAD = 1024, 256, 4
ims = {n: Image.open(os.path.join(src, n + '.png')).convert('RGBA') for n in names}; size = ims['table'].width; k = size / 108
box = {n: i.getchannel('A').point(lambda a: 255 if a > 3 else 0).getbbox() for n, i in ims.items()}
L, T, R, B = min(b[0] for b in box.values()), min(b[1] for b in box.values()), max(b[2] for b in box.values()), max(b[3] for b in box.values())
print('title %.2f x %.2f dp' % ((R - L) / k, (B - T) / k))
at = Image.new('RGBA', (W, H)); x = y = PAD; row = 0
for n in names:
    b = box[n]; w, h = b[2] - b[0], b[3] - b[1]
    if x + w + PAD > W: x = PAD; y += row + PAD; row = 0
    assert y + h + PAD <= H, 'texture too small'
    at.paste(ims[n].crop(b), (x, y))
    print('new Part(%d, %d, %d, %d, %.2ff, %.2ff), // %s' % (x, H - y - h, w, h, ((b[0] + b[2]) - (L + R)) / 2 / k, ((T + B) - (b[1] + b[3])) / 2 / k, n))
    x += w + PAD; row = max(row, h)
at.save(out)
