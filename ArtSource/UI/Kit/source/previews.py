"""Review sheets and a mock HUD over the supplied in-game capture."""

from functools import lru_cache

from PIL import Image, ImageDraw, ImageFont
from fontTools.ttLib import TTFont

from font_assets import FACES

PANEL = "#12171F"
BLUE = "#2E73E0"
DARK = "#333B4D"
ORANGE = "#FF9426"
GREEN = "#73E680"
RED = "#FF6661"
GOLD = "#FFD659"
MUTED = "#B3BDCC"
WHITE = "#FFFFFF"
SHEET = "#171D27"
THEMES = (BLUE, DARK, PANEL)
STRINGS = (
    "TTC HEGNACH", "$1,929,908", "−$24 / day", "Day 6492", "PLAY with Elif",
    "Meet Elif at the free table · CANCEL",
    "Too late: no stroke chosen before the ball arrived.",
)


def split_edges(start, stop, first, last):
    if start + first == stop - last:
        # Circles and capsules have no center source strip on their short axis.
        # Stretch a copy of the straight seam pixel into the destination strip.
        return ((start, start + first), (start + first - 1, start + first),
                (stop - last, stop))
    return ((start, start + first), (start + first, stop - last), (stop - last, stop))


def sliced(sprite, size, border):
    left, bottom, right, top = border
    width, height = size
    if width < left + right or height < top + bottom:
        raise ValueError(f"{size} is smaller than the fixed strips for {border}.")
    source_x = split_edges(0, sprite.width, left, right)
    source_y = split_edges(0, sprite.height, top, bottom)
    target_x = ((0, left), (left, width - right), (width - right, width))
    target_y = ((0, top), (top, height - bottom), (height - bottom, height))
    target = Image.new("L", size)
    alpha = sprite.getchannel("A")
    for (sx0, sx1), (tx0, tx1) in zip(source_x, target_x):
        for (sy0, sy1), (ty0, ty1) in zip(source_y, target_y):
            if tx0 == tx1 or ty0 == ty1:
                continue
            patch = alpha.crop((sx0, sy0, sx1, sy1))
            shape = (tx1 - tx0, ty1 - ty0)
            if patch.size != shape:
                patch = patch.resize(shape, Image.Resampling.BILINEAR)
            target.paste(patch, (tx0, ty0))
    return target


class Canvas:
    def __init__(self, path, size, background):
        self.font_dir = path
        self.image = Image.new("RGB", size, background)
        self.draw = ImageDraw.Draw(self.image)

    @lru_cache(maxsize=40)
    def face(self, size, weight):
        return ImageFont.truetype(str(self.font_dir / f"NotoSans-{weight}.ttf"), size)

    @lru_cache(maxsize=3)
    def character_map(self, weight):
        with TTFont(self.font_dir / f"NotoSans-{weight}.ttf") as font:
            return set(font.getBestCmap())

    def label(self, x, y, value, size=18, weight="Regular", fill=WHITE, anchor="lt"):
        if missing := set(map(ord, value)) - self.character_map(weight):
            raise ValueError(f"{weight} is missing characters {sorted(missing)} in {value!r}.")
        self.draw.text((x, y), value, font=self.face(size, weight), fill=fill, anchor=anchor)

    def put(self, xy, alpha, color):
        x, y = xy
        self.image.paste(color, (x, y, x + alpha.width, y + alpha.height), alpha)

    def icon(self, image, x, y, size, tint=None):
        if image.size != (size, size):
            image = image.resize((size, size), Image.Resampling.LANCZOS)
        if tint:
            self.put((x, y), image.getchannel("A"), tint)
        else:
            self.image.paste(image, (x, y), image)

    def save(self, path):
        self.image.save(path, optimize=True)
        return path, self.image.size


def add_frame(canvas, sprites, specs, name, xy, size, tint, opacity=1):
    alpha = sliced(sprites[name], size, specs[name][3])
    if opacity != 1:
        alpha = alpha.point(lambda value: round(value * opacity))
    canvas.put(xy, alpha, tint)


