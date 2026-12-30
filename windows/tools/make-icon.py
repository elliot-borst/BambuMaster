#!/usr/bin/env python3
"""BambuMaster's icon: BambuMaster.ico and AppIcon.png in the Windows app's Assets, and the installer's small pictures.

    python3 windows/tools/make-icon.py        # needs Pillow

A purple gradient tile with a dark printer and its AMS cut into it, in the family of DeviceMaster's
and StarMaster's icons. The same 64-unit geometry and colours as Tray/TrayGlyph.cs, which draws the live tray icon: change
both together. Each size is drawn at 8x and scaled down; up to 24 px the tile keeps a 1 px clear border.
"""
import os

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "src", "BambuMaster.Windows", "Assets")
ART = os.path.join(HERE, "..", "installer", "art")
SIZES = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
# Inno Setup's WizardSmallImageFile at 100 to 250 %.
WIZARD = [(55, 55), (64, 68), (83, 80), (92, 97), (110, 106), (119, 123), (138, 140)]
SS = 8

INK = (0x0F, 0x11, 0x15)
STOPS = [(0xE8, 0x7B, 0xF0), (0xA8, 0x5C, 0xF7), (0x6D, 0x4A, 0xF2)]  # top left, middle, bottom right


def gradient(t):
    a, b, t = (STOPS[0], STOPS[1], t * 2) if t < 0.5 else (STOPS[1], STOPS[2], t * 2 - 1)
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def draw(size):
    s = size * SS
    u = s / 64
    fill = Image.new("RGB", (128, 128))
    fill.putdata([gradient((x + y) / 254) for y in range(128) for x in range(128)])
    mask = Image.new("L", (s, s), 0)
    inset = SS if size <= 24 else 2 * u
    ImageDraw.Draw(mask).rounded_rectangle([inset, inset, s - 1 - inset, s - 1 - inset], radius=14 * u, fill=255)
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    img.paste(fill.resize((s, s), Image.BICUBIC), (0, 0), mask)

    printer = Image.new("L", (s, s), 0)
    d = ImageDraw.Draw(printer)

    def rect(x0, y0, x1, y1, r, v=255):
        d.rounded_rectangle([x0 * u, y0 * u, x1 * u - 1, y1 * u - 1], radius=r * u, fill=v)

    # The AMS on top, its spools as holes where there are pixels for them.
    rect(15, 7, 49, 20, 5)
    if size >= 32:
        for x in (23.5, 32, 40.5):
            d.ellipse([(x - 2.6) * u, 11 * u, (x + 2.6) * u, 16.2 * u], fill=0)
    # The printer: body, window, nozzle, print on the bed.
    rect(10, 22, 54, 57, 5)
    rect(16, 27, 48, 51, 2, 0)
    rect(28, 25, 36, 32, 1)
    d.polygon([(x * u, y * u) for x, y in ((28, 31.5), (36, 31.5), (32, 37))], fill=255)
    rect(22, 43, 42, 52, 1)
    img.paste(Image.new("RGBA", (s, s), INK + (255,)), (0, 0), printer)
    return img.resize((size, size), Image.LANCZOS)


def main():
    images = [draw(n) for n in SIZES]
    images[-1].save(os.path.join(ASSETS, "BambuMaster.ico"), sizes=[(n, n) for n in SIZES], append_images=images[:-1])
    images[-1].save(os.path.join(ASSETS, "AppIcon.png"))
    for w, h in WIZARD:
        side = round(min(w, h) * 0.86)
        icon = draw(side)
        page = Image.new("RGB", (w, h), (255, 255, 255))
        page.paste(icon, ((w - side) // 2, (h - side) // 2), icon)
        page.save(os.path.join(ART, f"small-{w}x{h}.bmp"))
    print("written to", os.path.normpath(ASSETS), "and", os.path.normpath(ART))


if __name__ == "__main__":
    main()
