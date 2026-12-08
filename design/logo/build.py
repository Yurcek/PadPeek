"""Builds every PadPeek logo SVG from exact geometry.  Run:  python design/logo/build.py

Symbol (256 grid): a P whose bowl is a ring and whose counter holds a thumbstick cap
shifted forward, like an eye peeking.  Wordmark: monoline letters built from the same
rings and round-ended stems.  No fonts involved.
"""
import math
import os

OUT = os.path.dirname(os.path.abspath(__file__))

INK = "#0E1320"
BLUE = "#4C8DFF"
WHITE = "#FFFFFF"


def f(v):
    return ("%.2f" % v).rstrip("0").rstrip(".")


# ------------------------------------------------------------------ primitives

def ring(cx, cy, R, r):
    """Annulus as one evenodd path."""
    return ("M{0} {1}A{2} {2} 0 1 1 {3} {1}A{2} {2} 0 1 1 {0} {1}Z"
            "M{4} {1}A{5} {5} 0 1 0 {6} {1}A{5} {5} 0 1 0 {4} {1}Z").format(
        f(cx + R), f(cy), f(R), f(cx - R), f(cx + r), f(r), f(cx - r))


def stem(x, w, top, bottom, round_top=True, round_bottom=True):
    h = w / 2
    d = "M{} {}".format(f(x), f(top + h if round_top else top))
    d += "A{0} {0} 0 0 1 {1} {2}".format(f(h), f(x + w), f(top + h)) if round_top else "H{}".format(f(x + w))
    d += "V{}".format(f(bottom - h if round_bottom else bottom))
    d += "A{0} {0} 0 0 1 {1} {2}".format(f(h), f(x), f(bottom - h)) if round_bottom else "H{}".format(f(x))
    return d + "Z"


def capsule(p1, p2, w):
    """Straight stroke with round ends, as a filled path."""
    (x1, y1), (x2, y2) = p1, p2
    L = math.hypot(x2 - x1, y2 - y1)
    dx, dy = (x2 - x1) / L, (y2 - y1) / L
    nx, ny = -dy * w / 2, dx * w / 2
    h = f(w / 2)
    return ("M{} {}L{} {}A{h} {h} 0 0 0 {} {}L{} {}A{h} {h} 0 0 0 {} {}Z").format(
        f(x1 + nx), f(y1 + ny), f(x2 + nx), f(y2 + ny), f(x2 - nx), f(y2 - ny),
        f(x1 - nx), f(y1 - ny), f(x1 + nx), f(y1 + ny), h=h)


def circle(cx, cy, r, fill):
    return '<circle cx="{}" cy="{}" r="{}" fill="{}"/>'.format(f(cx), f(cy), f(r), fill)


def path(d, fill, evenodd=False):
    return '<path d="{}" fill="{}"{}/>'.format(d, fill, ' fill-rule="evenodd"' if evenodd else "")


def svg(view, body, title):
    return ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="{}">\n  <title>{}</title>\n  {}\n</svg>\n'
            .format(view, title, "\n  ".join(body)))


def save(name, text):
    with open(os.path.join(OUT, name), "w", encoding="utf-8") as fh:
        fh.write(text)


# ------------------------------------------------------------------ symbol

# Regular cut (32 px and up): bowl ring R80/r48 at (128,112); stem 32 wide, tangent to the
# counter, round foot at 224; cap r22 shifted +14 so it "looks" forward.
REGULAR = dict(cx=128, cy=112, R=80, r=48, stem_x=48, foot=224, cap_r=22, cap_dx=14)
# Small cut (16-24 px), on the 16-unit pixel grid: 2 px ring and stem, 4 px cap, 1 px air.
SMALL = dict(cx=128, cy=112, R=96, r=64, stem_x=32, foot=240, cap_r=32, cap_dx=16)


def symbol_parts(g, ink, cap):
    w = g["R"] - g["r"]
    return [
        path(ring(g["cx"], g["cy"], g["R"], g["r"]), ink, evenodd=True),
        path(stem(g["stem_x"], w, g["cy"], g["foot"], round_top=False), ink),
        circle(g["cx"] + g["cap_dx"], g["cy"], g["cap_r"], cap),
    ]


def symbol(g, ink, cap, title="PadPeek"):
    return svg("0 0 256 256", symbol_parts(g, ink, cap), title)


# ------------------------------------------------------------------ wordmark

S = 24            # stroke
BASE, XH, CAP = 200, 80, 40
XR, XRI = 60, 36  # x-height ring
PR, PRI = 48, 24  # cap P bowl
MID = (BASE + XH) / 2


def letter_P(x):
    cy = CAP + PR
    return [ring(x + PR, cy, PR, PRI), stem(x, S, cy, BASE, round_top=False)]


