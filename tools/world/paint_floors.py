"""Periodic floor and vault studies, drawn on a 256-pixel, two-by-two tile field."""
from functools import lru_cache
from pathlib import Path
import re
import numpy as np
from PIL import Image, ImageColor

N=256
Y,X=np.mgrid[:N,:N]
PALETTES={
    "ash":["22242b","31353c","44494b","595d5a","6e7068","868475","9b9781","afa98f"],
    "copper":["37241d","493027","644336","7a5946","926c54","a98463","ba9a73","c7a982"],
    "ochre":["392c22","504131","69533e","826b4f","998260","ac9472","bfaa83","cbb58e"],
    "sand":["463123","604634","795d41","967858","ae9069","c2a780","d1b995","dfc7a1"],
    "peat":["242820","353b2a","48523b","5b664b","697455","7c8666","91967a","a6aa8a"],
    "moss":["262d25","364630","48593b","5b7147","738352","85945f","9da471","afb384"],
    "frost":["1f3036","34464c","4c6066","677e81","879b9b","a0b0ad","bdc9bc","d1d6c6"],
    "slate":["24252b","363841","4a4b54","5d6068","73777c","888b8c","a1a39c","b7b7aa"],
    "wood":["30231e","493127","604335","795943","926c50","a47f61","b6916e","c6a37b"],
    "basalt":["191a21","24262d","30333b","3c4047","4c5057","5f6367","727772","858981"],
}

