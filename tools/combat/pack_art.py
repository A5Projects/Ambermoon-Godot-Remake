"""Verify the release-indexed strips and write one palette-swappable bank for Godot."""
import io
import json
import struct
import sys
import zlib
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

import numpy as np
from PIL import Image

scratch, lab, out = map(Path, sys.argv[1:])
monsters = json.loads((out / 'sprites.json').read_text())
backgrounds = json.loads((out / 'backgrounds.json').read_text())
palettes = {int(p.stem.split('-')[1]): np.fromfile(p, np.uint8).reshape(-1, 4)[:32, :3]
            for p in scratch.glob('palette-*.raw')}
scenes = {(s['graphic'], p) for bank in backgrounds.values() for s in bank for p in s['palettes']}
used_palettes = sorted({p for _, p in scenes})
classic = lab / 'textures/combat'
advanced = out.parent.name == "advanced"
reference = Path(__file__).resolve().parents[3] / "Ambermoon-Remaster-Lab/amberdata"
restored = reference / "hd/textures/combat" if advanced else lab / "hd/textures/combat"


def indexed_png(pixels, palette):
    image = Image.frombytes('P', (pixels.shape[1], pixels.shape[0]), pixels.tobytes())
    image.putpalette(palette.tobytes())
    result = io.BytesIO()
    image.save(result, format='PNG', transparency=0, bits=8)
    encoded = result.getvalue()
    assert encoded[37:41] == b'PLTE' and int.from_bytes(encoded[33:37], 'big') == 768
    return encoded


def png_palette(colors):
    table = np.zeros((256, 3), np.uint8)
    table[:len(colors)] = colors
    data = table.tobytes()
    return data + struct.pack('>I', zlib.crc32(b'PLTE' + data))


def write_palettes(archive, name, table):
    # Each entry replaces the 768 palette bytes and their PNG CRC. Keep compressed
    # scanlines shared between day, twilight and night, including indoor palettes.
    rows = bytearray((max(used_palettes) + 1) * 772)
    for pid in used_palettes:
        rows[pid*772:(pid+1)*772] = png_palette(table(pid))
    archive.writestr(name, rows)


def redrawn_sprite(im, native_indices, representative, frames):
    # Carry the actual Amiga pen through both per-frame EPX passes. Two pens
    # can share RGB in the Lab preview and separate again at night.
    rgb=representative.astype(np.uint32)
    colors=rgb[:,0] | rgb[:,1]<<8 | rgb[:,2]<<16 | np.uint32(0xff000000)
    colors[0]=0
    def epx(pens):
        up=np.vstack((pens[:1],pens[:-1])); down=np.vstack((pens[1:],pens[-1:]))
        left=np.hstack((pens[:,:1],pens[:,:-1])); right=np.hstack((pens[:,1:],pens[:,-1:]))
        corners=(colors[left]!=colors[right]) & (colors[up]!=colors[down])
        out=np.empty((2*pens.shape[0],2*pens.shape[1]),np.uint8)
        for y,x,a,b in ((0,0,left,up),(0,1,up,right),(1,0,left,down),(1,1,down,right)):
            out[y::2,x::2]=np.where(corners & (colors[a]==colors[b]),a,pens)
        return out
    pens=np.hstack([epx(epx(frame)) for frame in np.hsplit(native_indices,frames)]).astype(np.uint32)
    pixel=np.asarray(im.convert('RGBA')).view('<u4').reshape(pens.shape)
    assert np.array_equal(pixel>>24!=0,pens!=0),im.filename
    keys, inverse=np.unique(np.where(pens, (pixel & 0xffffff) | (pens<<24), 0),return_inverse=True)
    assert keys[0]==0 and len(keys)<=256,im.filename
    indices=inverse.reshape(pens.shape).astype(np.uint8)
    pens=keys>>24
    palette=np.column_stack([keys>>shift & 255 for shift in (0,8,16)]).astype(np.int16)
    delta=palette-representative[pens]
    return indices, lambda pid: np.clip(palettes[pid][pens] + delta, 0, 255)


