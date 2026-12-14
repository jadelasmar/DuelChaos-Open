"""Draws every card icon of the game: original simple glyphs made by this script, no copied artwork.

Run from the repository root:  python Tools/make_card_icons.py
  Assets/Cards/Icons/Attributes/<NAME>.png   the attribute badge (SPELL and TRAP for spells and traps)
  Assets/Cards/Icons/Types/<Type>.png        the monster type badge
  Assets/Cards/Icons/Subtypes/<Kind>.png     the spell / trap kind (Normal, Quick, Continuous, Equip, Field, Ritual, Counter)
  Assets/Cards/Icons/LevelOrb.png            the level mark of a card face
  Assets/Art/UI/CardFrames/LevelPip.png      the level mark of the frames
  Assets/Art/UI/Icons/Icon_Quick.png, Icon_Counter.png   the white Quick-Play and Counter marks of the card viewer
  Assets/Cards/Placeholders/<KEY>.png        the art of a card with no picture: the attribute colour with its glyph (monsters), or the
                                             spell / trap colour with the kind glyph (SPELL_Quick, TRAP_Counter; SPELL and TRAP alone)
Each icon is drawn at 512 px and scaled down with a good filter, so the edges are clean at any size the game draws them. The .meta files are not
touched, so every reference keeps working. To add a monster type, add a glyph function and a line in TYPES. Needs Pillow.
"""
import math
import os
from PIL import Image, ImageDraw

BIG, OUT = 512, 256
C = BIG / 2
WHITE = (255, 255, 255, 255)
CLEAR = (0, 0, 0, 0)
REPO = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
ROOT = os.path.join(REPO, "Assets", "Cards", "Icons")
UI = os.path.join(REPO, "Assets", "Art", "UI")


def hexc(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


def darker(c, f=0.72):
    return (int(c[0] * f), int(c[1] * f), int(c[2] * f), 255)


def polar(r, deg, cx=C, cy=C):
    a = math.radians(deg)
    return (cx + r * math.cos(a), cy + r * math.sin(a))


def rot_ell(d, cx, cy, rx, ry, deg, fill=WHITE):
    a = math.radians(deg)
    pts = []
    for i in range(72):
        t = i / 72 * 2 * math.pi
        x, y = rx * math.cos(t), ry * math.sin(t)
        pts.append((cx + x * math.cos(a) - y * math.sin(a), cy + x * math.sin(a) + y * math.cos(a)))
    d.polygon(pts, fill=fill)


def ell(d, cx, cy, rx, ry=None, fill=WHITE):
    ry = rx if ry is None else ry
    d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=fill)


def stroke(d, pts, w, fill=WHITE):
    d.line(pts, fill=fill, width=int(w), joint="curve")
    for p in (pts[0], pts[-1]):
        ell(d, p[0], p[1], w / 2, fill=fill)


def sample(f, a, b, n=48):
    return [f(a + (b - a) * i / (n - 1)) for i in range(n)]


# ---------------------------------------------------------------- glyphs (drawn on a transparent layer; CLEAR cuts holes)

def sun(d):
    ell(d, C, C, 58)
    for i in range(8):
        a = i * 45
        d.polygon([polar(88, a - 11), polar(88, a + 11), polar(150, a)], fill=WHITE)


def moon(d):
    ell(d, C - 10, C, 118)
    ell(d, C + 52, C - 34, 98, fill=CLEAR)


def mountains(d):
    d.polygon([(92, 380), (212, 160), (302, 310), (352, 230), (424, 380)], fill=WHITE)


def drop(d):
    d.polygon([(C, 100), (166, 280), (346, 280)], fill=WHITE)
    ell(d, C, 296, 90)


def flame(d, inner=True):
    pts = [(C, 92), (322, 188), (356, 286), (316, 384), (C, 420), (196, 384), (156, 290), (186, 214), (216, 262), (232, 178)]
    d.polygon(pts, fill=WHITE)
    ell(d, C, 160 + 190, 112, 120)  # round the belly
    if inner:
        d.polygon([(C, 292), (298, 350), (C, 404), (214, 350)], fill=CLEAR)


def wind(d):   # three gusts, each ending in a curl
    for y, x0, x1 in ((178, 96, 330), (256, 140, 396), (334, 96, 300)):
        stroke(d, [(x0, y), (x1, y)], 26)
        d.arc([x1 - 40, y - 80, x1 + 40, y], 90, 330, fill=WHITE, width=26)


def spell(d):
    pts = []
    for i in range(8):
        pts.append(polar(156 if i % 2 == 0 else 44, i * 45 - 90))
    d.polygon(pts, fill=WHITE)


def trap(d):
    stroke(d, [(166, 166), (346, 346)], 54)
    stroke(d, [(346, 166), (166, 346)], 54)