def field(rng,scale):
    a=rng.integers(0,256,(scale,scale),dtype=np.uint8)
    pad=2
    r=Image.fromarray(np.pad(a,pad,mode="wrap")).resize(((scale+4)*N//scale,)*2,Image.Resampling.BICUBIC)
    i=pad*N//scale
    return np.asarray(r.crop((i,i,i+N,i+N)),dtype=float)/255-.5

def render(values,palette,grain):
    ramp=np.array([ImageColor.getrgb("#"+c) for c in PALETTES[palette]],dtype=float)
    levels=np.round(np.clip(values+.13*grain,0,6.99)*3)/3
    low=levels.astype(int)
    rgb=ramp[low]+(ramp[np.minimum(low+1,7)]-ramp[low])*(levels-low)[:,:,None]
    return np.round(rgb).astype(np.uint8)

def districts(rng,cols,rows,scatter):
    nearest=np.full(X.shape,1e9); second=nearest.copy()
    hue=np.zeros_like(nearest); slope=np.zeros_like(nearest)
    coarse=field(rng,8)
    xx=X+coarse*4; yy=Y+field(rng,8)*4
    for row in range(rows):
        for col in range(cols):
            cx=(col+.5+(row%2)*.5+rng.uniform(-scatter,scatter))*N/cols
            cy=(row+.5+rng.uniform(-scatter,scatter))*N/rows
            dx=((xx-cx+N/2)%N-N/2)*cols/N
            dy=((yy-cy+N/2)%N-N/2)*rows/N
            dist=dx*dx+dy*dy
            hit=dist<nearest
            second=np.where(hit,nearest,np.minimum(second,dist))
            nearest=np.where(hit,dist,nearest)
            hue=np.where(hit,rng.uniform(-.7,.7),hue)
            slope=np.where(hit,dx*.32+dy*.57,slope)
    edge=np.clip((second-nearest)*5.5,0,1)
    return edge,hue,slope

def cobbles(rng,palette,style):
    cols,rows,scatter={"flagstone":(5,8,.17),"cobble":(8,10,.23),
        "bedrock":(6,7,.38),"mossy":(6,8,.31),"brick":(4,8,.07)}[style]
    edge,hue,slope=districts(rng,cols,rows,scatter)
    broad=field(rng,8); speck=field(rng,128); fleck=field(rng,32)
    light=(edge-np.roll(edge,(1,1),(0,1)))*4.1
    value=1.1+edge*2.7+hue*edge+slope+light+broad*.8+fleck*.55
    if style=="bedrock":
        value+=np.cos((X+Y*.5)*np.pi/8+broad*9)*.13
    color=render(value,palette,speck)
    if style=="mossy":
        growth=(edge<.27+broad*.32) & (fleck+speck*.18>-.12)
        color[growth]=render(2.6+broad+fleck*1.35,"moss",speck)[growth]
    return color

def earth(rng,palette,brush=False):
    broad=field(rng,8); litter=field(rng,64); speck=field(rng,128)
    value=3.0+2.7*broad+1.25*field(rng,16)+.85*litter
    if brush:
        # Worn parallel wheel ruts split and converge around the periodic grain.
        phase=(X+Y*.5+field(rng,4)*38)*np.pi/24
        value-=np.maximum(np.cos(phase),0)**6*.84
    result=render(value,palette,speck)
    for _ in range(165):
        cx,cy=rng.integers(N,size=2); rx=rng.integers(1,6); ry=rng.integers(1,4)
        dx=((X-cx+N/2)%N)-N/2; dy=((Y-cy+N/2)%N)-N/2
        area=(dx/rx)**2+(dy/ry)**2<1
        if area.any():
            idx=int(rng.integers(2,5)); p=PALETTES["ash" if palette=="moss" else palette]
            result[area]=ImageColor.getrgb("#"+p[idx])
            result[area & (dy<0)]=ImageColor.getrgb("#"+p[idx+1])
            result[area & (dy>ry*.4)]=ImageColor.getrgb("#"+p[idx-1])
    return result

def boards(rng):
    warp=field(rng,4); fine=field(rng,64)
    row=Y//32
    side=Y%32; end=(X+row*41)%128
    grain=np.cos(Y*.785+np.sin(X*np.pi/64+warp*5)*1.5+warp*4)
    value=3.6+warp*1.55+fine*.48+grain*.38+(row%3-1)*.25
    value[(side<2)|(end<2)]-=2.2
    value[(side==2)|(end==2)]+=.8
    for x,y in [(38,41),(150,104),(218,231)]:
        dx=((X-x+128)%256)-128; dy=((Y-y+128)%256)-128
        r=np.sqrt((dx/2.2)**2+(dy*1.2)**2)
        value+=(r<10)*np.cos(r*2.1)*np.clip(1-r/11,0,1)
    return render(value,"wood",fine)

def temple(rng):
    broad=field(rng,8); fine=field(rng,64)
    u=X%128-64;v=Y%128-64
    value=2.9+broad*.85+fine*.5
    value[(X%128<2)|(Y%128<2)]-=1.4
    r=np.sqrt(u*u+v*v)
    pattern=(np.abs(r-44)<1.6)|(np.abs(abs(u)+abs(v)-58)<1.6)
    base=render(value,"basalt",fine)
    bronze=render(2.8+1.3*broad+fine*.4,"ochre",fine)
    base[pattern]=bronze[pattern]
    return base

@lru_cache(maxsize=64)
def paint(kind,palette,seed):
    rng=np.random.default_rng(seed)
    if kind=="earth" or kind=="road": arr=earth(rng,palette,kind=="road")
    elif kind=="plank": arr=boards(rng)
    elif kind=="temple": arr=temple(rng)
    else: arr=cobbles(rng,palette,kind)
    return Image.fromarray(arr).convert("RGBA")

def material(key):
    native=re.match(r"textures/p(\d+)/floor(\d+).png",key)
    ceiling=re.match(r"release/ceiling-(\d+)-(\d+).png",key)
    if native:
        pal,num=map(int,native.groups())
        if (pal,num)==(5,10) or (pal,num)==(6,16): return None
        study={1:("cobble","ochre"),2:("plank","wood"),3:("temple","basalt"),
            5:("cobble","copper"),6:("earth","ochre"),7:("cobble","ash"),
            9:("road","copper"),11:("earth","moss"),12:("bedrock","sand"),
            14:("flagstone","ash"),15:("mossy","peat"),16:("brick","frost")}.get(num)
        if study is None: return None
        kind,color=study
        if pal==4:color="slate"
        return paint(kind,color,pal*111+num)
    if ceiling:
        lab,pal=map(int,ceiling.groups())
        if lab in (1,4,9,33):return Image.open(Path(__file__).resolve().parents[2]/"game/assets/cellar/redrawn/ceiling_room.png").convert("RGBA")
        if lab in (10,12,19): kind,color="temple","basalt"
        elif lab in (32,5): kind,color="brick","slate"
        elif lab==18:kind,color="flagstone","ash"
        elif lab in (7,27,29,30):kind,color="bedrock","ash"
        else:kind,color="bedrock","copper"
        return paint(kind,color,lab*229+pal)
    return None

