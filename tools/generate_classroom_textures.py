"""Paint the KESHIPIN XR classroom textures.

Usage:
  python tools/generate_classroom_textures.py [output_dir] [name ...]

Needs Pillow and NumPy. Every texture is drawn from code, with no photo or third-party image.
Each texture has a fixed seed taken from its name, so a rerun writes the same pixels.
The chalkboard and the clock use the Zen Kaku Gothic New font that ships with the project (SIL OFL 1.1).
"""

import sys
import zlib
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

RESOURCES = Path(__file__).resolve().parent.parent / "Assets/KeshipinXr/Resources/KeshipinXr"
FONT = RESOURCES / "Fonts/ZenKakuGothicNew-Bold.ttf"

CORAL = (255, 102, 84)
CREAM = (250, 238, 212)
CYAN = (97, 199, 255)
YELLOW = (250, 209, 72)


def rgb(*color):
    return np.array(color, dtype=np.float64) / 255.0


def smooth(rng, height, width, across, down):
    """Noise that repeats at the edges, blurred by the given sigmas in pixels. Mean 0, deviation 1."""
    fy = np.fft.fftfreq(height)[:, None]
    fx = np.fft.rfftfreq(width)[None, :]
    blur = np.exp(-2.0 * np.pi**2 * ((fx * across) ** 2 + (fy * down) ** 2))
    field = np.fft.irfft2(np.fft.rfft2(rng.standard_normal((height, width))) * blur, s=(height, width))
    field -= field.mean()
    return field / field.std()


def layered(rng, height, width, across, down, layers=4):
    total = sum(smooth(rng, height, width, across / 2**i, down / 2**i) * 0.55**i for i in range(layers))
    return total / total.std()


