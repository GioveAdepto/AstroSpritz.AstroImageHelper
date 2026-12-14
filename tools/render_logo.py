import sys, math
import numpy as np
from PIL import Image, ImageFilter, ImageDraw

S = 1024
yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)

def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t*t*(3-2*t)

def lerp3(a, b, t):
    a = np.array(a, np.float32); b = np.array(b, np.float32)
    return a + (b - a) * t[..., None]

def blur(rgba_f, radius):
    """glow a 1/4 di risoluzione"""
    im = Image.fromarray(np.clip(rgba_f*255,0,255).astype(np.uint8), "RGBA")
    small = im.resize((S//4, S//4), Image.BILINEAR).filter(ImageFilter.GaussianBlur(radius/4))
    return np.asarray(small.resize((S, S), Image.BILINEAR)).astype(np.float32)/255

def over(dst, src):
    a = src[..., 3:4]
    out = dst.copy()
    out[..., :3] = src[..., :3]*a + dst[..., :3]*(1-a)
    out[..., 3:4] = a + dst[..., 3:4]*(1-a)
    return out

def add(dst, src, k=1.0):
    out = dst.copy(); out[..., :3] = np.clip(dst[..., :3] + src[..., :3]*src[..., 3:4]*k, 0, 1); return out

def rounded_mask(radius_frac=0.22, inset=0):
    m = Image.new("L", (S, S), 0)
    ImageDraw.Draw(m).rounded_rectangle([inset, inset, S-1-inset, S-1-inset], radius=int(S*radius_frac), fill=255)
    return np.asarray(m).astype(np.float32)/255

def sky(c0, c1, c2, center=(0.78, 0.15), nebula=None):
    d = np.sqrt((xx/S-center[0])**2 + (yy/S-center[1])**2) / 1.15
    col = np.where((d < 0.45)[..., None], lerp3(c0, c1, np.clip(d/0.45, 0, 1)), lerp3(c1, c2, np.clip((d-0.45)/0.55, 0, 1)))
    img = np.zeros((S, S, 4), np.float32); img[..., :3] = col/255; img[..., 3] = 1
    if nebula:
        rng = np.random.default_rng(3)
        lay = Image.new("RGBA", (S//4, S//4), (0,0,0,0)); d2 = ImageDraw.Draw(lay)
        for _ in range(40):
            x, y = rng.normal(nebula[0]*S/4, S/4*0.18), rng.normal(nebula[1]*S/4, S/4*0.12)
            r = rng.uniform(8, 30); c = nebula[2] if rng.random() < .6 else nebula[3]
            d2.ellipse([x-r, y-r, x+r, y+r], fill=c+(int(rng.uniform(25, 60)),))
        lay = lay.filter(ImageFilter.GaussianBlur(10)).resize((S, S), Image.BILINEAR)
        img = add(img, np.asarray(lay).astype(np.float32)/255, 1.0)
    return img

def stars(img, seed=7, n=60, big=()):
    rng = np.random.default_rng(seed)
    lay = Image.new("RGBA", (S, S), (0,0,0,0)); d = ImageDraw.Draw(lay)
    for _ in range(n):
        x, y, r = rng.uniform(0, S), rng.uniform(0, S), rng.choice([1.5, 2, 2.5, 3.5])
        d.ellipse([x-r, y-r, x+r, y+r], fill=(235, 232, 255, int(rng.uniform(120, 240))))
    img = over(img, np.asarray(lay).astype(np.float32)/255)
    for (x, y, size, col) in big:  # stella con spike
        sp = np.zeros((S, S, 4), np.float32)
        dx, dy = np.abs(xx-x*S), np.abs(yy-y*S)
        core = np.exp(-(dx**2+dy**2)/(2*(size*0.08)**2))
        spike = np.exp(-dy/1.6)*np.exp(-dx/size) + np.exp(-dx/1.6)*np.exp(-dy/size)
        a = np.clip(core*1.2 + spike*0.9, 0, 1)
        sp[..., :3] = np.array(col, np.float32)/255; sp[..., 3] = a
        img = add(img, sp, 1.0)
        img = add(img, blur(sp, size*0.5), 0.8)
    return img

BANDS = [(0.00,(250,226,190)),(0.10,(226,168,112)),(0.20,(250,214,168)),(0.30,(196,112,62)),(0.36,(232,170,110)),
         (0.46,(252,230,196)),(0.54,(214,140,84)),(0.60,(244,204,156)),(0.68,(182,100,58)),(0.76,(238,190,140)),
         (0.86,(206,138,86)),(1.00,(240,204,160))]

def band_color(v):
    out = np.zeros(v.shape+(3,), np.float32)
    for (p0, c0), (p1, c1) in zip(BANDS[:-1], BANDS[1:]):
        m = (v >= p0) & (v <= p1)
        out[m] = lerp3(c0, c1, (v[m]-p0)/(p1-p0))
    return out/255

def scene(cx, cy, R, tilt_deg, ring_in, ring_out, k, ring_cols, light, rim_col, rim_k, ambient, ring_alpha=1.0,
          cassini=True, spot=True, turbulence=0.012):
    t = math.radians(tilt_deg)
    dx, dy = xx-cx, yy-cy
    u = dx*math.cos(t) + dy*math.sin(t)       # asse lungo dell'anello
    v = -dx*math.sin(t) + dy*math.cos(t)      # asse corto
    # ---- pianeta
    nx, ny = dx/R, dy/R
    r2 = nx*nx + ny*ny
    inside = r2 <= 1
    nz = np.sqrt(np.clip(1-r2, 0, 1))
    # latitudine nel sistema dell'anello (bande parallele all'anello)
    lat = (v/R)
    wob = turbulence*np.sin(u/R*9 + lat*14) + turbulence*0.6*np.sin(u/R*23 - lat*31)
    col = band_color(np.clip((lat + wob + 1)/2, 0, 1))
    if spot:
        sx, sy = u/R - 0.32, lat - 0.30
        sp = np.exp(-((sx/0.20)**2 + (sy/0.085)**2))
        col = col*(1-sp[..., None]*0.75) + np.array([0.72, 0.30, 0.20])*sp[..., None]*0.75
    L = np.array(light, np.float32); L /= np.linalg.norm(L)
    lam = np.clip(nx*L[0] + ny*L[1] + nz*L[2], 0, 1)
    shade = ambient + (1-ambient)*lam**0.9
    limb = 0.55 + 0.45*nz**0.5                  # oscuramento al bordo
    planet = col*(shade*limb)[..., None]
    # ombra dell'anello sul pianeta: anello spostato in direzione opposta alla luce
    sdx, sdy = -L[0]*0.16*R, -L[1]*0.16*R + 0.10*R
    us = (dx - sdx)*math.cos(t) + (dy - sdy)*math.sin(t)
    vs = -(dx - sdx)*math.sin(t) + (dy - sdy)*math.cos(t)
    rs = np.sqrt(us**2 + (vs/k)**2)/R
    ws = (rs - ring_in)/(ring_out - ring_in)
    ring_sh = smooth(0, 0.06, ws)*smooth(1, 0.94, ws)*(vs > 0)
    planet *= (1 - 0.42*ring_sh*inside)[..., None]
    # rim light colorato sul lato in ombra
    rim = np.clip(1-nz, 0, 1)**3.0 * np.clip(-(nx*L[0]+ny*L[1]) + 0.25, 0, 1)
    planet += np.array(rim_col, np.float32)[None, None, :]/255 * (rim*rim_k)[..., None]
    edge = smooth(1.0, 0.985, np.sqrt(r2))
    P = np.zeros((S, S, 4), np.float32); P[..., :3] = np.clip(planet, 0, 1); P[..., 3] = edge
    # ---- anello
    rr = np.sqrt(u**2 + (v/k)**2) / R
    w = (rr - ring_in)/(ring_out - ring_in)
    dens = smooth(0, 0.04, w)*smooth(1, 0.96, w)
    dens *= 0.80 + 0.20*np.sin(w*60)**2           # righe sottili
    if cassini:
        dens *= 1 - 0.85*np.exp(-((w-0.66)/0.025)**2)
        dens *= 1 - 0.35*np.exp(-((w-0.30)/0.05)**2)
    gx = np.clip((u/R/ring_out + 1)/2, 0, 1)
    rc = lerp3(ring_cols[0], ring_cols[1], gx)/255
    rc = rc*(0.85 + 0.35*w[..., None]*0)          # base
    # ombra del pianeta sull'anello (lato opposto alla luce, dietro)
    # ombra del pianeta sull'anello: cade sulla parte posteriore, dal lato opposto alla luce
    # cilindro d'ombra proiettato lungo -L: banda netta sull'anello posteriore
    Lxy = np.array([L[0], L[1]], np.float32); Lxy /= np.linalg.norm(Lxy)
    along = -(dx*Lxy[0] + dy*Lxy[1])            # distanza nel verso opposto alla luce
    across = np.abs(-dx*Lxy[1] + dy*Lxy[0])     # distanza dall'asse dell'ombra
    ps = smooth(1.0, 0.97, across/R) * smooth(0.0, 0.25*R, along) * (v < 0)
    rc = rc*(1 - 0.68*ps)[..., None]
    shadow_mask = ps
    Rg = np.zeros((S, S, 4), np.float32); Rg[..., :3] = np.clip(rc, 0, 1); Rg[..., 3] = np.clip(dens*ring_alpha, 0, 1)
    glow_src = Rg.copy(); glow_src[..., 3] *= (1 - 0.7*shadow_mask)   # la parte in ombra non brilla
    front = Rg.copy(); front[..., 3] *= (v > 0)
    back = Rg.copy(); back[..., 3] *= (v <= 0)
    back_glow = glow_src.copy(); back_glow[..., 3] *= (v <= 0)
    scene.back_glow = back_glow
    return P, front, back

def compose(bg, P, front, back, glow_col, glow_k, ring_glow_k, frame):
    img = bg
    halo = P.copy(); halo[..., :3] = np.array(glow_col, np.float32)/255
    img = add(img, blur(halo, 70), glow_k)
    img = add(img, blur(getattr(scene, "back_glow", back), 18), ring_glow_k*0.6)
    img = over(img, back)
    img = over(img, P)
    img = add(img, blur(front, 18), ring_glow_k)
    img = over(img, front)
    return img

def finish(img, mask, overflow=None):
    out = img.copy()
    out[..., 3] = img[..., 3]*mask
    if overflow is not None:   # elementi che escono dalla cornice
        out = over(out, overflow)
    return Image.fromarray(np.clip(out*255, 0, 255).astype(np.uint8), "RGBA")

def variant(name):
    mask = rounded_mask()
    if name == "A":   # Dinamico: inclinazione forte, anello che esce dal riquadro
        bg = sky((64,40,130), (18,22,52), (8,10,22), nebula=(0.25, 0.8, (120,60,200), (220,70,140)))
        bg = stars(bg, big=[(0.84, 0.17, 26, (255,236,250))])
        P, F, B = scene(S*0.5, S*0.5, S*0.25, -24, 1.30, 1.78, 0.36, ((124,92,255), (255,70,150)),
                        (-0.55, -0.45, 0.7), (110,150,255), 0.9, 0.10)
        img = compose(bg, P, F, B, (255,150,80), 0.55, 0.9, None)
        return finish(img, mask)
    if name == "B":   # Controluce: pianeta drammatico, rim luminoso
        bg = sky((30,20,70), (10,12,30), (4,5,12), center=(0.85, 0.85))
        bg = stars(bg, seed=11, n=70, big=[(0.18, 0.2, 18, (220,230,255))])
        P, F, B = scene(S*0.5, S*0.5, S*0.27, -16, 1.28, 1.72, 0.32, ((140,96,255), (255,64,160)),
                        (0.75, 0.15, 0.35), (255,90,170), 1.3, 0.06)
        img = compose(bg, P, F, B, (200,80,255), 0.7, 1.2, None)
        return finish(img, mask)
    if name == "C":   # Emblema: cerchio-badge, anello spesso e fiammata
        bg = sky((80,48,150), (20,24,58), (9,11,26), center=(0.5, 0.35), nebula=(0.7, 0.3, (90,80,230), (240,80,160)))
        bg = stars(bg, seed=5, n=50, big=[(0.80, 0.30, 30, (255,240,250)), (0.22, 0.74, 14, (210,220,255))])
        P, F, B = scene(S*0.5, S*0.5, S*0.23, -20, 1.30, 1.80, 0.38, ((110,120,255), (255,80,140)),
                        (-0.5, -0.55, 0.65), (120,170,255), 1.0, 0.12)
        img = compose(bg, P, F, B, (255,170,90), 0.6, 1.0, None)
        cm = Image.new("L", (S, S), 0); ImageDraw.Draw(cm).ellipse([8, 8, S-8, S-8], fill=255)
        cmask = np.asarray(cm).astype(np.float32)/255
        out = finish(img, cmask)
        # bordo del badge
        ring = Image.new("RGBA", (S, S), (0,0,0,0))
        ImageDraw.Draw(ring).ellipse([10, 10, S-10, S-10], outline=(200,170,255,200), width=10)
        out.alpha_composite(ring)
        over_lay = F.copy(); over_lay[..., 3] *= (cmask < 0.5)
        o = Image.fromarray(np.clip(over_lay*255, 0, 255).astype(np.uint8), "RGBA")
        out.alpha_composite(o)
        return out

if __name__ == "__main__":
    out = sys.argv[1]
    for n in sys.argv[2:]:
        variant(n).save(f"{out}/logo_{n}.png")