def frames_sheet(kit, frames, specs):
    canvas = Canvas(kit / "font", (1752, 1630), "#686E73")
    canvas.label(28, 22, "9-slice frames", 30, "Bold")
    canvas.label(1724, 33, "ART-019  /  TRAINORO TTC", 15, "Medium", anchor="rt")
    tints = (PANEL, PANEL, DARK, BLUE, MUTED, ORANGE, DARK, PANEL, DARK, GREEN,
             PANEL, "#000000", MUTED, GOLD)
    for position, (name, spec) in enumerate(specs.items()):
        row, column = divmod(position, 2)
        x, y = 28 + column * 856, 75 + row * 221
        canvas.label(x, y, f"{name}.png", 22, "Bold")
        canvas.label(x + 810, y + 5, "  /  ".join(str(value) for value in spec[3]),
                     16, "Medium", anchor="rt")
        left, bottom, right, top = spec[3]
        short = max(40, top + bottom)
        narrow = max(70, left + right)
        if name == "divider":
            sizes = ((54, 2), (266, 2), (100, 8))
        else:
            sizes = ((narrow, short), (266, short), (max(112, narrow), max(146, short + 30)))
        for x_center, (width, height), title in zip((86, 346, 662), sizes, ("Small", "Wide", "Tall")):
            canvas.label(x + x_center, y + 43, f"{title}  {width} × {height}", 15,
                         "Medium", anchor="mt")
            add_frame(canvas, frames, specs, name,
                      (x + x_center - width // 2, y + 132 - height // 2),
                      (width, height), tints[position])
        canvas.draw.line((x, y + 215, x + 810, y + 215), fill="#868C8F")
    return canvas.save(kit / "review" / "frames_sheet.png")


def icons_sheet(kit, icons):
    canvas = Canvas(kit / "font", (1696, 3040), SHEET)
    canvas.label(24, 21, "UI icons", 32, "Bold")
    canvas.label(24, 65, "128 px and 32 px   /   Button blue · Button dark · Panel", 18,
                 "Regular", MUTED)
    for index, (name, image) in enumerate(icons.items()):
        row, column = divmod(index, 4)
        x, y = 24 + column * 416, 105 + row * 194
        canvas.label(x, y, name, 16, "Medium")
        for theme_index, theme in enumerate(THEMES):
            cx = x + theme_index * 130
            canvas.draw.rectangle((cx, y + 26, cx + 127, y + 189), fill=theme)
            canvas.icon(image, cx, y + 26, 128)
            canvas.icon(image, cx + 48, y + 154, 32)
    return canvas.save(kit / "review" / "icons_sheet.png")


def wrap_words(text, width, font):
    lines = []
    line = ""
    for word in text.split():
        trial = f"{line} {word}" if line else word
        if line and font.getlength(trial) > width:
            lines.append(line)
            line = word
        else:
            line = trial
    return [*lines, line]


def specimen(kit):
    canvas = Canvas(kit / "font", (1900, 1740), PANEL)
    canvas.label(30, 26, "Noto Sans", 36, "Bold")
    for column, weight in enumerate(FACES):
        x = 30 + column * 618
        canvas.label(x, 89, weight, 25, weight, MUTED)
        for size, y in ((18, 131), (24, 375), (32, 673), (48, 1053)):
            face = canvas.face(size, weight)
            canvas.draw.line((x, y, x + 575, y), fill=DARK)
            canvas.label(x, y + 11, f"{size} px", 16, "Medium", ORANGE)
            line_y = y + 44
            for index, string in enumerate(STRINGS):
                tint = GOLD if index == 1 else RED if index == 2 else WHITE
                for line in wrap_words(string, 575, face):
                    if line_y + size >= canvas.image.height:
                        raise ValueError(f"{weight} specimen text extends past the canvas.")
                    canvas.label(x, line_y, line, size, weight, tint)
                    line_y += round(size * 1.16)
                line_y += 4
    return canvas.save(kit / "font" / "specimen.png")


class HUD(Canvas):
    def __init__(self, kit, frames, specs, icons):
        super().__init__(kit / "font", (1920, 1080), PANEL)
        self.frames = frames
        self.specs = specs
        self.icons = icons

    def sprite(self, name, x, y, width, height, tint, opacity=1):
        add_frame(self, self.frames, self.specs, name, (x, y), (width, height), tint, opacity)

    def glyph(self, name, x, y, size=28, tint=None):
        self.icon(self.icons[name], x, y, size, tint)

    def button(self, x, y, width, height, icon, label="", *, tint=DARK, ink=WHITE,
               shape="button", size=22):
        self.sprite(shape, x, y, width, height, tint)
        icon_size = round(height * .68)
        if label:
            text_width = round(self.face(size, "Bold").getlength(label))
            gap = 7
            icon_x = x + (width - icon_size - gap - text_width) // 2
            label_x = icon_x + icon_size + gap
            self.label(label_x, y + height // 2, label, size, "Bold", ink, "lm")
        else:
            icon_x = x + (width - icon_size) // 2
        if icon:
            self.glyph(icon, icon_x, y + (height - icon_size) // 2, icon_size, ink)

    def meter(self, x, y, width, fraction, colour, height=24):
        self.sprite("bar_track", x, y, width, height, DARK)
        fill = min(width, max(24, round(width * fraction)))
        self.sprite("bar_fill", x, y, fill, height, colour)

    def panel(self, x, y, width, height):
        self.sprite("shadow", x - 32, y - 26, width + 64, height + 64, "#000000")
        self.sprite("panel", x, y, width, height, PANEL)


def top_bar(hud):
    hud.draw.rectangle((0, 0, 1920, 64), fill=PANEL)
    hud.label(23, 32, "TTC HEGNACH", 24, "Bold", WHITE, "lm")
    hud.glyph("money", 235, 16, 32, GOLD)
    hud.label(274, 32, "$1,929,908", 28, "Bold", GOLD, "lm")
    hud.glyph("income", 456, 18, 27, RED)
    hud.label(487, 32, "−$24 / day", 18, "Medium", RED, "lm")
    hud.glyph("calendar", 594, 17, 29, MUTED)
    hud.label(629, 32, "Day 6492", 21, "Bold", WHITE, "lm")
    hud.glyph("reputation", 733, 17, 29, GOLD)
    hud.label(768, 32, "57 National", 18, "Medium", GOLD, "lm")
    hud.meter(881, 20, 77, .28, ORANGE)
    for x, icon, label in ((974, "pause", ""), (1032, "play", "1×"),
                           (1123, "fast", "2×"), (1214, "faster", "4×")):
        selected = icon == "play"
        hud.button(x, 8, 50 if not label else 83, 48, icon, label, shape="pill",
                   tint=ORANGE if selected else DARK, ink=PANEL if selected else WHITE, size=18)
    for x, width, icon, label, colour in (
        (1312, 141, "settings", "SETTINGS", DARK), (1460, 130, "region", "REGION", BLUE),
        (1597, 103, "club", "CLUB", BLUE), (1707, 198, "hall", "Training Hall", BLUE),
    ):
        hud.button(x, 8, width, 48, icon, label, tint=colour, size=17)


def hall_panel(hud):
    x, y, width, height = 17, 125, 502, 943
    hud.panel(x, y, width, height)
    hud.sprite("panel_header", x, y, width, 96, "#1C2533")
    hud.glyph("hall", 36, 148, 34, WHITE)
    hud.label(80, 146, "Training Hall", 30, "Bold")
    hud.label(80, 187, "Level 5/5 · Elite Academy · 6 tables", 19, "Medium", MUTED)
    hud.button(449, 142, 49, 49, "close")
    hud.label(42, 235, "Home town", 18, "Medium", ORANGE)

    def row(y, text, value, tint=WHITE):
        hud.label(42, y, text, 19, "Regular", MUTED)
        hud.label(494, y, value, 19, "Bold", tint, "rt")

    row(270, "Members · optimal", "96 / 96")
    row(298, "Visitors · joined / left", "0 / +0 / −0")
    row(326, "Income (last day)", "$1,092")
    row(354, "Upkeep · maint. · wages", "−$200 / −$90 / −$357")
    row(382, "Net per day", "+$400", GREEN)
    hud.sprite("divider", 42, 413, 452, 2, DARK)
    hud.label(42, 432, "Happiness", 23, "Bold")
    for y, title, score, colour in ((475, "Members", 50, GOLD), (510, "Visitors", 49, ORANGE)):
        hud.label(42, y, title, 19, "Medium")
        hud.meter(188, y - 3, 246, score / 100, colour)
        hud.label(494, y, str(score), 19, "Bold", colour, "rt")
    row(551, "Space", "55 · 1 medium, 4 small", GOLD)
    row(580, "Separators", "93 · courts 27% enclosed", GOLD)
    row(609, "Comfort", "40 · 1 bench, 1 ball basket", ORANGE)
    row(638, "Member fee value", "100 · 57% below fair", GREEN)
    row(667, "Visitor price value", "100 · 53% below fair", GREEN)
    row(696, "Court time (waiting)", "100 · nobody waits", GREEN)
    hud.sprite("divider", 42, 730, 452, 2, DARK)

    for index, (title, value) in enumerate((("Member fee", "$10 / day"), ("Visit price", "$15 / visit"),
                                            ("Admit up to", "96"), ("Maint. staff", "2 · $80/day"))):
        cy = 746 + index * 49
        hud.label(42, cy + 21, title, 19, "Medium", WHITE, "lm")
        hud.button(255, cy, 40, 40, "minus")
        hud.sprite("field", 300, cy, 144, 40, "#212938")
        hud.label(372, cy + 19, value, 19, "Bold", WHITE, "mm")
        hud.button(449, cy, 40, 40, "plus")

    hud.label(42, 953, "Max level", 21, "Bold")
    hud.label(149, 956, "This hall is fully upgraded.", 18, fill=MUTED)
    hud.button(42, 992, 452, 53, "upgrade", "Upgrade", tint="#283955", ink=MUTED)


def hud_mock(kit, ui, repo, frames, specs, icons):
    hud = HUD(kit, frames, specs, icons)
    capture = Image.open(repo / "Captures" / "art017_card_icon.png").convert("RGB")
    capture = capture.resize(hud.image.size, Image.Resampling.LANCZOS)
    hud.image.paste(Image.blend(capture, Image.new("RGB", capture.size, PANEL), .38))
    # Suppress the old HUD beneath the translucent replacement panels.
    for box in ((25, 143, 500, 1047), (687, 74, 1226, 174),
                (610, 870, 1303, 1061), (1820, 316, 1886, 784)):
        patch = capture.crop(box)
        hud.image.paste(Image.blend(patch, Image.new("RGB", patch.size, PANEL), .88), box[:2])

    top_bar(hud)
    hall_panel(hud)
    hud.panel(659, 66, 596, 116)
    hud.glyph("goal", 682, 81, 32, ORANGE)
    hud.label(725, 85, "Sign your first sponsor", 22, "Bold")
    hud.label(1224, 89, "0 / 1", 19, "Bold", GOLD, "rt")
    hud.label(725, 121, "Win league matches, then CLUB → Sponsors.", 18, fill=MUTED)
    hud.label(725, 147, "Reward $300", 18, "Bold", GOLD)
    hud.button(1662, 69, 246, 86, "shop", "SHOP", tint=GREEN, ink=PANEL, size=27)
    hud.button(1662, 966, 246, 97, "edit", "EDIT HALL", tint=BLUE, size=24)

    hud.panel(604, 867, 705, 201)
    hud.sprite("circle", 622, 907, 96, 96, "#382932")
    hud.draw.ellipse((641, 926, 698, 983), fill=RED)
    for x in (658, 681):
        hud.draw.ellipse((x - 3, 942, x + 3, 948), fill=PANEL)
    hud.draw.arc((657, 954, 683, 978), 200, 340, fill=PANEL, width=3)
    hud.label(734, 887, "Member · Yukl", 19, "Medium", MUTED)
    hud.label(734, 915, "Too cramped to play properly", 26, "Bold", RED)
    hud.label(734, 953, "Cramped tables cost every member 11 happiness", 18, fill=MUTED)
    fault = Image.open(ui / "FaultIcons" / "icon_fault_late_contact.png").convert("RGBA")
    hud.icon(fault, 736, 980, 56)
    hud.label(797, 990, "Warm-up: crosscourt rally", 18, "Bold")
    hud.label(797, 1019, "Coached · test fault 60% → 30%", 18, fill=MUTED)
    hud.sprite("button", 1148, 980, 143, 49, BLUE)
    hud.label(1219, 1004, "EDIT HALL", 18, "Bold", WHITE, "mm")

    hud.panel(1799, 304, 108, 497)
    for index, name in enumerate(("walk", "zoom_in", "zoom_out", "turn_left", "turn_right", "home_view")):
        # Use the circle's native 96 px art. Downscale the assembled button as a unit.
        swatch = BLUE if name == "walk" else DARK
        button = Image.new("RGB", (96, 96), PANEL)
        circle = frames["circle"].getchannel("A")
        button.paste(swatch, (0, 0, 96, 96), circle)
        icon = icons[name].resize((58, 58), Image.Resampling.LANCZOS)
        button.paste(icon, (19, 19), icon)
        button.putalpha(circle)
        hud.icon(button, 1813, 316 + index * 80, 80)

    return hud.save(kit / "review" / "style_mock.png")


def render_previews(kit, ui, repo, frames, specs, icons):
    yield frames_sheet(kit, frames, specs)
    yield icons_sheet(kit, icons)
    yield specimen(kit)
    yield hud_mock(kit, ui, repo, frames, specs, icons)