def step(low, high, value):
    t = np.clip((value - low) / (high - low), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def paint(base, amount):
    return np.asarray(base)[None, None, :] * amount[..., None]


def cover(image, color, mask):
    return image + (np.asarray(color) - image) * mask[..., None]


def drawn(width, height, draw_on, scale=2, mode="L", blur=0.0):
    """Runs draw_on at a larger scale and shrinks the result, so edges are smooth."""
    sheet = Image.new(mode, (width * scale, height * scale), 0)
    draw_on(ImageDraw.Draw(sheet), scale)
    if blur > 0.0:
        sheet = sheet.filter(ImageFilter.GaussianBlur(blur * scale))
    return np.asarray(sheet.resize((width, height), Image.LANCZOS), dtype=np.float64) / 255.0


def growth(field):
    """Growth rings from a height field. Each ring darkens slowly and then ends at once, as late wood does."""
    turn = field % 1.0
    return step(0.25, 0.94, turn) * step(1.0, 0.95, turn)


def flecks(rng, width, height, count, length, thickness, slope=0.04):
    """Short wood pores along the x axis. They wrap at the edges and never line up into bands."""

    def draw_on(draw, scale):
        for _ in range(count):
            x, y = rng.uniform(0, width), rng.uniform(0, height)
            reach = rng.uniform(*length)
            rise = reach * rng.normal(0.0, slope)
            ink = int(rng.uniform(70, 255))
            wide = max(1, round(rng.uniform(*thickness) * scale))
            for dx in (0, -width):
                for dy in (0, -height, height):
                    start = ((x + dx) * scale, (y + dy) * scale)
                    end = ((x + dx + reach) * scale, (y + dy + rise) * scale)
                    draw.line([start, end], fill=ink, width=wide)

    return drawn(width, height, draw_on)


def desk(rng):
    """A 64 x 44 cm beech laminate top. The grain is short pores and a few closed growth rings."""
    size = 1024
    tone = smooth(rng, size, size, 190, 70)
    rings = growth(smooth(rng, size, size, 250, 52) * 2.6 + 0.10 * smooth(rng, size, size, 60, 9))
    rings = rings * step(-0.9, 1.1, smooth(rng, size, size, 170, 80))
    fibre = smooth(rng, size, size, 22, 1.1)
    pores = flecks(rng, size, size, 3400, (9, 40), (0.7, 1.9))
    long_pores = flecks(rng, size, size, 420, (40, 105), (0.8, 1.5), 0.02)
    shade = 1.0 + 0.020 * tone + 0.020 * fibre - 0.060 * rings
    image = paint(rgb(232, 203, 158), shade)
    image = cover(image, rgb(171, 122, 74), 0.44 * pores)
    image = cover(image, rgb(186, 140, 92), 0.34 * long_pores)
    return cover(image, rgb(243, 220, 184), 0.16 * step(0.4, 1.8, smooth(rng, size, size, 60, 3)))


def desk_edge(rng):
    """The cut side of the plywood top, 4 cm tall and 32 cm long."""
    width, height = 512, 64
    ply = np.array([0.98, 0.80, 0.96, 0.76, 0.94, 0.80, 0.98])
    rows = ply[(np.arange(height) * len(ply)) // height][:, None] * np.ones((1, width))
    rows = rows + 0.035 * smooth(rng, height, width, 26, 0.8) + 0.03 * smooth(rng, height, width, 3, 1.5)
    top = step(height * 0.10, height * 0.04, np.arange(height, dtype=np.float64))[:, None] * np.ones((1, width))
    return cover(paint(rgb(214, 172, 120), rows), rgb(236, 208, 164), top)


def floor(rng):
    """A 1.44 m square of 9 cm oak boards that run toward the chalkboard. Each board has one end joint."""
    size, boards = 1024, 16
    wide = size // boards
    image = np.zeros((size, size, 3))
    along = np.arange(size)
    for board in range(boards):
        joint = int((board * 0.382 + rng.uniform(-0.06, 0.06)) % 1.0 * size)
        tones = rng.normal(0.0, 0.055, 2)
        warmth = rng.normal(0.0, 0.012)
        grain = smooth(rng, size, wide, 2.2, 60)
        rings = growth(smooth(rng, size, wide, 13, 190) * 1.7 + 0.08 * smooth(rng, size, wide, 4, 60))
        pores = flecks(rng, size, wide, 210, (10, 46), (0.7, 1.4), 0.01).T
        shade = 1.0 + tones[0] + 0.035 * grain - 0.11 * rings
        plank = paint(rgb(196, 142, 92) * np.array([1.0 + warmth, 1.0, 1.0 - warmth]), shade)
        plank = cover(plank, rgb(128, 78, 40), 0.36 * pores)
        across = np.arange(wide, dtype=np.float64)
        plank *= (1.0 - 0.50 * step(2.4, 0.4, across) - 0.24 * step(wide - 2.6, wide - 0.6, across))[None, :, None]
        plank *= (1.0 + 0.09 * step(5.5, 3.0, across) * step(2.0, 3.0, across))[None, :, None]
        gap = np.minimum(np.abs(along - joint), size - np.abs(along - joint)).astype(np.float64)
        plank *= (1.0 - 0.45 * step(2.2, 0.6, gap))[:, None, None]
        image[:, board * wide : (board + 1) * wide] = plank
    return image * (1.0 + 0.022 * smooth(rng, size, size, 90, 90))[..., None]


def wall(rng):
    """One metre of painted plaster with roller stipple and a few hairline marks."""
    size = 512
    stipple = smooth(rng, size, size, 1.5, 1.5) - smooth(rng, size, size, 3.5, 3.5) * 0.5
    clouds = layered(rng, size, size, 90, 90, 3)
    marks = flecks(rng, size, size, 26, (6, 34), (0.5, 0.9), 0.9)
    image = paint(rgb(246, 236, 214), 1.0 + 0.012 * stipple + 0.012 * clouds)
    return cover(image, rgb(196, 180, 150), 0.22 * marks)


def ceiling(rng):
    """A 90 cm square of four mineral boards with wormhole pits."""
    size = 512
    image = paint(rgb(247, 243, 232), 1.0 + 0.010 * smooth(rng, size, size, 1.2, 1.2))

    def pits(draw, scale):
        for _ in range(760):
            x, y = rng.uniform(0, size, 2)
            for _ in range(int(rng.integers(1, 5))):
                r = rng.uniform(0.7, 2.3)
                draw.ellipse([(x - r) * scale, (y - r) * scale, (x + r) * scale, (y + r) * scale], fill=int(rng.uniform(110, 230)))
                x, y = x + rng.normal(0, 3.0), y + rng.normal(0, 3.0)

    image = cover(image, rgb(150, 142, 126), 0.55 * drawn(size, size, pits))
    at = np.arange(size) % (size // 2)
    seam = np.maximum(step(2.2, 0.5, at.astype(np.float64)), step(size // 2 - 2.0, size // 2 - 0.5, at.astype(np.float64)))
    return image * (1.0 - 0.28 * np.maximum(seam[None, :], seam[:, None]))[..., None]


def trim(rng):
    """Dark varnished timber for rails, skirting, and the chalkboard frame. 1 m x 12.5 cm."""
    width, height = 1024, 128
    grain = smooth(rng, height, width, 90, 1.6)
    rings = growth(smooth(rng, height, width, 210, 14) * 2.0)
    image = paint(rgb(150, 96, 56), 1.0 + 0.07 * grain - 0.16 * rings)
    return cover(image, rgb(82, 46, 24), 0.45 * flecks(rng, width, height, 460, (14, 70), (0.6, 1.4), 0.01))


def metal(rng):
    """25 cm of powder-coated steel tube with orange peel and small scuffs."""
    size = 256
    image = paint(rgb(196, 206, 212), 1.0 + 0.018 * smooth(rng, size, size, 1.4, 1.4) + 0.030 * smooth(rng, size, size, 40, 90))
    image = cover(image, rgb(236, 242, 245), 0.5 * flecks(rng, size, size, 60, (4, 26), (0.5, 1.0), 0.7))
    return cover(image, rgb(120, 130, 138), 0.4 * flecks(rng, size, size, 34, (3, 12), (0.5, 1.2), 0.9))


def paper(draw, scale, box, fill, tilt, art):
    """Pins one sheet at a small angle. art receives a function that maps 0..1 on the sheet to pixels."""
    x, y, w, h = box
    cos, sin = np.cos(np.radians(tilt)), np.sin(np.radians(tilt))

    def at(u, v):
        dx, dy = (u - 0.5) * w, (v - 0.5) * h
        return ((x + dx * cos - dy * sin) * scale, (y + dx * sin + dy * cos) * scale)

    shadow = [(px + 3 * scale, py + 5 * scale) for px, py in (at(0, 0), at(1, 0), at(1, 1), at(0, 1))]
    draw.polygon(shadow, fill=(96, 62, 32))
    draw.polygon([at(0, 0), at(1, 0), at(1, 1), at(0, 1)], fill=fill)
    art(draw, at, scale)
    px, py = at(0.5, 0.06)
    r = 5.0 * scale
    draw.ellipse([px - r, py - r, px + r, py + r], fill=CORAL if tilt > 0 else CYAN)
    draw.ellipse([px - r * 0.5, py - r * 0.7, px, py - r * 0.2], fill=(255, 255, 255))


def cork(rng):
    """The 2.4 x 1.2 m notice board: cork granules with children's sheets pinned on it."""
    width, height = 1024, 512
    grit = layered(rng, height, width, 3.4, 3.4, 2)
    image = paint(rgb(204, 152, 96), 1.0 + 0.06 * grit + 0.03 * smooth(rng, height, width, 60, 60))
    image = cover(image, rgb(120, 74, 38), 0.6 * step(1.25, 2.2, smooth(rng, height, width, 1.7, 1.7)))
    image = cover(image, rgb(236, 192, 138), 0.5 * step(1.35, 2.2, smooth(rng, height, width, 1.9, 1.9)))

    def timetable(draw, at, scale):
        draw.polygon([at(0.06, 0.13), at(0.94, 0.13), at(0.94, 0.24), at(0.06, 0.24)], fill=CYAN)
        tints = [(255, 214, 206), (255, 240, 190), (206, 238, 255), (222, 244, 212)]
        for row in range(5):
            for column in range(5):
                u, v = 0.08 + column * 0.172, 0.29 + row * 0.132
                draw.polygon([at(u, v), at(u + 0.15, v), at(u + 0.15, v + 0.11), at(u, v + 0.11)], fill=tints[(row * 3 + column * 2) % 4])

    def sunny(draw, at, scale):
        draw.polygon([at(0.07, 0.62), at(0.93, 0.62), at(0.93, 0.93), at(0.07, 0.93)], fill=(142, 208, 120))
        draw.polygon([at(0.07, 0.14), at(0.93, 0.14), at(0.93, 0.62), at(0.07, 0.62)], fill=(186, 228, 250))
        disc(draw, at(0.74, 0.31), 17 * scale, YELLOW)
        draw.polygon([at(0.20, 0.48), at(0.38, 0.30), at(0.56, 0.48)], fill=CORAL)
        draw.polygon([at(0.25, 0.48), at(0.51, 0.48), at(0.51, 0.72), at(0.25, 0.72)], fill=CREAM)

    def flower(draw, at, scale):
        draw.line([at(0.5, 0.55), at(0.5, 0.92)], fill=(96, 168, 92), width=5 * scale)
        for k in range(6):
            angle = k * np.pi / 3
            disc(draw, at(0.5 + 0.17 * np.cos(angle), 0.42 + 0.15 * np.sin(angle)), 13 * scale, CORAL)
        disc(draw, at(0.5, 0.42), 11 * scale, YELLOW)

    def eraser(draw, at, scale):
        draw.polygon([at(0.18, 0.42), at(0.82, 0.32), at(0.86, 0.60), at(0.22, 0.70)], fill=(236, 238, 240))
        draw.polygon([at(0.40, 0.385), at(0.82, 0.32), at(0.86, 0.60), at(0.44, 0.665)], fill=CYAN)
        for k in range(3):
            draw.line([at(0.05, 0.42 + k * 0.11), at(0.15, 0.41 + k * 0.11)], fill=CORAL, width=4 * scale)

    def lines(draw, at, scale):
        draw.polygon([at(0.10, 0.13), at(0.62, 0.13), at(0.62, 0.21), at(0.10, 0.21)], fill=CORAL)
        for k in range(7):
            draw.line([at(0.10, 0.31 + k * 0.088), at(0.90 - 0.22 * (k % 3 == 2), 0.31 + k * 0.088)], fill=(150, 160, 176), width=3 * scale)

    sheets = [
        ((128, 150, 176, 212), (255, 252, 244), -2.5, timetable),
        ((330, 138, 168, 176), (255, 250, 238), 3.0, sunny),
        ((520, 158, 140, 196), (255, 255, 250), -4.0, flower),
        ((700, 134, 182, 158), (255, 246, 214), 2.5, eraser),
        ((892, 160, 164, 216), (252, 252, 252), -2.0, lines),
        ((210, 384, 184, 160), (255, 246, 226), 3.5, eraser),
        ((424, 380, 156, 184), (250, 252, 255), -3.0, lines),
        ((634, 388, 182, 164), (255, 252, 240), 2.0, sunny),
        ((850, 394, 150, 176), (255, 250, 244), 4.0, flower),
    ]
    sheet = Image.new("RGBA", (width * 2, height * 2), (0, 0, 0, 0))
    draw = ImageDraw.Draw(sheet)
    for box, fill, tilt, art in sheets:
        paper(draw, 2, box, fill, tilt, art)
    pinned = np.asarray(sheet.resize((width, height), Image.LANCZOS), dtype=np.float64) / 255.0
    return cover(image, pinned[..., :3], pinned[..., 3])


def disc(draw, centre, radius, fill):
    x, y = centre
    draw.ellipse([x - radius, y - radius, x + radius, y + radius], fill=fill)


def chalkboard(rng):
    """The 3.6 x 1.3 m board with wiped chalk and the bracket of an eraser-flicking tournament."""
    width, height = 2048, 768
    wiped = layered(rng, height, width, 210, 26, 3)
    dust = smooth(rng, height, width, 1.3, 1.3)
    down = np.linspace(0.0, 1.0, height)[:, None]
    image = paint(rgb(38, 96, 76), 1.0 + 0.020 * dust + 0.05 * smooth(rng, height, width, 320, 200))
    image = cover(image, rgb(150, 186, 170), 0.15 * step(-0.2, 2.2, wiped) + 0.10 * step(0.80, 1.0, down) * np.ones((1, width)))
    title = ImageFont.truetype(str(FONT), 128 * 2)
    small = ImageFont.truetype(str(FONT), 62 * 2)

    def white(draw, scale):
        draw.text((132 * scale, 70 * scale), "けしピン大会", font=title, fill=255)
        for k, name in enumerate(("1はん", "2はん", "3はん", "4はん")):
            x = 250 + k * 270
            draw.text((x * scale, 640 * scale), name, font=small, fill=235, anchor="mm")
            draw.line([(x * scale, 590 * scale), (x * scale, 500 * scale)], fill=235, width=9 * scale)
        for x in (250, 790):
            draw.line([(x * scale, 500 * scale), ((x + 270) * scale, 500 * scale)], fill=235, width=9 * scale)
            draw.line([((x + 135) * scale, 500 * scale), ((x + 135) * scale, 400 * scale)], fill=235, width=9 * scale)
        draw.line([(385 * scale, 400 * scale), (925 * scale, 400 * scale)], fill=235, width=9 * scale)
        draw.text((1916 * scale, 200 * scale), "日", font=small, fill=235, anchor="mm")
        draw.text((1916 * scale, 270 * scale), "直", font=small, fill=235, anchor="mm")
        draw.line([(1840 * scale, 130 * scale), (1840 * scale, 620 * scale)], fill=220, width=7 * scale)
        draw.polygon([(1330 * scale, 470 * scale), (1560 * scale, 410 * scale), (1590 * scale, 520 * scale), (1360 * scale, 584 * scale)], outline=240, width=9 * scale)
        draw.line([(1420 * scale, 446 * scale), (1450 * scale, 560 * scale)], fill=240, width=9 * scale)

    def yellow(draw, scale):
        draw.line([(132 * scale, 232 * scale), (930 * scale, 226 * scale)], fill=235, width=11 * scale)
        draw.line([(655 * scale, 400 * scale), (655 * scale, 318 * scale)], fill=235, width=11 * scale)
        for k in range(4):
            y = 470 + k * 36
            draw.line([((1180 + 14 * (k % 2)) * scale, y * scale), ((1290 + 8 * k) * scale, (y - 22) * scale)], fill=235, width=9 * scale)

    def pink(draw, scale):
        points = []
        for k in range(10):
            angle = -np.pi / 2 + k * np.pi / 5
            radius = 74 if k % 2 == 0 else 32
            points.append(((1690 + radius * np.cos(angle)) * scale, (300 + radius * np.sin(angle)) * scale))
        draw.line(points + points[:2], fill=235, width=9 * scale, joint="curve")

    grain = step(-1.5, 0.5, smooth(rng, height, width, 1.0, 1.0))
    for color, art in (((244, 246, 238), white), ((255, 226, 122), yellow), ((255, 158, 146), pink)):
        image = cover(image, rgb(*color), 0.90 * grain * drawn(width, height, art))
    return image


def curtain(rng):
    """16 cm of linen with two baked folds. The tile repeats across the window."""
    width, height = 256, 512
    across = np.arange(width) / width * 2.0 * np.pi
    fold = 0.5 + 0.5 * np.sin(across * 2.0 + 0.5 * np.sin(across))
    weave = 0.5 * smooth(rng, height, width, 0.7, 5.0) + 0.5 * smooth(rng, height, width, 5.0, 0.7)
    shade = 0.80 + 0.22 * fold[None, :] + 0.018 * weave
    return cover(paint(rgb(255, 243, 222), shade), rgb(255, 196, 176), 0.40 * (1.0 - fold[None, :]) * np.ones((height, 1)))


def door(rng):
    """A pair of sliding doors, 1.7 m wide and 2 m tall, with one window each."""
    width, height = 1024, 1024
    grain = smooth(rng, height, width, 2.0, 70)
    rings = growth(smooth(rng, height, width, 30, 260) * 2.4 + 0.06 * smooth(rng, height, width, 6, 60))
    image = paint(rgb(222, 180, 122), 1.0 + 0.030 * grain - 0.075 * rings)
    y = np.linspace(0.0, 1.0, height)[:, None]
    x = np.linspace(0.0, 1.0, width)[None, :]
    for left in (0.0, 0.5):
        u = (x - left) * 2.0
        inside = (u >= 0.0) & (u <= 1.0)
        border = np.minimum(np.minimum(u, 1.0 - u) * 0.85, np.minimum(y, 1.0 - y) * 2.0)
        image = cover(image, rgb(120, 76, 42), 0.75 * inside * step(0.018, 0.006, border))
        pane = np.minimum(np.minimum(u - 0.16, 0.84 - u) * 0.85, np.minimum(y - 0.10, 0.50 - y) * 2.0)
        image = cover(image, rgb(150, 100, 58), 0.9 * inside * step(-0.034, -0.026, pane))
        glass = rgb(190, 222, 232)[None, None, :] * (1.04 - 0.22 * y[..., None])
        image = image + (glass - image) * (inside * step(-0.002, 0.004, pane))[..., None]
        shine = step(0.055, 0.045, np.abs((u + y * 1.5) - 0.86)) + step(0.018, 0.010, np.abs((u + y * 1.5) - 0.98))
        image = cover(image, rgb(255, 255, 255), 0.38 * inside * shine * step(-0.002, 0.004, pane))
        panel = np.minimum(np.minimum(u - 0.16, 0.84 - u) * 0.85, np.minimum(y - 0.60, 0.92 - y) * 2.0)
        image = image * (1.0 - 0.26 * inside * step(0.014, 0.004, np.abs(panel)))[..., None]
        grip = 0.90 if left == 0.0 else 0.10
        handle = np.maximum(np.abs(u - grip) * 0.85 / 0.024, np.abs(y - 0.555) * 2.0 / 0.085)
        image = cover(image, rgb(98, 104, 110), inside * step(1.06, 0.94, handle))
        image = cover(image, rgb(44, 48, 54), inside * step(0.72, 0.60, handle))
    return image


def clock(rng):
    """A round wall clock face. The corners outside the circle are never shown."""
    size = 512
    centre = size / 2
    sheet = Image.new("RGB", (size * 2, size * 2), (252, 248, 236))
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.truetype(str(FONT), 50 * 2)

    def at(turn, radius):
        angle = turn * 2.0 * np.pi - np.pi / 2.0
        return ((centre + radius * np.cos(angle)) * 2, (centre + radius * np.sin(angle)) * 2)

    for minute in range(60):
        hour = minute % 5 == 0
        draw.line([at(minute / 60, 238), at(minute / 60, 214 if hour else 226)], fill=(46, 58, 74), width=14 if hour else 6)
    for hour in range(1, 13):
        draw.text(at(hour / 12, 176), str(hour), font=font, fill=(46, 58, 74), anchor="mm")
    draw.line([at(0.5 + 10.15 / 12, 26), at(10.15 / 12, 112)], fill=(46, 58, 74), width=26)
    draw.line([at(0.5 + 9 / 60, 30), at(9 / 60, 168)], fill=(46, 58, 74), width=18)
    draw.line([at(0.5 + 36 / 60, 44), at(36 / 60, 190)], fill=CORAL, width=8)
    disc(draw, (size, size), 24, CORAL)
    return np.asarray(sheet.resize((size, size), Image.LANCZOS), dtype=np.float64) / 255.0


def locker(rng):
    """A 4.8 x 0.9 m row of open pupil lockers: 12 x 2 boxes, some with a school bag or a book."""
    width, height, columns, rows = 2048, 512, 12, 2
    wood = paint(rgb(226, 186, 130), 1.0 + 0.03 * smooth(rng, height, width, 80, 1.8))
    y, x = np.mgrid[0:height, 0:width].astype(np.float64)
    u, v = (x / width * columns) % 1.0, (y / height * rows) % 1.0
    inset = np.minimum(np.minimum(u, 1.0 - u) * 0.40, np.minimum(v, 1.0 - v) * 0.45)
    hole = step(0.016, 0.022, inset)
    depth = 0.30 + 0.34 * v + 0.10 * u
    image = wood + (paint(rgb(170, 124, 80), depth) - wood) * hole[..., None]
    bags = [CORAL, (74, 120, 190), (112, 72, 48), YELLOW, (92, 168, 130), (214, 92, 120)]
    cell_w, cell_h = width / columns, height / rows
    sheet = Image.new("RGBA", (width * 2, height * 2), (0, 0, 0, 0))
    draw = ImageDraw.Draw(sheet)
    for row in range(rows):
        for column in range(columns):
            kind = rng.uniform()
            left, top = column * cell_w, row * cell_h
            fill = bags[int(rng.integers(len(bags)))]
            dark = tuple(int(c * 0.72) for c in fill)

            def box(u0, v0, u1, v1, color, radius):
                corners = [(left + u0 * cell_w) * 2, (top + v0 * cell_h) * 2, (left + u1 * cell_w) * 2, (top + v1 * cell_h) * 2]
                draw.rounded_rectangle(corners, radius=radius * 2, fill=color)

            if kind < 0.58:
                box(0.20, 0.26, 0.80, 0.94, dark, 26)
                box(0.20, 0.26, 0.80, 0.70, fill, 26)
                box(0.46, 0.62, 0.54, 0.80, CREAM, 4)
            elif kind < 0.82:
                for k in range(4):
                    shade = bags[int(rng.integers(len(bags)))]
                    box(0.18 + k * 0.13, 0.36 + 0.05 * (k % 2), 0.29 + k * 0.13, 0.94, shade, 4)
    things = np.asarray(sheet.resize((width, height), Image.LANCZOS), dtype=np.float64) / 255.0
    return cover(image, things[..., :3] * (0.72 + 0.28 * v)[..., None], things[..., 3])


def schoolyard(rng):
    """The view from the windows, 26 x 8 m: summer sky, hills, trees, a goal, and the running track."""
    width, height, horizon = 2048, 512, 390
    y, x = np.mgrid[0:height, 0:width].astype(np.float64)
    up = np.clip(1.0 - y / horizon, 0.0, 1.0)
    image = rgb(214, 236, 246) + (rgb(92, 168, 230) - rgb(214, 236, 246)) * (up**0.8)[..., None]

    puff = layered(rng, height, width, 74, 28, 4)
    lit = np.roll(puff, (9, 6), axis=(0, 1))
    cloud = step(0.35, 1.35, puff + 0.45 * step(0.05, 0.35, up) - 0.6 * step(0.75, 1.0, up))
    tone = 0.93 + 0.07 * np.clip((puff - lit) * 1.2, -1.0, 1.0)
    image = image + (rgb(255, 255, 255)[None, None, :] * np.stack([tone * 0.985, tone * 0.995, tone * 1.01], -1) - image) * (0.94 * cloud)[..., None]

    def ridge(base, swing, wide):
        return base + swing * layered(rng, 1, width, wide, 1.0, 4)[0]

    for base, swing, wide, color, haze in ((300, 13, 170, (150, 186, 206), 0.92), (330, 10, 110, (116, 166, 158), 0.96)):
        top = ridge(base, swing, wide)
        body = step(-1.2, 1.2, y - top[None, :])
        relief = 1.0 + 0.05 * layered(rng, height, width, 24, 9, 3)
        image = image + (paint(rgb(*color), relief) - image) * (haze * body)[..., None]

    sand = paint(rgb(226, 204, 164), 1.0 + 0.025 * layered(rng, height, width, 60, 5, 4))
    image = image + (sand - image) * step(horizon - 1.0, horizon + 1.0, y)[..., None]

    scale = 2
    sheet = Image.new("RGBA", (width * scale, height * scale), (0, 0, 0, 0))
    draw = ImageDraw.Draw(sheet)
    draw.rectangle([0, (horizon - 26) * scale, width * scale, (horizon + 3) * scale], fill=(84, 138, 82, 255))
    at = -30.0
    while at < width + 60:
        tall = rng.uniform(62, 118)
        crown = tall * rng.uniform(0.42, 0.58)
        middle = horizon - tall * 0.62
        hue = rng.uniform(-8, 8)
        draw.rectangle([(at - 4) * scale, middle * scale, (at + 4) * scale, (horizon + 2) * scale], fill=(104, 78, 56, 255))
        for layer, (color, spread, lift) in enumerate((((52, 104, 66), 1.0, 0.10), ((78, 138, 74), 0.90, -0.06), ((116, 172, 86), 0.74, -0.24), ((164, 204, 108), 0.50, -0.42))):
            for _ in range(44 - layer * 7):
                angle, reach = rng.uniform(0, 2 * np.pi), np.sqrt(rng.uniform()) * crown * spread
                cx = at + reach * np.cos(angle) - layer * crown * 0.06
                cy = middle + reach * np.sin(angle) * 0.78 + lift * crown
                r = rng.uniform(0.10, 0.21) * crown * (1.0 - 0.12 * layer)
                ink = tuple(int(np.clip(c + hue + rng.normal(0, 5), 0, 255)) for c in color)
                draw.ellipse([(cx - r) * scale, (cy - r * 0.86) * scale, (cx + r) * scale, (cy + r * 0.86) * scale], fill=ink + (255,))
        at += crown * rng.uniform(1.15, 2.3)
    for k, reach in enumerate((0, 26, 58)):
        draw.arc([(180 - reach * 5) * scale, (horizon + 14 - reach * 0.2) * scale, (1840 + reach * 5) * scale, (horizon + 70 + reach * 1.6) * scale], 0, 360, fill=(255, 253, 246, 235), width=(2 + k) * scale)
    for left in (330, 1530):
        draw.line([(left * scale, (horizon + 16) * scale), (left * scale, (horizon - 24) * scale), ((left + 112) * scale, (horizon - 24) * scale), ((left + 112) * scale, (horizon + 16) * scale)], fill=(255, 255, 255, 255), width=4 * scale, joint="curve")
        for k in range(1, 9):
            draw.line([((left + k * 12.4) * scale, (horizon - 22) * scale), ((left + k * 12.4) * scale, (horizon + 12) * scale)], fill=(255, 255, 255, 96), width=scale)
    near = np.asarray(sheet.resize((width, height), Image.LANCZOS), dtype=np.float64) / 255.0
    image = cover(image, near[..., :3], near[..., 3])
    foot = step(horizon + 22, horizon + 2, y) * step(horizon - 1, horizon + 2, y)
    return image * (1.0 - 0.20 * foot)[..., None]


def yard_ground(rng):
    """Two metres of packed sand with grit and the marks of a rake."""
    size = 512
    rake = np.sin(np.arange(size) / size * 2.0 * np.pi * 22.0)[None, :] * step(-0.2, 1.3, smooth(rng, size, size, 60, 90))
    image = paint(rgb(224, 201, 160), 1.0 + 0.020 * smooth(rng, size, size, 1.0, 1.0) + 0.030 * layered(rng, size, size, 70, 70, 4) + 0.016 * rake)
    image = cover(image, rgb(160, 134, 98), 0.55 * step(2.1, 3.0, smooth(rng, size, size, 1.3, 1.3)))
    return cover(image, rgb(250, 238, 212), 0.55 * step(2.2, 3.0, smooth(rng, size, size, 1.4, 1.4)))


TEXTURES = {
    "Tex_DeskGrain": desk,
    "Tex_DeskEdge": desk_edge,
    "Tex_Linoleum": floor,
    "Tex_WallPlaster": wall,
    "Tex_Ceiling": ceiling,
    "Tex_Trim": trim,
    "Tex_Metal": metal,
    "Tex_Cork": cork,
    "Tex_Chalkboard": chalkboard,
    "Tex_Curtain": curtain,
    "Tex_Door": door,
    "Tex_ClockFace": clock,
    "Tex_Locker": locker,
    "Tex_Schoolyard": schoolyard,
    "Tex_YardGround": yard_ground,
}


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else RESOURCES / "Classroom"
    out.mkdir(parents=True, exist_ok=True)
    for name in sys.argv[2:] or TEXTURES:
        pixels = TEXTURES[name](np.random.default_rng(zlib.crc32(name.encode())))
        Image.fromarray((np.clip(pixels, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8), "RGB").save(out / (name + ".png"), optimize=True)
        print(name, pixels.shape[1], "x", pixels.shape[0])


if __name__ == "__main__":
    main()
