#!/usr/bin/env python3
"""Build the wide title key art, and the backdrop of the other screens, from the game emblem.

The emblem (TD logo, red sun, tower and skyline) keeps its full height. The night sky, clouds,
skyline and dark water are continued to both sides, so that the menu has room beside the logo on
every landscape screen up to 21:9. The outer edges fade to one flat colour, which the title screen
(UITheme.Background) shows around the art.

The backdrop is the same night without the emblem.

Input:  the emblem image (square, 1254 px; the source of Unity/Assets/Icons/AppIcon.png)
Output: Unity/Assets/Resources/Title/TitleArt.jpg, Backdrop.jpg

Usage: python3 Unity/Tools/build_title_art.py <emblem.png>
Requires: Pillow, numpy

Light effects in TitleBackdrop.cs are placed on the art, so update them if EMBLEM_LEFT changes.
"""

import random
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUTPUT = Path(__file__).resolve().parents[1] / "Assets/Resources/Title"
OUT_W, OUT_H = 2560, 1080
EMBLEM_LEFT = 1140  # in output pixels

# Drawn at the emblem's own size, then scaled down. Rows below are in emblem pixels.
SIZE = 1254
SCALE = SIZE / OUT_H
WIDTH = round(OUT_W * SCALE)
X0 = round(EMBLEM_LEFT * SCALE)
X1 = X0 + SIZE
SUN_X = X0 + 740
SEAM = 44  # width over which the emblem's sides blend into the extension

EDGE_COLOR = np.array([2, 3, 8], np.float32)
WATER_COLOR = np.array([3, 4, 9], np.float32)
BEACON_COLOR = (200, 44, 52)
SKY_STOPS = [
    (0, (2, 3, 9)), (330, (4, 5, 12)), (520, (9, 10, 20)), (700, (22, 22, 40)),
    (800, (46, 31, 54)), (870, (84, 36, 54)), (960, (40, 18, 30)), (1254, (3, 4, 9)),
]

rng = np.random.default_rng(7)
random.seed(11)
rows = np.arange(SIZE, dtype=np.float32)[:, None]
cols = np.arange(WIDTH, dtype=np.float32)[None]


def ease(values):
    values = np.clip(values, 0, 1)
    return values * values * (3 - 2 * values)


def bell(values, center, spread):
    return np.exp(-(((values - center) / spread) ** 2))


def noise(cell_x, cell_y, octaves):
    """Smooth random texture of the whole canvas with mean 0 and deviation 1."""
    out = np.zeros((SIZE, WIDTH), np.float32)
    for octave in range(octaves):
        shape = (int(SIZE / cell_y * 2**octave) + 2, int(WIDTH / cell_x * 2**octave) + 2)
        grid = Image.fromarray(rng.random(shape).astype(np.float32))
        out += 0.55**octave * np.asarray(grid.resize((WIDTH, SIZE), Image.BICUBIC))
    return (out - out.mean()) / out.std()


def smooth_rows(values, radius):
    kernel = np.hanning(2 * radius + 1)
    kernel /= kernel.sum()
    padded = np.pad(values, ((radius, radius), (0, 0)), "edge")
    return np.stack([np.convolve(padded[:, c], kernel, "valid") for c in range(3)], 1)


def draw_sky(emblem=None):
    near_sun = bell(cols, SUN_X, 1350)
    stop_rows = [row for row, _ in SKY_STOPS]
    sky = np.stack([np.interp(rows[:, 0], stop_rows, [color[c] for _, color in SKY_STOPS])
                    for c in range(3)], 1)[:, None].astype(np.float32)
    sky = sky * (0.55 + 0.5 * near_sun)[..., None]

    large, small = noise(520, 130, 6), noise(300, 70, 6)
    band = bell(rows, 500 + 60 * np.sin(cols / 420), 120) + 0.55 * bell(rows, 310, 70)
    density = large * 0.8 + small * 0.35
    body = np.clip(density - 0.15, 0, 2) * band * (0.35 + 0.65 * near_sun)
    rim = np.clip(1 - np.abs(density - 0.9) / 0.35, 0, 1) * band * near_sun**1.5
    sky += body[..., None] * np.array([46, 15, 27], np.float32)
    sky += rim[..., None] * np.array([86, 12, 20], np.float32)
    sky *= (1 - 0.45 * np.clip(-small * 0.7 - 0.2, 0, 1) * band)[..., None]

    if emblem is None:
        return Image.fromarray(np.clip(sky, 0, 255).astype(np.uint8))

    # Lead into the emblem's own colours at both seams.
    middle = (X0 + X1) // 2
    for edge, distance, side in (
        (emblem[:, :10], X0 - cols[0], cols[0] < middle),
        (emblem[:, -10:], cols[0] - X1, cols[0] >= middle),
    ):
        amount = ((1 - ease(distance / 260)) * side)[None, :, None]
        sky = sky * (1 - amount) + smooth_rows(edge.mean(1), 22)[:, None] * amount
    return Image.fromarray(np.clip(sky, 0, 255).astype(np.uint8))


def draw_windows(draw, x, width, top, brightness, density):
    step_x, step_y = random.choice([(8, 12), (7, 14), (8, 11)])
    left, right = (x + width * s / 10 for s in sorted(random.sample(range(11), 2)))
    for y in range(top + 16, 890, step_y):
        is_lit_floor = random.random() < 0.3
        for window_x in range(x + 9, x + width - 12, step_x):
            if random.random() >= density * (5.5 if is_lit_floor and left <= window_x <= right else 0.5):
                continue
            color = random.choice([(196, 130, 118), (170, 96, 98), (120, 112, 140)])
            strength = brightness * random.uniform(0.35, 1) * max(0.15, 1 - max(0, y - 780) / 150)
            draw.rectangle([window_x, y, window_x + step_x - 5, y + 3],
                           fill=tuple(int(12 + c * strength) for c in color))