archive_path = out / 'encounters.bin'
temporary = archive_path.with_suffix('.tmp')
with ZipFile(temporary, 'w', compression=ZIP_DEFLATED, compresslevel=6) as archive:
    write_palettes(archive, 'native.pal', lambda pid: palettes[pid])
    for m in monsters:
        mid, frames = m['id'], int(m['frames'])
        name = f'monster_{mid:03}.png'
        pixels = np.fromfile(scratch / f'monster-{mid}.raw', np.uint8).reshape(m['height'], m['width']*frames)
        assert 0 < pixels.max() < 32 and (out / f"token_{m['icon']}.png").exists(), mid
        assert all(0 <= n < frames for seq in m['animations'] for n in seq), mid
        original = np.asarray(Image.open(classic / name).convert('RGBA'))
        assert original.shape[:2] == pixels.shape and np.array_equal(original[:, :, 3] != 0, pixels != 0), mid
        # Compare actual pixels, including monsters that share a graphic but use different pens.
        used, first = np.unique(pixels, return_index=True)
        used, first = used[used != 0], first[used != 0]
        # The Lab exporter may also have applied a monster's custom palette when
        # painting its reference image. Read its painted shade for each original
        # pen; the production renderer supplies the true scene palette at runtime.
        representative = np.zeros((32,3), np.int16)
        representative[used] = original.reshape(-1, 4)[first, :3]
        assert np.array_equal(original[pixels != 0, :3], representative[pixels[pixels != 0]]), mid
        palette = np.zeros((256, 3), np.uint8)
        palette[:32] = representative
        archive.writestr(f'{mid}/native.png', indexed_png(pixels, palette))
        if advanced:
            baseline = reference / "textures/combat" / name
            same_pixels = baseline.is_file() and np.array_equal(original, np.asarray(Image.open(baseline).convert("RGBA")))
            if not same_pixels or not (restored / name).is_file():
                archive.writestr(f'{mid}/redrawn.png', indexed_png(pixels, palette))
                write_palettes(archive, f'{mid}/redrawn.pal', lambda pid: palettes[pid])
                continue
        with Image.open(restored / name) as hd:
            assert hd.size == (pixels.shape[1]*4, pixels.shape[0]*4)
            high, table = redrawn_sprite(hd, pixels, representative,frames)
            p = np.zeros((256,3), np.uint8)
            p[:len(table(used_palettes[0]))] = table(used_palettes[0])
            archive.writestr(f'{mid}/redrawn.png', indexed_png(high,p))
            write_palettes(archive, f'{mid}/redrawn.pal', table)
    for graphic, pid in sorted(scenes):
        name = f'bg_g{graphic:02}_p{pid:02}.png'
        pixels = np.fromfile(scratch / f'scene-{graphic}.raw', np.uint8).reshape(95, 320)
        rgb=palettes[pid][pixels].astype(np.uint8)
        native=io.BytesIO()
        Image.fromarray(rgb).save(native,format="PNG")
        if (classic/name).is_file():
            assert np.array_equal(np.asarray(Image.open(classic/name).convert('RGB')), rgb), name
            archive.write(classic/name, 'native/'+name)
        else:
            archive.writestr('native/'+name,native.getvalue())
        base_native=reference/"textures/combat"/name
        if not advanced:
            assert (classic/name).is_file() and (restored/name).is_file(), name
        if (restored/name).is_file() and (not advanced or (base_native.is_file() and
                np.array_equal(np.asarray(Image.open(base_native).convert("RGB")),rgb))):
            with Image.open(restored/name) as image:
                assert image.size==(1280,380), name
                image.verify()
            archive.write(restored/name,'redrawn/'+name)
        else:
            archive.writestr('redrawn/'+name,native.getvalue())

print(f'Validated {len(monsters)} animated monsters in both modes, {len(scenes)} palette/scene pairs and all {len(used_palettes)} release palettes.')
roster=json.loads((out/'roster.json').read_text())
drawable={m['id'] for m in monsters}
assert all(not id or id in drawable for group in roster['groups'].values() for id in group)
if advanced:
    # Publish only changed files. Identical images use the existing Original bank.
    original=out.parents[1]/'combat/encounters.bin'
    with ZipFile(temporary) as produced, ZipFile(original) as base, ZipFile(archive_path,'w',compression=ZIP_DEFLATED) as delta:
        base_files={i.filename:(i.file_size,i.CRC) for i in base.infolist()}
        for entry in produced.infolist():
            if base_files.get(entry.filename)!=(entry.file_size,entry.CRC):
                delta.writestr(entry.filename,produced.read(entry))
    temporary.unlink()
    sys.exit(0)
with ZipFile(out.parent/'world/world.bin') as world:
    maps=[json.loads(world.read(n)) for n in world.namelist() if n.startswith('maps/')]
    sectors={k:json.loads(world.read(k)) for k in world.namelist() if k.startswith(('tiles/','labs/'))}
    actors=event_count=0
    for m in maps:
        labyrinth=m['type']=='Map3D'
        bank=backgrounds['Labyrinth' if labyrinth else 'Flat']
        for actor in m['characters']:
            if actor['type']!='Monster': continue
            assert 0<=actor['combatBg']<len(bank) and str(actor['actorId']) in roster['groups'],(m['id'],actor)
            actors+=1
        fights=[e for e in m['events'] if e['type']=='StartBattle']
        assert all(str(e['monsterGroupIndex']) in roster['groups'] for e in fights),m['id']
        event_count+=len(fights)
        if labyrinth:
            assert 0<=sectors[f"labs/{m['labdata']}-{m['palette']}.json"]['defaultCombatBg']<len(bank)
        else:
            tiles=sectors[f"tiles/{m['tileset']}-{m['palette']}.json"]
            indices={t['index']:t['flags']>>28 for t in tiles['icons']}
            assert all(i==0 or 0<=indices[i]<len(bank) for i in set(a or b for a,b in zip(m['back'],m['front'])))
temporary.replace(archive_path)
print(f"Verified the drawable references of {len(roster['groups'])} groups, {actors} map monster placements and {event_count} StartBattle records across {len(maps)} maps.")
