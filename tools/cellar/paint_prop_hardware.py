"""Paint the cellar's hammered metal, coffer plate and fitted oak barrel heads."""
from pathlib import Path
from PIL import Image, ImageDraw


def main():
    # Broad hammer facets and a few short pits survive distance mipmapping.
    # The mesh supplies the iron, brass and pewter colors and fixed face light.
    size = 48
    swatch = Image.new("RGB", (size, size), "#c0beb9")
    draw = ImageDraw.Draw(swatch)
    for row in range(5):
        for col in range(5):
            seed = (col * 13 + row * 7 + row * col * 3) % 17
            x = col * 10 + seed % 4
            y = row * 10 + seed % 5
            tone = ("#b1afa9", "#c9c7c1", "#b8b5ae", "#cfcdc6")[seed % 4]
            for dx in (0,-size):
                for dy in (0,-size):
                    left, top = x+dx, y+dy
                    draw.polygon([(left,top+2),(left+2,top),(left+6,top),
                                  (left+7,top+2),(left+4,top+4),(left+1,top+4)],fill=tone)
                    if seed % 4 == 0:
                        draw.line([(left+3,top+4),(left+5,top+3)], fill="#aaa79f")
    target = Path(__file__).resolve().parents[2] / "game/assets/cellar/redrawn"
    swatch.save(target / "prop_hardware.png", optimize=True)

    plate = Image.new("RGB",(64,44),"#898c74")
    draw = ImageDraw.Draw(plate)
    draw.polygon([(0,0),(46,0),(15,23),(3,39),(0,39)], fill="#aaa992")
    draw.polygon([(52,2),(63,2),(63,8),(21,42),(11,42)], fill="#9d9e87")
    draw.polygon([(45,29),(60,14),(62,14),(62,40),(39,40)], fill="#7b806b")
    draw.line([(3,38),(3,4),(60,4)],fill="#b8b49b",width=1)
    draw.line([(3,39),(60,39),(60,5)],fill="#6f7463",width=1)
    for x,y in [(8,6),(54,6),(8,35),(54,35)]:
        draw.rectangle((x,y,x+2,y+2),fill="#686952")
        draw.point((x,y),fill="#c9bb93")
    for x,y in [(13,12),(21,32),(48,24),(36,9),(43,36),(27,17)]:
        draw.line((x,y,x+3,y-1),fill="#b3b09a")
    plate.save(target/"chest_plate.png",optimize=True)

    grain = Image.open(target/"ceiling.png").convert("RGB")
    head = Image.new("RGB",(64,64))
    for i in range(5):
        x,y = (i*13)%43, (9+i*19)%88
        h = 12 if i<4 else 16
        board = grain.crop((x,y,x+68,y+h)).resize((64,h),Image.Resampling.NEAREST)
        head.paste(board,(0,i*12))
    draw = ImageDraw.Draw(head)
    for y in (12,24,36,48):
        draw.line((0,y,63,y),fill="#563d2e")
        draw.line((6,y+1,36,y+1),fill="#997347")
    for x,y in [(16,18),(48,19),(11,42),(48,42)]:
        draw.line((x,y,x+1,y),fill="#59442e")
    head.save(target/"cask_head.png",optimize=True)


if __name__ == "__main__":
    main()