def aqua(d):
    for y0 in (196, 300):
        stroke(d, sample(lambda x, y0=y0: (x, y0 + 34 * math.sin((x - 100) / 312 * 2 * math.pi)), 100, 412), 32)


def paw(d, ox=0, oy=0):
    ell(d, C + ox, 332 + oy, 78, 62)
    for x, y in ((158, 238), (218, 176), (294, 176), (354, 238)):
        ell(d, x + ox, y + oy, 30, 38)



def dinosaur(d):
    ell(d, C, 340, 138, 62)
    ell(d, 378, 288, 34, 34)
    for i in range(5):
        x = 150 + i * 56
        d.polygon([(x - 26, 300), (x, 180 + abs(i - 2) * 24), (x + 26, 300)], fill=WHITE)
    d.polygon([(112, 340), (60, 420), (170, 380)], fill=WHITE)



def dragon(d):
    d.polygon([(100, 360), (146, 150), (214, 236), (C, 108), (298, 236), (366, 150), (412, 360), (C, 300)], fill=WHITE)


def fairy(d):
    rot_ell(d, 176, 200, 62, 118, -28)
    rot_ell(d, 336, 200, 62, 118, 28)
    rot_ell(d, 190, 340, 46, 82, 30)
    rot_ell(d, 322, 340, 46, 82, -30)
    ell(d, C, C + 20, 22, 110)


def fiend(d):
    d.polygon([(120, 110), (216, 224), (136, 270)], fill=WHITE)
    d.polygon([(392, 110), (296, 224), (376, 270)], fill=WHITE)
    ell(d, C, 310, 112, 106)
    d.polygon([(190, 290), (236, 312), (196, 330)], fill=CLEAR)
    d.polygon([(322, 290), (276, 312), (316, 330)], fill=CLEAR)


def fish(d):
    ell(d, 226, C, 130, 78)
    d.polygon([(332, C), (426, 176), (426, 336)], fill=WHITE)
    ell(d, 160, 236, 14, fill=CLEAR)



def machine(d):
    ell(d, C, C, 104)
    for i in range(8):
        a = i * 45
        d.polygon([polar(88, a - 14), polar(88, a + 14), polar(154, a + 11), polar(154, a - 11)], fill=WHITE)
    ell(d, C, C, 46, fill=CLEAR)




def rock(d):
    d.polygon([(122, 310), (164, 190), (262, 134), (356, 178), (398, 292), (336, 392), (186, 392)], fill=WHITE)
    d.line([(262, 134), (250, 252), (330, 318)], fill=CLEAR, width=12)




def spellcaster(d):
    d.polygon([(C, 92), (158, 336), (354, 336)], fill=WHITE)
    ell(d, C, 352, 160, 34)
    ell(d, C + 20, 250, 16, fill=CLEAR)


def pyro(d):
    flame(d, inner=True)



def warrior(d):
    d.polygon([(C, 84), (290, 300), (222, 300)], fill=WHITE)
    d.rectangle([176, 300, 336, 332], fill=WHITE)
    d.rectangle([240, 332, 272, 408], fill=WHITE)
    ell(d, C, 424, 28)


def winged_beast(d):
    d.polygon([(108, 396), (160, 204), (262, 124), (398, 148), (306, 204), (410, 236), (316, 276), (386, 330), (250, 330)], fill=WHITE)




# ---------------------------------------------------------------- spell / trap kinds and the level mark

def bolt(d):   # Quick-Play: a fast bolt
    d.polygon([(300, 92), (166, 288), (246, 288), (214, 424), (352, 212), (270, 212)], fill=WHITE)


def turn_back(d):   # Counter: an arrow that turns back on itself
    d.arc([C - 120, C - 120, C + 120, C + 120], 200, 500, fill=WHITE, width=40)
    tip = polar(120, 200)
    d.polygon([(tip[0] - 60, tip[1] - 6), (tip[0] + 44, tip[1] - 6), (tip[0] - 8, tip[1] + 70)], fill=WHITE)


def loop(d):   # Continuous: two joined rings
    d.ellipse([92, 176, 272, 336], outline=WHITE, width=36)
    d.ellipse([240, 176, 420, 336], outline=WHITE, width=36)


def blade(d):   # Equip: a short blade
    warrior(d)


def ground(d):   # Field: the horizon over level ground
    d.rectangle([96, 318, 416, 350], fill=WHITE)
    d.pieslice([156, 168, 356, 368], 180, 360, fill=WHITE)


def ring(d):   # Ritual: a ring of six points
    d.arc([C - 110, C - 110, C + 110, C + 110], 0, 360, fill=WHITE, width=30)
    for i in range(6):
        ell(d, *polar(110, i * 60 - 90), 26)


def plain(d):   # Normal: one point
    ell(d, C, C, 70)