def draw_building(draw, x, width, top, color, brightness=0.0, density=0.0, has_roof=True):
    draw.rectangle([x, top, x + width, SIZE], fill=color)
    if has_roof and width > 45:
        if random.random() < 0.6:
            inset = int(width * random.uniform(0.15, 0.3))
            roof = top - random.randint(8, 18)
            draw.rectangle([x + inset, roof, x + width - inset, top], fill=color)
            for _ in range(random.randint(0, 2)):
                mast = random.randint(x + inset, x + width - inset)
                draw.line([mast, roof - random.randint(8, 22), mast, top], fill=color)
            if random.random() < 0.5:
                right = x + width - inset
                draw.ellipse([right - 3, roof - 2, right, roof + 1], fill=BEACON_COLOR)
        if random.random() < 0.6:
            draw.ellipse([x + width - 3, top - 2, x + width, top + 1], fill=BEACON_COLOR)
        draw.rectangle([x, top, x + 1, 880], fill=tuple(int(c * 1.35) for c in color))
    if density > 0:
        draw_windows(draw, x, width, top, brightness, density)


def draw_skyline(draw, emblem=None):
    for start, end in ((-40, WIDTH + 40),) if emblem is None else ((-40, X0), (X1, WIDTH + 40)):
        x = start
        while x < end:  # far and hazy
            width = random.randint(26, 66)
            draw_building(draw, x, width, random.randint(770, 850), (20, 17, 31), has_roof=False)
            x += width + random.randint(-6, 22)
        x = start
        while x < end:  # towers
            width = random.randint(48, 88)
            top = random.choice([(640, 700), (700, 770), (740, 800)])
            draw_building(draw, x, width, random.randint(*top), (9, 10, 20), 0.8, 0.11)
            x += width + random.choice([random.randint(-14, 10), random.randint(14, 80)])
        x = start
        while x < end:  # low front row, without gaps
            width = random.randint(60, 130)
            draw_building(draw, x, width, random.randint(835, 880), (6, 7, 15), 0.45, 0.07)
            x += width - random.randint(0, 12)

    if emblem is None:
        return

    # The buildings cut off by the emblem's sides go on past them.
    for edge, left, right in ((emblem[:, 1:8], X0 - 56, X0 + 37), (emblem[:, -8:-1], X1 - 18, X1 + 50)):
        column = edge.mean(1)
        light = smooth_rows(column, 2).sum(1)[700:860]
        top = 700 + int(np.argmin(np.diff(light)))
        color = tuple(int(v) for v in column[top + 12:860].mean(0))
        draw_building(draw, left, right - left, top, color, 0.5, 0.05, has_roof=False)


def finish(image, emblem=None):
    art = np.asarray(image.filter(ImageFilter.GaussianBlur(0.6))).astype(np.float32)
    sink = ease((rows - 800) / 190)[..., None]  # street level sinks into black water
    art = art * (1 - sink) + WATER_COLOR * sink
    streaks = np.clip(noise(240, 5, 3) - 0.9, 0, 2) * bell(rows, 1085, 60) * bell(cols, SUN_X, 420)
    art += streaks[..., None] * np.array([70, 8, 12], np.float32)
    art += rng.normal(0, 1.5, (SIZE, WIDTH, 1)) * (0.5 + art.mean(2, keepdims=True) / 30)

    if emblem is not None:
        pixels = np.arange(SIZE) + 0.5
        from_side = np.minimum(pixels, SIZE - pixels)
        mask = (ease(from_side / SEAM)[None] * np.clip(from_side / 12, 0, 1)[:, None])[..., None]
        art[:, X0:X1] = art[:, X0:X1] * (1 - mask) + emblem * mask

    border = ease(np.minimum(cols, WIDTH - 1 - cols) / 300) * ease(np.minimum(rows, SIZE - 1 - rows) / 60)
    art = EDGE_COLOR + (art - EDGE_COLOR) * border[..., None]
    return Image.fromarray(np.clip(art + 0.5, 0, 255).astype(np.uint8))


def save(art, name):
    OUTPUT.mkdir(parents=True, exist_ok=True)
    art.resize((OUT_W, OUT_H), Image.LANCZOS).save(OUTPUT / name, quality=95, subsampling=0)
    print(f"Wrote {OUTPUT / name} ({OUT_W}x{OUT_H})")


def main():
    if len(sys.argv) != 2:
        sys.exit("Usage: python3 Unity/Tools/build_title_art.py <emblem.png>")

    source = Image.open(sys.argv[1]).convert("RGB")
    if source.size != (SIZE, SIZE):
        sys.exit(f"The emblem must be {SIZE}x{SIZE} pixels, not {source.size[0]}x{source.size[1]}.")

    emblem = np.asarray(source).astype(np.float32)
    image = draw_sky(emblem)
    draw_skyline(ImageDraw.Draw(image), emblem)
    save(finish(image, emblem), "TitleArt.jpg")

    image = draw_sky()
    draw_skyline(ImageDraw.Draw(image))
    save(finish(image), "Backdrop.jpg")


if __name__ == "__main__":
    main()
