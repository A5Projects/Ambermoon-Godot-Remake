"""Repaint lab 7 and 8 elevations in their source UV coordinates. Run after bake.py."""
from io import BytesIO
from pathlib import Path
from zipfile import ZipFile
import json
import heapq
import hashlib
import numpy as np
from PIL import Image, ImageDraw, ImageOps
from scipy import ndimage as nd

PORT = Path(__file__).resolve().parents[2]
GAME = PORT / "game"
OUT = GAME / "art/world/surfaces"
S = 3
NEAR = Image.Resampling.NEAREST
BOX = Image.Resampling.BOX
stone = Image.open(GAME / "assets/cellar/redrawn/wall_01.png").convert("L")
# Interior chisel facets from five separate painted stones in Grandfather's cellar.
faces = [stone.crop(box) for box in [(61,38,151,55),(135,102,212,117),(42,71,91,86),
                                     (109,72,177,89),(133,8,198,23)]]
plate = Image.open(PORT / "tools/town/paintings/environment/stone-oak-street-tiles.png").convert("RGB")
oak = plate.crop((508,24,966,466)).convert("L")


def up(field, smooth=0):
    a = np.repeat(np.repeat(field.astype(float), S, 0), S, 1)
    return nd.gaussian_filter(a, smooth, mode="wrap") if smooth else a


def ramp(light, colors, levels):
    vals = np.array([tuple(bytes.fromhex(c)) for c in colors.split()])
    light = np.round(np.clip(light, 0, 1)*levels)/levels
    return np.stack([np.interp(light, np.linspace(0,1,len(vals)), v) for v in vals.T], -1)


def mix(base, fill, alpha):
    amount = np.clip(alpha,0,1)[...,None]
    return base * (1-amount) + fill * amount


def finish(paint, src):
    rgb = Image.fromarray(np.uint8(np.clip(paint,0,255))).quantize(64,dither=Image.Dither.NONE).convert("RGBA")
    rgb.putalpha(src.getchannel("A").resize(rgb.size,NEAR))
    return rgb


def donor_field(shape, seed):
    h,w = shape
    donor = ImageOps.autocontrast(faces[seed%len(faces)])
    if seed%2: donor = ImageOps.mirror(donor)
    return np.asarray(donor.resize((w,h),BOX),float)/255