def level(d):   # the level mark: a cut gem
    d.polygon([(C, 70), (420, C), (C, 442), (92, C)], fill=WHITE)
    d.polygon([(C, 150), (340, C), (C, 362), (172, C)], fill=CLEAR)
    ell(d, C, C, 40)


SUBTYPES = {"Normal": plain, "Quick": bolt, "Continuous": loop, "Equip": blade, "Field": ground, "Ritual": ring, "Counter": turn_back}

ATTRIBUTES = {
    "LIGHT": ("#E8B923", sun), "DARK": ("#5B3FA0", moon), "EARTH": ("#8A5A2B", mountains), "WATER": ("#2E86DE", drop),
    "FIRE": ("#E4472B", flame), "WIND": ("#5FA8C8", wind), "SPELL": ("#1AA39A", spell), "TRAP": ("#B03A8C", trap),
}
# The monster types of the sample cards (a type with no picture simply shows none).
TYPES = {
    "Aqua": aqua, "Beast": paw, "Dinosaur": dinosaur, "Dragon": dragon, "Fairy": fairy, "Fiend": fiend, "Fish": fish, "Machine": machine,
    "Pyro": pyro, "Rock": rock, "Spellcaster": spellcaster, "Warrior": warrior, "Winged_Beast": winged_beast,
}


def badge(circle, colour):
    img = Image.new("RGBA", (BIG, BIG), CLEAR)
    d = ImageDraw.Draw(img)
    rim = darker(colour)
    if circle:
        d.ellipse([16, 16, BIG - 16, BIG - 16], fill=rim)
        d.ellipse([34, 34, BIG - 34, BIG - 34], fill=colour)
    else:
        d.rounded_rectangle([16, 16, BIG - 16, BIG - 16], radius=96, fill=hexc("#5A6190"))
        d.rounded_rectangle([34, 34, BIG - 34, BIG - 34], radius=82, fill=colour)
    return img


def make(path, circle, colour, glyph, size=OUT):
    base = badge(circle, colour)
    layer = Image.new("RGBA", (BIG, BIG), CLEAR)
    glyph(ImageDraw.Draw(layer))
    base.alpha_composite(layer)
    save(base, path, size)


def mark(path, glyph, size=256):   # a white glyph on nothing: the UI tints it
    layer = Image.new("RGBA", (BIG, BIG), CLEAR)
    glyph(ImageDraw.Draw(layer))
    save(layer, path, size)


def placeholder(path, colour, glyph):   # a square art window: the colour from light (top) to dark (bottom), the glyph large and faint
    img = Image.new("RGBA", (BIG, BIG), CLEAR)
    d = ImageDraw.Draw(img)
    top, bottom = colour, darker(colour, 0.55)
    for y in range(BIG):
        t = y / (BIG - 1)
        d.line([(0, y), (BIG, y)], fill=tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,))
    layer = Image.new("RGBA", (BIG, BIG), CLEAR)
    glyph(ImageDraw.Draw(layer))
    faint = Image.new("RGBA", (BIG, BIG), (255, 255, 255, 0))
    faint.putalpha(layer.getchannel("A").point(lambda a: a * 0.42))
    img.alpha_composite(faint)
    save(img, path, 256)


def save(img, path, size):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.resize((size, size), Image.LANCZOS).save(path)


def main():
    for name, (colour, glyph) in ATTRIBUTES.items():
        make(os.path.join(ROOT, "Attributes", name + ".png"), True, hexc(colour), glyph)
    for name, glyph in TYPES.items():
        make(os.path.join(ROOT, "Types", name + ".png"), False, hexc("#3B4066"), glyph)
    for name, glyph in SUBTYPES.items():
        make(os.path.join(ROOT, "Subtypes", name + ".png"), True, hexc("#3B4066"), glyph, 256)
    make(os.path.join(ROOT, "LevelOrb.png"), True, hexc("#D9822B"), level)
    make(os.path.join(UI, "CardFrames", "LevelPip.png"), True, hexc("#D9822B"), level, 256)
    mark(os.path.join(UI, "Icons", "Icon_Quick.png"), bolt)
    mark(os.path.join(UI, "Icons", "Icon_Counter.png"), turn_back)
    places = os.path.join(REPO, "Assets", "Cards", "Placeholders")
    for name, (colour, glyph) in ATTRIBUTES.items():
        placeholder(os.path.join(places, name + ".png"), hexc(colour), glyph)
    for category in ("SPELL", "TRAP"):
        for kind, glyph in SUBTYPES.items():
            placeholder(os.path.join(places, category + "_" + kind + ".png"), hexc(ATTRIBUTES[category][0]), glyph)
    print("wrote", len(ATTRIBUTES) + len(TYPES) + len(SUBTYPES) + 4, "icons and", len(ATTRIBUTES) + 2 * len(SUBTYPES), "placeholders")


if __name__ == "__main__":
    main()
