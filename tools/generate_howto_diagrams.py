"""Draw the six diagrams of the KESHIPIN XR how-to window.

Usage:
  python tools/generate_howto_diagrams.py [output_dir]

Needs Pillow. The hands, erasers, desk, and watch are original line drawings made from code.
The drawings carry no words, so one set serves both languages. Icons come from Resources/KeshipinXr/Icons.
"""

import math
import re
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

RESOURCES = Path(__file__).resolve().parent.parent / "Assets/KeshipinXr/Resources/KeshipinXr"
WIDTH, HEIGHT, SCALE = 1024, 512, 2

INK = (44, 56, 74)
CORAL = (255, 102, 84)
CREAM = (250, 238, 212)
CYAN = (97, 199, 255)
YELLOW = (250, 209, 72)
WHITE = (255, 255, 255)
SKIN = (255, 224, 196)
WOOD = (236, 204, 156)
WOOD_EDGE = (204, 158, 104)
ICE = (206, 240, 255)
GLASS = (38, 46, 60)
LINE = 6


class Page:
    """A cream sheet of squared paper. Coordinates are in 1024 x 512 units."""

    def __init__(self):
        self.image = Image.new("RGB", (WIDTH * SCALE, HEIGHT * SCALE), (255, 251, 240))
        self.draw = ImageDraw.Draw(self.image)
        for x in range(0, WIDTH, 32):
            self.stroke([(x, 0), (x, HEIGHT)], (226, 240, 246), 2)
        for y in range(0, HEIGHT, 32):
            self.stroke([(0, y), (WIDTH, y)], (226, 240, 246), 2)

    def stroke(self, points, color, width):
        """A line with round ends and joints."""
        scaled = [(x * SCALE, y * SCALE) for x, y in points]
        self.draw.line(scaled, fill=color, width=round(width * SCALE), joint="curve")
        if width > 3:
            for point in points:
                self.dot(point, width / 2, color)

    def dot(self, centre, radius, color):
        x, y = centre
        self.draw.ellipse([(x - radius) * SCALE, (y - radius) * SCALE, (x + radius) * SCALE, (y + radius) * SCALE], fill=color)

    def ring(self, centre, radius, color, width):
        x, y = centre
        self.draw.ellipse([(x - radius) * SCALE, (y - radius) * SCALE, (x + radius) * SCALE, (y + radius) * SCALE], outline=color, width=round(width * SCALE))

    def shape(self, points, fill, outline=INK, width=LINE):
        self.draw.polygon([(x * SCALE, y * SCALE) for x, y in points], fill=fill)
        if outline is not None:
            self.stroke(list(points) + [points[0]], outline, width)

    def dashes(self, start, end, color, width, dash=20, gap=16):
        length = math.dist(start, end)
        for i in range(int((length + gap) // (dash + gap))):
            a, b = i * (dash + gap) / length, min(1.0, (i * (dash + gap) + dash) / length)
            self.stroke([between(start, end, a), between(start, end, b)], color, width)

    def arrow(self, start, end, color, width=14, head=34):
        """A thick arrow with a dark rim, so it stands out on every background."""
        angle = math.atan2(end[1] - start[1], end[0] - start[0])
        neck = (end[0] - head * math.cos(angle), end[1] - head * math.sin(angle))
        wings = [(end[0] - head * math.cos(angle + s) * 1.25, end[1] - head * math.sin(angle + s) * 1.25) for s in (0.55, -0.55)]
        self.stroke([start, neck], INK, width + LINE * 1.6)
        self.shape([end, wings[0], wings[1]], color)
        self.stroke([start, neck], color, width)

    def icon(self, name, centre, size, color):
        """Draws one of the game's 24-unit SVG icons. It reads the M, L, C, and Z commands that they use."""
        source = (RESOURCES / "Icons" / (name + ".svg")).read_text(encoding="utf-8")
        contours = flatten(re.search(r' d="([^"]+)"', source).group(1))
        contours = [[(centre[0] + (x / 24 - 0.5) * size, centre[1] + (y / 24 - 0.5) * size) for x, y in c] for c in contours]
        stroke = re.search(r'stroke-width="([\d.]+)"', source)
        if stroke:
            for contour in contours:
                self.stroke(contour, color, float(stroke.group(1)) * size / 24)
            return
        mask = Image.new("1", self.image.size, 0)
        for contour in contours:
            part = Image.new("1", self.image.size, 0)
            ImageDraw.Draw(part).polygon([(x * SCALE, y * SCALE) for x, y in contour], fill=1)
            mask = ImageChops.logical_xor(mask, part)
        self.image.paste(color, (0, 0), mask.convert("L"))

    def save(self, path):
        self.image.resize((WIDTH, HEIGHT), Image.LANCZOS).save(path, optimize=True)


def between(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def flatten(path):
    contours, tokens, at = [], re.findall(r"[MLCZ]|-?[\d.]+", path), 0
    while at < len(tokens):
        command, at = tokens[at], at + 1
        count = {"M": 1, "L": 1, "C": 3, "Z": 0}[command]
        points = [(float(tokens[at + 2 * i]), float(tokens[at + 2 * i + 1])) for i in range(count)]
        at += 2 * count
        if command == "M":
            contours.append(points)
        elif command == "L":
            contours[-1].extend(points)
        elif command == "C":
            a, (b, c, d) = contours[-1][-1], points
            for i in range(1, 13):
                t, s = i / 12, 1 - i / 12
                contours[-1].append(tuple(a[k] * s**3 + 3 * b[k] * s * s * t + 3 * c[k] * s * t * t + d[k] * t**3 for k in (0, 1)))
        else:
            contours[-1].append(contours[-1][0])
    return contours


class Hand:
    """Places a hand drawing. The origin of the drawing is the fingertip that does the work."""

    def __init__(self, page, tip, size=1.0, degrees=0.0, mirror=False):
        self.page, self.tip, self.size, self.mirror = page, tip, size, mirror
        self.cos, self.sin = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))

    def at(self, point):
        x, y = point[0] * self.size * (-1 if self.mirror else 1), point[1] * self.size
        return (self.tip[0] + x * self.cos - y * self.sin, self.tip[1] + x * self.sin + y * self.cos)

    def limbs(self, color, *limbs):
        """Draws several round-ended limbs as one body with a single outline."""
        placed = [([self.at(p) for p in points], radius * self.size * 2) for radius, points in limbs]
        for points, width in placed:
            self.page.stroke(points, INK, width + LINE * 2)
        for points, width in placed:
            self.page.stroke(points, color, width)

    def sleeve(self, start, end):
        self.limbs(CORAL, (45, [start, end]))
        self.limbs(WHITE, (47, [between(start, end, 0.96), end]))


def pointing(page, tip, size=0.62, degrees=0.0, mirror=False):
    """A hand that touches something with the index finger. At 0 degrees the finger points up."""
    hand = Hand(page, tip, size, degrees, mirror)
    hand.sleeve((66, 420), (58, 300))
    hand.limbs(SKIN, (36, [(56, 292), (52, 200)]), (46, [(30, 176), (72, 182)]), (17, [(0, 17), (2, 160)]), (17, [(-34, 134), (-6, 186)]))
    for radius, points in ((18, [(38, 112), (40, 150)]), (17, [(72, 122), (74, 156)]), (15, [(103, 138), (104, 164)])):
        hand.limbs(SKIN, (radius, points))


def flicking(page, tip, released, size=0.9, degrees=0.0):
    """A hand seen from the thumb side, before or after the index finger springs off the thumb."""
    hand = Hand(page, tip, size, degrees)
    hand.sleeve((-400, 26), (-268, -6))
    for radius, points in ((17, [(-150, 34), (-96, 40), (-112, 62)]), (18, [(-146, 8), (-84, 16), (-98, 40)])):
        hand.limbs(SKIN, (radius, points))
    if released:
        hand.limbs(SKIN, (34, [(-262, -10), (-200, -24)]), (50, [(-204, -26), (-146, -42)]), (18, [(-126, -72), (-70, -66), (-17, -14)]))
        hand.limbs(SKIN, (19, [(-170, -8), (-112, -18), (-78, -34)]))
    else:
        hand.limbs(SKIN, (34, [(-262, -10), (-200, -24)]), (50, [(-204, -26), (-146, -42)]), (18, [(-126, -72), (-76, -98), (-34, -76), (-36, -36)]))
        hand.limbs(SKIN, (19, [(-170, -8), (-112, -22), (-62, -14)]))


def pinching(page, tip, size=0.9, degrees=0.0, mirror=False):
    """A hand whose index finger and thumb meet at the origin. It comes from the right."""
    hand = Hand(page, tip, size, degrees, mirror)
    hand.sleeve((380, 30), (262, -4))
    for radius, points in ((16, [(150, -4), (98, 30), (74, 24)]), (17, [(140, -40), (84, -20), (52, 4)])):
        hand.limbs(SKIN, (radius, points))
    hand.limbs(SKIN, (34, [(258, -8), (200, -26)]), (48, [(204, -28), (150, -50)]), (17, [(130, -82), (72, -96), (24, -58), (6, -12)]))
    hand.limbs(SKIN, (18, [(176, -14), (104, -2), (30, 10), (4, 8)]))


def eraser(page, centre, sleeve, degrees=0.0, size=1.0):
    """The game's eraser, seen from above at an angle: white rubber in a colored sleeve."""
    cos, sin = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    at = lambda x, y, lift=0.0: (centre[0] + (x * cos - y * sin) * size, centre[1] + (x * sin * 0.8 + y * cos * 0.8 - lift) * size)
    corners = [(-50, -22), (50, -22), (50, 22), (-50, 22)]
    page.shape([at(x + 6, y + 10) for x, y in corners], (206, 176, 132), None)
    lower = [at(x, y) for x, y in corners]
    upper = [at(x, y, 22) for x, y in corners]
    for i in range(4):
        page.shape([lower[i], lower[(i + 1) % 4], upper[(i + 1) % 4], upper[i]], (214, 214, 210))
    cover = [(-14, -23), (51, -23), (51, 23), (-14, 23)]
    dark = tuple(int(c * 0.78) for c in sleeve)
    low, high = [at(x, y) for x, y in cover], [at(x, y, 23) for x, y in cover]
    for i in range(4):
        page.shape([low[i], low[(i + 1) % 4], high[(i + 1) % 4], high[i]], dark, INK, 4)
    page.shape(upper, WHITE)
    page.shape(high, sleeve)
    page.shape([at(8, -22, 23), at(22, -22, 23), at(22, 22, 23), at(8, 22, 23)], WHITE, None)


def desk(page, left, right, top, bottom, lean=70, board=True):
    """The desk top in perspective, with the cyan border of the board."""
    page.shape([(left, bottom), (right, bottom), (right, bottom + 26), (left, bottom + 26)], WOOD_EDGE)
    page.shape([(left + lean, top), (right - lean, top), (right, bottom), (left, bottom)], WOOD)
    for k in range(14):
        y = top + 12 + (bottom - top - 20) * ((k * 0.382) % 1.0)
        x = left + 90 + (right - left - 260) * ((k * 0.618) % 1.0)
        page.stroke([(x, y), (x + 34 + 9 * (k % 4), y + 1)], (218, 180, 128), 3)
    if board:
        inner = [(left + lean + 12, top + 14), (right - lean - 12, top + 14), (right - 30, bottom - 16), (left + 30, bottom - 16)]
        page.stroke(inner + [inner[0]], CYAN, 6)


def burst(page, centre, radius, color=YELLOW):
    points = []
    for k in range(16):
        angle, reach = k * math.pi / 8, radius if k % 2 == 0 else radius * 0.58
        points.append((centre[0] + reach * math.cos(angle), centre[1] + reach * math.sin(angle)))
    page.shape(points, color)


def book(page, centre, size=1.0):
    x, y = centre
    at = lambda u, v: (x + u * size, y + v * size)
    page.shape([at(-78, 30), at(78, 30), at(78, 56), at(-78, 56)], WHITE)
    for k in (39, 47):
        page.stroke([at(-72, k), at(72, k)], (196, 204, 212), 2.5)
    page.shape([at(-58, -44), at(58, -44), at(80, 30), at(-80, 30)], (92, 184, 164))
    page.shape([at(-30, -30), at(30, -30), at(36, -4), at(-36, -4)], WHITE, INK, 4)
    page.dot(at(-44, 14), 9 * size, YELLOW)
    page.dot(at(44, 14), 9 * size, CORAL)


def watch(page, centre, radius, face=GLASS):
    """The wrist watch from the front: cyan strap, cream case, coral bezel, and twelve marks."""
    x, y = centre
    for side in (-1, 1):
        page.shape([(x - radius * 0.50, y + side * radius * 0.8), (x + radius * 0.50, y + side * radius * 0.8), (x + radius * 0.42, y + side * radius * 1.62), (x - radius * 0.42, y + side * radius * 1.62)], CYAN)
        page.stroke([(x, y + side * radius * 1.24), (x, y + side * radius * 1.46)], CREAM, 6)
    page.shape([(x + radius * 1.05, y - 9), (x + radius * 1.26, y - 9), (x + radius * 1.26, y + 9), (x + radius * 1.05, y + 9)], CYAN)
    page.dot(centre, radius * 1.12 + LINE, INK)
    page.dot(centre, radius * 1.12, CREAM)
    page.dot(centre, radius * 1.02, CORAL)
    for k in range(12):
        angle = k * math.pi / 6
        spot = lambda r: (x + radius * r * math.sin(angle), y - radius * r * math.cos(angle))
        page.stroke([spot(0.88), spot(0.95)], CREAM, 7 if k % 3 == 0 else 4)
    page.dot(centre, radius * 0.82 + 3, INK)
    page.dot(centre, radius * 0.82, face)


def number(page, centre, value):
    """A step badge. The digits are strokes, so no font is involved."""
    x, y = centre
    page.dot(centre, 27, INK)
    page.dot(centre, 22, YELLOW)
    if value == 1:
        page.stroke([(x - 6, y - 6), (x + 1, y - 12), (x + 1, y + 12)], INK, 6)
    else:
        page.stroke([(x - 8, y - 6), (x - 4, y - 12), (x + 4, y - 12), (x + 8, y - 6), (x - 8, y + 12), (x + 9, y + 12)], INK, 6)


def split(page):
    page.dashes((512, 34), (512, 478), (182, 200, 212), 6, 14, 18)
    number(page, (48, 48), 1)
    number(page, (560, 48), 2)


def goal():
    page = Page()
    desk(page, 150, 860, 128, 384, 96)
    page.dashes((330, 292), (470, 268), CORAL, 9, 22, 16)
    burst(page, (640, 232), 62)
    eraser(page, (560, 250), CORAL, -10, 1.0)
    page.arrow((690, 212), (836, 158), CYAN, 14)
    eraser(page, (930, 226), CYAN, 38, 1.0)
    for k in range(3):
        page.stroke([(890 + k * 32, 292 + 6 * (k % 2)), (890 + k * 32, 336 + 12 * (k % 2))], INK, 6)
    flicking(page, (318, 292), True, 0.74, -8)
    return page


def flick():
    page = Page()
    split(page)
    for left in (0, 512):
        desk(page, left + 40, left + 476, 250, 408, 54, False)
    eraser(page, (366, 338), CORAL, -6)
    flicking(page, (314, 328), False, 0.80, -4)
    for k in range(3):
        page.ring((286, 300), 62 + k * 20, (255, 178, 120), 5)
    flicking(page, (314, 328), False, 0.80, -4)
    page.dashes((806, 322), (862, 316), CORAL, 9, 16, 14)
    flicking(page, (800, 326), True, 0.80, -4)
    eraser(page, (914, 306), CORAL, -6)
    page.arrow((848, 214), (972, 200), CORAL, 14)
    return page


def pull():
    page = Page()
    desk(page, 60, 900, 150, 408, 104)
    page.arrow((372, 250), (178, 222), CORAL, 18, 42)
    eraser(page, (430, 278), CORAL, 8, 1.05)
    start, end = (492, 280), (664, 304)
    page.stroke([start, end], INK, 30)
    page.stroke([start, end], YELLOW, 19)
    for k in range(6):
        a = between(start, end, (k + 0.35) / 6)
        page.stroke([(a[0] - 3, a[1] - 7), (a[0] + 3, a[1] + 7)], INK, 7)
    pinching(page, (672, 300), 0.86, 6)
    page.arrow((640, 408), (792, 430), YELLOW, 14)
    return page


def obstacles():
    page = Page()
    split(page)
    desk(page, 28, 480, 236, 424, 58)
    page.dashes((196, 332), (316, 332), INK, 5, 12, 12)
    book(page, (256, 268), 0.92)
    pinching(page, (322, 322), 0.62, 22)
    desk(page, 544, 996, 260, 424, 58)
    book(page, (664, 336), 0.86)
    page.stroke([(586, 388), (570, 404), (758, 404), (742, 388)], CORAL, 6)
    for k, name in enumerate(("rotate", "kind", "trash")):
        centre = (604 + k * 104, 148)
        page.shape([(centre[0] - 42, 106), (centre[0] + 42, 106), (centre[0] + 42, 190), (centre[0] - 42, 190)], GLASS)
        page.icon(name, centre, 60, WHITE if k < 2 else (255, 150, 140))
    pointing(page, (728, 174), 0.52, -28)
    return page


def ice():
    page = Page()
    split(page)
    watch(page, (166, 352), 84)
    page.icon("snowflake", (166, 352), 70, CYAN)
    page.shape([(214, 70), (352, 70), (352, 252), (214, 252)], (34, 112, 146))
    page.shape([(226, 82), (340, 82), (340, 240), (226, 240)], (56, 148, 186), CYAN, 5)
    page.icon("snowflake", (283, 158), 98, WHITE)
    pointing(page, (322, 206), 0.60, -26)
    desk(page, 544, 996, 214, 424, 62)
    page.shape([(676, 290), (740, 268), (842, 272), (884, 318), (848, 362), (722, 370), (662, 336)], ICE, CYAN)
    page.stroke([(706, 300), (760, 322), (742, 356)], WHITE, 6)
    page.stroke([(760, 322), (836, 300)], WHITE, 6)
    page.stroke([(800, 312), (826, 346)], WHITE, 6)
    eraser(page, (624, 312), CYAN, 24, 0.72)
    pinching(page, (800, 300), 0.66, -14)
    return page


def gestures():
    page = Page()
    kinds = (("gear", None), ("book-question", (-1, 0)), ("board", (1, 0)), ("close", (0, 1)))
    for k, (icon, way) in enumerate(kinds):
        x = 132 + k * 254
        if k > 0:
            page.dashes((x - 127, 40), (x - 127, 476), (182, 200, 212), 6, 14, 18)
        centre = (x, 176)
        watch(page, centre, 78)
        if icon == "board":
            page.shape([(x - 34, 384), (x + 34, 384), (x + 34, 436), (x - 34, 436)], WOOD, INK, 6)
            page.stroke([(x - 18, 420), (x - 4, 414)], CORAL, 11)
            page.stroke([(x + 4, 404), (x + 18, 398)], CYAN, 11)
        else:
            page.icon(icon, (x, 410), 76, INK)
        if way is None:
            for r in (24, 38):
                page.ring(centre, r, YELLOW, 5)
            pointing(page, (x + 2, 178), 0.40, -20)
        else:
            dx, dy = way
            page.dot((x - dx * 22, 176 - dy * 26), 9, (120, 134, 150))
            page.arrow((x - dx * 10, 176 - dy * 14), (x + dx * 66, 176 + dy * 66), YELLOW, 11, 28)
            pointing(page, (x + dx * 34 + 4 + dy * 26, 176 + dy * 38 + 8), 0.40, -20)
        page.arrow((x - 92, 410), (x - 52, 410), CORAL, 8, 20)
    return page


PAGES = (goal, flick, pull, obstacles, ice, gestures)


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else RESOURCES / "HowTo"
    out.mkdir(parents=True, exist_ok=True)
    for draw in PAGES:
        draw().save(out / ("HowTo_" + draw.__name__ + ".png"))
        print(draw.__name__)


if __name__ == "__main__":
    main()