def block_faces(rgb, floor):
    """Partition a repeating wall along its inked joints, around intact stone cores."""
    h,w,_=rgb.shape
    r,g,b=rgb.transpose(2,0,1)
    dark=nd.gaussian_filter((g<50).astype(float),.8,mode="wrap")
    clearance=nd.distance_transform_edt(np.tile(dark<.24,(3,3)))[h:2*h,w:2*w]
    score=clearance+nd.gaussian_filter((r*.30+g*.54+b*.16-70)/45,.8,mode="wrap")
    y,x=np.indices((h,w))
    filled=np.zeros((h,w),bool)
    region=np.zeros((h,w),int)
    best=np.full((h,w),np.inf)
    frontier=[]
    anchors=[]
    for flat in np.argsort(-score.ravel()):
        cy,cx=divmod(flat,w)
        if score[cy,cx] < 2: break
        if filled[cy,cx]: continue
        anchors.append((cy,cx))
        region[cy,cx]=len(anchors);best[cy,cx]=0
        heapq.heappush(frontier,(0,cy,cx))
        dx=np.minimum(abs(x-cx),w-abs(x-cx));dy=np.minimum(abs(y-cy),h-abs(y-cy))
        filled |= dx*dx+dy*dy < (290 if floor else 147)
    cost=1+16*dark**1.45
    offsets=[(dx,dy,float(np.hypot(dx,dy))) for dx in (-1,0,1) for dy in (-1,0,1) if dx or dy]
    while frontier:
        distance,cy,cx=heapq.heappop(frontier)
        if distance!=best[cy,cx]: continue
        for dx,dy,length in offsets:
            nx,ny=(cx+dx)%w,(cy+dy)%h
            trial=distance+.5*(cost[cy,cx]+cost[ny,nx])*length
            if trial<best[ny,nx]:
                best[ny,nx]=trial;region[ny,nx]=region[cy,cx]
                heapq.heappush(frontier,(trial,ny,nx))
    # Rounded facets share one-pixel mortar and wrap through the image edges.
    masks=np.stack([up(region==i,2.2) for i in range(1,len(anchors)+1)])
    regions=masks.argmax(0)
    seam=(regions!=np.roll(regions,1,1)) | (regions!=np.roll(regions,1,0))
    dist=nd.distance_transform_edt(np.tile(~seam,(3,3)))[h*S:2*h*S,w*S:2*w*S]
    face=np.zeros_like(dist)
    y,x=np.indices(dist.shape)
    for i,(cy,cx) in enumerate(anchors):
        area=regions==i
        if not area.any(): continue
        dx=(x[area]-cx*S+w*S//2)%(w*S)-w*S//2
        dy=(y[area]-cy*S+h*S//2)%(h*S)-h*S//2
        dx-=dx.min();dy-=dy.min()
        donor=donor_field((dy.max()+1,dx.max()+1),i)
        face[area]=donor[dy,dx]
    return face,dist


def stonework(src, floor=False):
    # Cut the physical chip shapes along the original hand-drawn mortar. Fit a
    # different painted face inside each boundary and light its top-left reveal.
    rgb = np.asarray(src)[:,:,:3].astype(float)
    r,g,b = rgb.transpose(2,0,1)
    face,dist=block_faces(rgb,floor)
    height=np.minimum(dist,7)
    dy,dx=np.gradient(nd.gaussian_filter(height,1))
    baked=up(nd.gaussian_filter((.3*r+.55*g+.15*b)/150,1.2),1)
    light=.18+face*.43+.16*baked+np.minimum(dist,11)*.011+(.72*dy+.43*dx)*.18
    mortar=dist<1.6
    light[mortar]=.075 + face[mortar]*.11
    if floor:
        return ramp(light,"211c1c 46332f 61473d 826356 9d8070 b9a28d",24)
    paint=ramp(light,"222326 35383a 4f5353 696d68 8a8b7f ada998 d0c5aa",24)
    # Hanging moss follows the painted fronds; a cool olive underside sets it
    # apart from the local grey shale. Keep small clusters of pale seed tips.
    moss=up(nd.gaussian_filter(((g>r+4)&(g>b+28)).astype(float),.8),.9)
    threads=.08*np.sin(np.indices(light.shape)[1]*.83)+.055*face
    moss_light=.25+.42*baked+.15*face+threads+.14*dy
    return mix(paint,ramp(moss_light,"223026 364b32 52663a 75824a a0a361 bbb874",16),
               np.clip((moss-.12)*2,0,.95))


def overlay(paint, original, ground, aperture=None):
    # Only the archivolt, mechanism, or symbol changes between the two native
    # plates. Preserve its silhouette and the little colored glass segments.
    src=np.asarray(original.convert("RGB"),float)
    core=np.asarray(ground.convert("RGB"),float)
    mask=nd.binary_fill_holes(np.any(src!=core,axis=-1))
    if aperture:
        silhouette=Image.new("1",original.size)
        ImageDraw.Draw(silhouette).polygon(aperture,1)
        mask=np.asarray(silhouette)
    # Keep cutouts and the barred apertures exact; the surrounding field is the
    # same full-size shale painting in both states of a mechanism.
    m=up(mask,.7)
    r,g,b=(up(s,.45) for s in src.transpose(2,0,1))
    lum=(.30*r+.54*g+.16*b)/200
    carved=ramp(lum,"17151a 40312c 634831 8a653d b59051 d8bb7b f0dbac",21)
    silver=(np.maximum.reduce([r,g,b])-np.minimum.reduce([r,g,b]) < 22) & (r>42)
    carved=mix(carved,ramp(lum,"26292a 454b4d 727b7b afaf9f d8cfb4",18),silver)
    colored=(g>r+9)|(r>g+72)
    carved=mix(carved,np.stack([r*.89+10,g*.9+9,b*.83+16],-1),colored*.84)
    return mix(paint,carved,m)


def crypt(src,index,natives):
    if index in (101,102): return finish(stonework(src),src)
    if index==110:
        # A cast wheel with amber cabochons occupies the original 63-pixel
        # recess. Register the individual sockets from the colored stones.
        image=Image.fromarray(np.uint8(stonework(natives[102])))
        pen=ImageDraw.Draw(image)
        cx,cy=64*S,41*S
        def ring(radius,color):
            pen.ellipse((cx-radius,cy-radius,cx+radius,cy+radius),fill=color)
        for radius,tone in [(95,"#2c2823"),(92,"#a69467"),(88,"#595b48"),(79,"#60705a"),
                            (73,"#292e28"),(70,"#40503d")]:
            ring(radius,tone)
        raw=np.asarray(src.convert("RGB"),int)
        red,g,b=raw.transpose(2,0,1)
        areas,count=nd.label((red>=150)&(red-g>60)&(b<=75),np.ones((3,3),bool))
        gems=[]
        for k in range(1,count+1):
            y,x=np.nonzero(areas==k)
            if len(x)<8: continue
            px=round((x.mean()+.5)*S);py=round((y.mean()+.5)*S)
            if np.hypot(px-cx,py-cy)>31:
                pen.line((cx,cy,px,py),fill="#33342d",width=10)
                pen.line((cx-1,cy-2,px-1,py-2),fill="#a4936c",width=5)
                pen.line((cx-2,cy-3,px-2,py-3),fill="#c2b287",width=2)
            gems.append((px,py,max(9,round((x.max()-x.min()+1)*1.46))))
        for x,y,radius in gems:
            pen.ellipse((x-radius-2,y-radius-2,x+radius+2,y+radius+3),fill="#34251d")
            pen.ellipse((x-radius-1,y-radius-1,x+radius+1,y+radius+1),fill="#ad945e")
            pen.ellipse((x-radius,y-radius,x+radius,y+radius),fill="#733e26")
            pts=[(x-radius+2,y),(x-radius//3,y-radius+1),(x+radius//2,y-radius+2),
                 (x+radius-1,y-1),(x+radius//3,y+radius-1),(x-radius//2,y+radius-2)]
            pen.polygon(pts,fill="#c57a31")
            pen.polygon([pts[0],pts[1],(x+2,y-2),(x-radius//3,y+2)],fill="#efbc5a")
            pen.polygon([pts[1],pts[2],(x+2,y-2)],fill="#f3d288")
            pen.polygon([pts[3],pts[4],(x-1,y+3),(x+2,y-2)],fill="#9d5629")
            pen.line((x-radius//2,y-2,x-1,y-radius//2),fill="#ffe4a3",width=2)
        return finish(np.asarray(image),src)
    if index in (106,107):
        # Ascending and descending flights retain the native tread and riser heights.
        luma = up(np.asarray(src.convert("L"))/180,.75)
        y,x = np.indices(luma.shape)
        face = donor_field(luma.shape,index)
        return finish(ramp(.73*luma+.12*face+.025*np.sin(x*.14+y*.05),
                           "171618 3d3230 584a43 7d7061 a49b88",22),src)
    closest = max((101,102),key=lambda k: np.all(np.asarray(src)==np.asarray(natives[k]),axis=2).sum())
    arches={
        103:[(41,79),(41,69),(45,63),(52,59),(58,57),(70,57),(78,59),(86,64),(90,72),(90,79)],
        104:[(32,79),(32,64),(39,59),(48,57),(58,57),(68,60),(76,66),(83,79)],
        105:[(35,79),(35,30),(38,19),(45,11),(54,6),(62,4),(70,5),(78,9),(86,16),(91,25),(91,79)],
    }
    base=stonework(src) if index in arches else stonework(natives[closest])
    return finish(overlay(base,src,natives[closest],arches.get(index)),src)


def bricks(size):
    # Burnville's narrow, pale-stone courses are laid in broken bond below a
    # high, heavy coping. Carve the blocks from the port's painted stone faces.
    w,h=size
    image=Image.new("RGB",size,"#56504c")
    rng=np.random.default_rng(814)
    y=0
    for row,depth in enumerate([29,19,21,17,18,18,20,19,20,18,19,22,21,18]):
        wide=87 if row==0 else 52
        x=-(row%2)*wide//2
        k=0
        while x<w:
            length=wide+int(rng.integers(-12,13))
            tone=donor_field((depth,length),row*9+k)
            shade=.44+.28*tone+.07*rng.random()
            shade[:3]+=.12
            shade[:,:3]+=.05
            shade[-3:]-=.17
            shade[:,-3:]-=.14
            tile=ramp(shade,"353a3e 515757 70766e 8c9185 a7ad9c c9cab7 dcdac4",18)
            chip=Image.new("L",(length,depth),0)
            ImageDraw.Draw(chip).polygon([(1,4),(5,1),(length-5,0),(length-2,3),
                (length-2,depth-5),(length-6,depth-2),(4,depth-1),(1,depth-5)],fill=255)
            image.paste(Image.fromarray(tile.astype(np.uint8)),(x,y),chip)
            x+=length; k+=1
        y+=depth
        if y>=h: break
    return np.asarray(image,float)


def burnville(src,index):
    raw=np.asarray(src.convert("RGB"),float)
    r,g,b=raw.transpose(2,0,1)
    native_light=(.28*r+.56*g+.16*b)/200
    warm=(r>g+24)&(g>b+12)
    woodmask=nd.binary_fill_holes(nd.binary_closing(warm,iterations=1))
    woodmask |= warm
    # Infill panels and shutters occupy holes in the oak outline. Keep only
    # wood or the adjacent brown pen shadow when laying down the timber.
    shadow=(r>g+18)&(b<72)
    woodmask &= (warm | (nd.maximum_filter(warm,3)&shadow))
    along_x=nd.uniform_filter(warm.astype(float),size=(2,13))>nd.uniform_filter(warm.astype(float),size=(13,2))
    oakfield=np.asarray(ImageOps.autocontrast(oak).resize((384,224),BOX),float)/255
    y,x=np.indices((src.height*S,src.width*S))
    grain_h=oakfield[(y*3+13)%224,x%384]
    grain_v=oakfield[(x*3+41)%224,y%384]
    native=up(nd.median_filter(native_light,3),.65)
    grain=np.where(up(along_x)>.5,grain_h,grain_v)
    woodmask=nd.binary_closing(woodmask,np.ones((3,3),bool)) | woodmask
    mask=up(woodmask,.8)>.46
    shade=.12+.26*native+.43*grain
    distance=nd.distance_transform_edt(mask)
    dy,dx=np.gradient(np.minimum(distance,4))
    wood=ramp(shade+.14*(dy+dx),"2d241f 4d382b 68503c 836349 9e7954 be9668 d6b583",22)
    stonefield=bricks((src.width*S,src.height*S))
    image=mix(stonefield,wood,mask)
    # Forged pegs secure the oak rails. Ink the occlusion underneath the
    # pin head so the joints read from the street.
    work=Image.fromarray(np.uint8(image))
    pen=ImageDraw.Draw(work)
    for nx in [1,32,64,96,126]:
        for ny in [33,60]:
            px,py=nx*S,ny*S
            if not np.all(mask[py-4:py+5,px-2:px+3]): continue
            pen.ellipse((px-3,py-2,px+4,py+4),fill="#493b30")
            pen.ellipse((px-3,py-3,px+2,py+2),fill="#73634d")
            pen.line((px-2,py-2,px,py-2),fill="#b49e79")
    image=np.asarray(work,float)

    foliage=(g>r+9)&(g>b+35)
    ivy=up(nd.gaussian_filter(foliage.astype(float),.54),.65)
    leaf=ramp(.22+.39*up(native_light,.6)+.14*grain,
              "23382b 354e32 4d6840 708749 93a961 b3c380",15)
    image=mix(image,leaf,np.clip((ivy-.1)*1.8,0,1))
    if np.any(foliage):
        work=Image.fromarray(np.uint8(image))
        pen=ImageDraw.Draw(work)
        rng=np.random.default_rng(815)
        points=np.argwhere(foliage)
        for fi in rng.choice(len(points),size=max(1,len(points)//5),replace=False):
            ly,lx=points[fi]*S
            sgn=int(rng.choice([-1,1])); length=int(rng.integers(3,8))
            tone=rng.choice(["#526b3e","#6e8248","#849951","#536f46"])
            pen.polygon([(lx,ly+2),(lx+sgn,ly-2),(lx+sgn*length,ly-4),(lx+sgn*(length-1),ly)],fill=tone)
            pen.line((lx,ly+2,lx+sgn*(length-2),ly-2),fill="#98a463")
        image=np.asarray(work,float)
    # Source-registered traceries, town signs, doors and arches. These
    # rectangular inserts sit between the same uprights as in the original.
    features = {101:[(5,38,26,56),(69,38,91,56)],103:[(34,17,94,80)],
                104:[(37,17,58,54),(69,17,89,54)],105:[(69,17,89,54)],
                106:[(32,16,96,80)],107:[(44,23,84,80)],108:[(43,24,84,80)],
                109:[(61,23,117,59)],113:[(45,34,80,51)],114:[(57,30,72,57)]}
    for left,top,right,bottom in features.get(index,[]):
        rect=np.zeros_like(r,dtype=bool);rect[top:bottom,left:right]=True
        glass=(g>r+6)&(g>b+12)
        detail=up(native_light,.55)
        fitting=ramp(detail*.89+.08*grain,
                     "241f24 44362d 614832 806044 ac865a d2af7b e7d1a2",22)
        glass2=up(glass,.5)
        fitting=mix(fitting,ramp(detail,"2c4938 587452 84a36e a9ba8b d7d9a8",12),glass2)
        if index in (104,105):
            fitting=ramp(detail,"302e30 515f60 748383 98a7a3 c3cec1 e2e4cf",18)
        # Preserve any old light stone visible around a curved frame.
        neutral=(r==g)&(g==b)&(r<158)
        use=rect & ~(neutral & nd.binary_propagation(~rect, mask=neutral|~rect))
        image=mix(image,fitting,up(use,.5))
    return finish(image,src)


def earth(src,sky=False):
    a=np.asarray(src.convert("RGB"),float)
    lum=(a @ [.30,.54,.16])/180
    plane=up(nd.gaussian_filter(lum,.65,mode="wrap"),.7)
    y,x=np.indices(plane.shape)
    # Broad iron-oxide seams and small, paired trowel marks share the same UV
    # phase at opposite boundaries. Individual pixels remain flat colour.
    ripple=(np.sin(x*2*np.pi/48+2*np.sin(y*np.pi/48))+
            np.sin(y*2*np.pi/32+x*2*np.pi/96))*.028
    dy,dx=np.gradient(plane)
    shade=.09+.95*plane+.58*(dy+dx)+ripple
    colors=("241d1c 40322e 5d463b 765843 94735b b09578" if sky else
            "2c2523 45362e 694b38 866143 a47b55 c8a980")
    paint=ramp(shade,colors,19)
    if not sky:
        pebbles=up((a[:,:,0]==a[:,:,1])&(a[:,:,0]>80),.65)
        paint=mix(paint,ramp(shade,"4e4a42 77725f 948c79 b1a593",12),pebbles)
        image=Image.fromarray(np.uint8(paint))
        d=ImageDraw.Draw(image)
        rng=np.random.default_rng(819)
        for _ in range(36):
            px,py=rng.integers(3,src.width*S-7,2)
            width=int(rng.integers(2,6))
            d.polygon([(px-1,py+1),(px+1,py-1),(px+width,py),(px+width-1,py+2),(px+1,py+2)],
                      fill="#795d49")
            d.line((px,py,px+width-2,py-1),fill="#b19570")
        paint=np.asarray(image)
    return finish(paint,src)


def main():
    with ZipFile(GAME/"art/world/world.bin") as archive:
        def image(path):
            return Image.open(BytesIO(archive.read("Original/"+path))).convert("RGBA")
        for lab_id,palette in [(7,6),(8,5)]:
            lab=json.loads(archive.read(f"labs/{lab_id}-{palette}.json"))
            textures={w["index"]:image(w["texture"]) for w in lab["walls"] if w.get("texture")}
            for wall in lab["walls"]:
                if not wall.get("texture"): continue
                key=wall["index"]; src=textures[key]
                paint=crypt(src,key,textures) if lab_id==7 else burnville(src,key)
                save(wall["texture"],paint)
            ground=lab["floorTexture"]; src=image(ground)
            save(ground,finish(stonework(src,True),src) if lab_id==7 else earth(src))
            if lab_id==7:
                ceiling=lab["ceilingTexture"]
                save(ceiling,earth(image(ceiling),True))


def save(path,image):
    target=OUT/path.removeprefix("textures/")
    target.parent.mkdir(exist_ok=True,parents=True)
    image.save(target,optimize=True)
    sidecar=target.with_suffix(".png.import")
    if not sidecar.exists():
        # Match the port's registered lossless, mipmapped wall imports on the
        # first editor scan. Godot fills in its own resource UID when importing.
        resource="res://"+target.relative_to(GAME).as_posix()
        cache="res://.godot/imported/"+target.name+"-"+hashlib.md5(resource.encode()).hexdigest()+".ctex"
        template=(GAME/"art/town/redrawn/wall_01.png.import").read_text()
        template=template.replace("res://art/town/redrawn/wall_01.png",resource)
        template=template.replace("res://.godot/imported/wall_01.png-5aace89f9de9c77cb1bca71dee984272.ctex",cache)
        sidecar.write_text("\n".join(s for s in template.splitlines() if not s.startswith("uid="))+"\n")


if __name__=="__main__":
    main()