def letter_a(cx, tall=False):
    return [ring(cx, MID, XR, XRI), stem(cx + XRI, S, CAP if tall else XH, BASE)]


def letter_e(cx):
    t = math.radians(50)  # terminal angle below the bar
    ox, oy = cx + XR * math.cos(t), MID + XR * math.sin(t)
    ix, iy = cx + XRI * math.cos(t), MID + XRI * math.sin(t)
    bowl = ("M{} {}A{R} {R} 0 1 0 {} {}A{h} {h} 0 0 0 {} {}A{r} {r} 0 1 1 {} {}Z").format(
        f(cx + XR), f(MID), f(ox), f(oy), f(ix), f(iy), f(cx + XRI), f(MID),
        R=f(XR), r=f(XRI), h=f(S / 2))
    bar = "M{} {}H{}V{}H{}Z".format(f(cx - XRI - 4), f(MID - S / 2), f(cx + math.sqrt(XR * XR - (S / 2) ** 2)), f(MID + S / 2), f(cx - XRI - 4))
    return [bowl, bar]


def letter_k(x):
    j = (x + S / 2, MID)
    reach = 48
    return [stem(x, S, CAP, BASE),
            capsule(j, (j[0] + reach, MID - reach), S),
            capsule(j, (j[0] + reach, MID + reach), S)]


# positions set by optical spacing: rounds sit closer than straights
WORD = (letter_P(0) + letter_a(164) + letter_a(294, tall=True) + letter_P(374)
        + letter_e(538) + letter_e(662) + letter_k(734))
WORD_W = 806


def wordmark_parts(fill, tx=0.0, ty=0.0, scale=1.0):
    g = '<g transform="translate({} {}) scale({})">'.format(f(tx), f(ty), f(scale))
    return [g] + ["  " + path(d, fill, evenodd=True) for d in WORD] + ["</g>"]


# ------------------------------------------------------------------ app icon

def icon(small=False):
    g = SMALL if small else REGULAR
    k = 0.8 if small else 0.72
    tile = ('<rect x="{0}" y="{0}" width="{1}" height="{1}" rx="{2}" fill="url(#t)"/>'
            .format(f(0 if small else 8), f(256 if small else 240), f(48 if small else 56)))
    grad = ('<defs><linearGradient id="t" x1="0" y1="0" x2="0" y2="1">'
            '<stop offset="0" stop-color="#5E9BFF"/><stop offset="1" stop-color="#3B78F0"/>'
            '</linearGradient></defs>')
    mark = ['<g transform="translate(128 128) scale({}) translate(-128 -128)">'.format(f(k))]
    mark += ["  " + p for p in symbol_parts(g, WHITE, INK)] + ["</g>"]
    return svg("0 0 256 256", [grad, tile] + mark, "PadPeek app icon")


# ------------------------------------------------------------------ write

def main():
    save("symbol.svg", symbol(REGULAR, INK, BLUE))
    save("symbol-on-dark.svg", symbol(REGULAR, WHITE, BLUE))
    save("symbol-black.svg", symbol(REGULAR, "#000000", "#000000"))
    save("symbol-white.svg", symbol(REGULAR, WHITE, WHITE))
    save("symbol-small.svg", symbol(SMALL, INK, BLUE, "PadPeek (16-24 px)"))
    save("symbol-small-on-dark.svg", symbol(SMALL, WHITE, BLUE, "PadPeek (16-24 px)"))

    save("wordmark.svg", svg("-24 16 854 208", wordmark_parts(INK), "PadPeek"))
    save("wordmark-white.svg", svg("-24 16 854 208", wordmark_parts(WHITE), "PadPeek"))

    # horizontal lockup: wordmark cap height = 2/3 of the symbol, centred on it, 48 apart
    for name, ink in (("lockup-horizontal.svg", INK), ("lockup-horizontal-on-dark.svg", WHITE)):
        body = symbol_parts(REGULAR, ink, BLUE) + wordmark_parts(ink, 256, 32, 0.8)
        save(name, svg("24 0 901 256", body, "PadPeek"))

    # stacked lockup
    w = 460
    for name, ink in (("lockup-stacked.svg", INK), ("lockup-stacked-on-dark.svg", WHITE)):
        body = (['<g transform="translate({} 0)">'.format(f((w - 256) / 2))]
                + ["  " + p for p in symbol_parts(REGULAR, ink, BLUE)] + ["</g>"]
                + wordmark_parts(ink, (w - WORD_W * 0.5) / 2, 236, 0.5))
        save(name, svg("0 8 {} 352".format(w), body, "PadPeek"))

    save("icon.svg", icon())
    save("icon-small.svg", icon(small=True))
    print("SVGs written to", OUT)


if __name__ == "__main__":
    main()
