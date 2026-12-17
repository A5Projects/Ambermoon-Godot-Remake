"""Fit the four painted character masters to the animation in lab 3."""
from argparse import ArgumentParser
from pathlib import Path

import numpy as np
from PIL import Image

TOOLS = Path(__file__).resolve().parent
TOWN = TOOLS.parents[1] / "game/art/town"
MASTERS = TOOLS / "paintings/people"
SCALE = 2
NAMES = ("elder", "youth", "outlaw", "sandire")


def original_frames(info):
    with Image.open(TOWN / "original" / f"object_{info:02}.png") as strip:
        return np.split(np.array(strip), 3, axis=1)


def registration(frame):
    # 6 is the flat umber drop shadow as well as a few deep costume shadows.
    # Excluding it keeps boot and hem coordinates independent of the ground.
    costume = (frame != 0) & (frame != 6)
    ys, xs = np.where(costume)
    return costume, (xs.min(), ys.min(), xs.max()+1, ys.max()+1)


def prepare_masters(lineup):
    with Image.open(lineup) as im:
        pixels = np.array(im.convert("RGBA"))
    for i, name in enumerate(NAMES):
        x0, x1 = round(i * pixels.shape[1]/4), round((i+1) * pixels.shape[1]/4)
        patch = pixels[:, x0:x1].copy()
        mask = patch[:,:,3] >= 180
        # Ignore isolated near-transparent pixels in the gutter.
        xs = np.where(mask.sum(axis=0) > 4)[0]
        ys = np.where(mask.sum(axis=1) > 4)[0]
        patch = Image.fromarray(patch[ys.min():ys.max()+1, xs.min():xs.max()+1])
        _, (left, top, right, bottom) = registration(original_frames(28+i)[1])
        patch = patch.resize((SCALE*(right-left), SCALE*(bottom-top)), Image.Resampling.BOX)
        alpha = patch.getchannel("A").point(lambda v: 255 if v >= 128 else 0)
        # Each master shares its palette across all three cels; fixed game
        # pixels and clean alpha avoid speckles when the billboard turns.
        rgb = patch.convert("RGB").quantize(48, dither=Image.Dither.NONE).convert("RGBA")
        rgb.putalpha(alpha)
        rgb.save(MASTERS / (name+".png"), optimize=True)


def animated_pose(master, original, neutral):
    costume, _ = registration(original)
    _, (bx, by, br, _) = registration(neutral)
    h, w = original.shape
    yy, xx = np.mgrid[:h*SCALE, :w*SCALE]
    x = xx - bx*SCALE
    y = yy - by*SCALE
    height, width = master.shape[:2]
    split = (bx+br)//2
    soles = [np.where(side)[0].max() for side in (costume[:,:split], costume[:,split:])]
    # The lower boot in the original cel carries the weight. Keep that boot
    # at its neutral baseline; the other boot lifts into the passing pose.
    # Joint motion ends at the hip so the shoulders and head stay registered.
    difference = soles[0] - soles[1]
    step = np.sign(difference)
    lift = min(10, 2 + abs(difference)) if step else 0
    side = np.clip((x/width - .5)/.18, -1, 1)
    passing = (1 + step*side)*.5
    knee = np.clip((y/height - .57)/.24, 0, 1)
    src_y = y + knee*passing*lift
    # Only the outer forearms counter-swing. Faces, shoulders and the centre
    # of the coat come from exactly the same pixels on every frame.
    sleeve = np.clip((abs(x/width-.5)-.28)/.12, 0, 1)
    forearm = np.clip((y/height-.34)/.12, 0, 1) * np.clip((.65-y/height)/.10, 0, 1)
    src_y -= step*side*sleeve*forearm*min(3,lift*.45)
    # The passing knee draws slightly inward while the supporting leg stays put.
    src_x = x + side*passing*knee*min(3, lift*.35)
    px, py = np.rint(src_x).astype(int), np.rint(src_y).astype(int)
    inside = (px >= 0) & (py >= 0) & (px < width) & (py < height)
    color = np.zeros((h*SCALE,w*SCALE,4),dtype=np.uint8)
    shadow = np.repeat(np.repeat(original==6,SCALE,0),SCALE,1) & (yy >= h*SCALE*.84)
    color[shadow] = (51,42,37,100)
    rgba = master[py[inside],px[inside]]
    row,col = np.where(inside)
    opaque = rgba[:,3] > 0
    color[row[opaque],col[opaque]] = rgba[opaque]
    return Image.fromarray(color)


def bake():
    for i,name in enumerate(NAMES):
        with Image.open(MASTERS/(name+".png")) as im:
            master = np.array(im.convert("RGBA"))
        frames = original_frames(28+i)
        poses = [animated_pose(master, frame, frames[1]) for frame in frames]
        w,h = poses[0].size
        strip = Image.new("RGBA",(w*len(poses),h))
        for index,cel in enumerate(poses):
            strip.paste(cel,(w*index,0))
        strip.save(TOWN / "people" / f"object_{28+i:02}.png", optimize=True)


if __name__ == "__main__":
    args = ArgumentParser(description=__doc__)
    args.add_argument("--prepare", type=Path, help="Register a newly painted four-person transparent lineup")
    options=args.parse_args()
    if options.prepare:
        prepare_masters(options.prepare)
    bake()
