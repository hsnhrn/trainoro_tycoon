"""Clone unprinted fabric over CC0 outfit branding, preserving original assets."""
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

SOURCE = Path("/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/makehuman_system_assets_cc0/clothes")
DEST = Path(__file__).resolve().parents[1] / "textures/clean"
# Coordinates in a 300 px reference layout. Each patch clones a nearby plain
# region at native resolution with Poisson blending for continuous illumination.
PATCHES = {
    "female_casualsuit01": [(211, 45, 261, 94, 62, 45)],
    "female_casualsuit02": [(211, 45, 261, 94, 62, 45)],
    "male_casualsuit04": [(145, 24, 189, 76, 37, 24)],
    "male_casualsuit06": [(57, 29, 94, 54, 18, 55), (125, 30, 190, 63, 125, 83), (218, 44, 228, 56, 234, 65)],
}
# Credits/photo are outside garment islands. Copy clean background over them.
ERASE = {
    "female_casualsuit01": [(248, 286, 300, 300)],
    "female_casualsuit02": [(249, 286, 300, 300), (225, 118, 247, 141)],
    "male_casualsuit04": [(251, 285, 300, 300)],
    "male_casualsuit06": [(249, 286, 300, 300)],
    "male_casualsuit05": [(249, 0, 300, 12)],
}


def run():
    DEST.mkdir(parents=True, exist_ok=True)
    for name in ERASE:
        original = Image.open(SOURCE / name / (name + "_diffuse.png")).convert("RGBA")
        rgba = np.array(original)
        rgb = np.ascontiguousarray(rgba[:, :, :3])
        scale = original.width / 300
        for patch in PATCHES.get(name, []):
            x0, y0, x1, y1, sx, sy = [round(v * scale) for v in patch]
            w, h = x1-x0, y1-y0
            donor = rgb[sy:sy+h, sx:sx+w].copy()
            mask = np.full((h, w), 255, np.uint8)
            rgb = cv2.seamlessClone(donor, rgb, mask, (x0+w//2, y0+h//2), cv2.NORMAL_CLONE)
        for box in ERASE[name]:
            x0,y0,x1,y1 = [round(v*scale) for v in box]
            rgb[y0:y1,x0:x1] = rgb[round(150*scale),round(295*scale)]
        rgba[:, :, :3] = rgb
        target = DEST / (name + "_diffuse.png")
        Image.fromarray(rgba).save(target)
        print(target)


if __name__ == "__main__":
    run()
