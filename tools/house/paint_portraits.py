"""Fit the player and Grandfather portrait studies to two Amiga portrait pixels per axis."""
from pathlib import Path

from PIL import Image, ImageEnhance


ROOT = Path(__file__).resolve().parent
ART = ROOT.parents[1] / "game/art/house"
INKS = """
1c191a 2b2926 3a3933 4d4a3e 646257 817d6e a49e8c c6bfaa e3dcc8 f7e9cd
342222 553020 714329 8e5536 ab7049 c18a5e dba67b ebbe92 f3d2a8
543a22 795127 9b682d b8863d d7a54c edc36b f8d78e
582c30 7d3937 a74d42 435860 98aaa2
""".split()


def main():
    palette = Image.new("P", (1, 1))
    colors = bytes.fromhex("".join(INKS))
    palette.putpalette(colors + colors[:3] * (256 - len(INKS)))
    for who in ("hero", "grandfather"):
        with Image.open(ROOT / "paintings/portraits" / f"{who}.png") as source:
            face = source.convert("RGBA").resize((64, 68), Image.Resampling.LANCZOS)
        edge = face.getchannel("A").point(lambda a: 255 if a >= 128 else 0)
        ink = ImageEnhance.Color(face.convert("RGB")).enhance(.88)
        portrait = ink.quantize(palette=palette, dither=Image.Dither.NONE).convert("RGBA")
        portrait.putalpha(edge)
        portrait.save(ART / f"redrawn_{who}.png", optimize=True)


if __name__ == "__main__":
    main()
