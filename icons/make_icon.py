import math, cairocffi as cairo
from PIL import Image, ImageOps, ImageChops

src = Image.open('n_logo.png').convert('L')
mask_full = ImageOps.invert(src)                    # n = weiß
bbox = mask_full.point(lambda v: 255 if v > 128 else 0).getbbox()
mask_full = mask_full.crop(bbox)

def n_mask(size, frac, ox, oy):
    """n-Maske in Größe size, Breite frac*size, Position (ox,oy) als Anteil."""
    w = round(size*frac); h = round(w*mask_full.height/mask_full.width)
    m = mask_full.resize((w, h), Image.LANCZOS)
    canvas = Image.new('L', (size, size), 0)
    canvas.paste(m, (round(ox*size), round(oy*size)))
    return canvas

def to_pil(surf):
    buf = surf.get_data(); w, h = surf.get_width(), surf.get_height()
    im = Image.frombuffer('RGBA', (w, h), bytes(buf), 'raw', 'BGRA', 0, 1)
    return im.copy()

def rounded(ctx, s, r):
    ctx.new_path(); ctx.arc(s-r, r, r, -math.pi/2, 0); ctx.arc(s-r, s-r, r, 0, math.pi/2)
    ctx.arc(r, s-r, r, math.pi/2, math.pi); ctx.arc(r, r, r, math.pi, 1.5*math.pi); ctx.close_path()

def variant_radar(size):
    s = size
    surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, s, s); c = cairo.Context(surf)
    rounded(c, s, s*0.2)
    g = cairo.LinearGradient(0, 0, 0, s); g.add_color_stop_rgb(0, .06, .20, .33); g.add_color_stop_rgb(1, .03, .11, .20)
    c.set_source(g); c.fill_preserve(); c.clip()
    cx, cy = s*0.5, s*0.52
    small = s <= 24
    # Ringe
    if not small:
        c.set_line_width(max(1, s*0.025)); c.set_source_rgba(.30, .95, .65, .35)
        for r in (0.22, 0.36, 0.50):
            c.arc(cx, cy, s*r, 0, 2*math.pi); c.stroke()
    # Suchstrahl (Keil mit Verlauf)
    a0, a1 = math.radians(-150), math.radians(-30)
    steps = 24
    for i in range(steps):
        t0 = a0 + (a1-a0)*i/steps; t1 = a0 + (a1-a0)*(i+1)/steps
        c.move_to(cx, cy); c.arc(cx, cy, s*0.62, t0, t1); c.close_path()
        c.set_source_rgba(.30, .95, .65, 0.02 + 0.55*((i+1)/steps)**1.6); c.fill()
    c.set_line_width(max(1, s*0.03)); c.set_source_rgba(.45, 1, .75, .95)
    c.move_to(cx, cy); c.line_to(cx + s*0.62*math.cos(a1), cy + s*0.62*math.sin(a1)); c.stroke()
    # Blips (gefundene Hosts)
    if not small:
        for (ang, rr, rad) in ((-40, .44, .035), (-75, .30, .03), (20, .40, .028)):
            x = cx + s*rr*math.cos(math.radians(ang)); y = cy + s*rr*math.sin(math.radians(ang))
            c.arc(x, y, s*rad, 0, 2*math.pi); c.set_source_rgba(.6, 1, .8, 1); c.fill()
    im = to_pil(surf)
    # n darüber
    frac = 0.60 if not small else 0.70
    m = n_mask(s, frac, (1-frac)/2, 0.24 if not small else 0.20)
    white = Image.new('RGBA', (s, s), (255, 255, 255, 255))
    shadow = Image.new('RGBA', (s, s), (2, 10, 20, 150))
    sh_m = Image.new('L', (s, s), 0); off = max(1, s//64); sh_m.paste(m, (off, off))
    sh = Image.new('RGBA', (s, s), (0,0,0,0)); sh.paste(Image.new('RGBA',(s,s),(0,8,16,170)), (0,0), sh_m); im = Image.alpha_composite(im, sh)
    im = Image.composite(white, im, m)
    return im

def variant_nodes(size):
    s = size
    surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, s, s); c = cairo.Context(surf)
    rounded(c, s, s*0.2)
    g = cairo.LinearGradient(0, 0, s, s); g.add_color_stop_rgb(0, .05, .45, .55); g.add_color_stop_rgb(1, .05, .22, .40)
    c.set_source(g); c.fill_preserve(); c.clip()
    small = s <= 24
    # Funkwellen oben rechts
    if not small:
        c.set_line_width(s*0.045); c.set_source_rgba(1, 1, 1, .85); c.set_line_cap(cairo.LINE_CAP_ROUND)
        for r in (0.14, 0.24):
            c.arc(s*0.80, s*0.22, s*r, math.radians(-200), math.radians(-160) + math.pi*0.0); 
        c.new_path()
        for r in (0.10, 0.18, 0.26):
            c.arc(s*0.82, s*0.18, s*r, math.radians(95), math.radians(175)); c.stroke()
    im = to_pil(surf)
    frac = 0.58 if not small else 0.70
    oy = 0.26 if not small else 0.18
    m = n_mask(s, frac, 0.14 if not small else 0.15, oy)
    white = Image.new('RGBA', (s, s), (255, 255, 255, 255))
    im = Image.composite(white, im, m)
    # Knoten an den Fußenden
    if not small:
        d = Image.new('RGBA', (s, s)); surf2 = cairo.ImageSurface(cairo.FORMAT_ARGB32, s, s); c2 = cairo.Context(surf2)
        w = s*frac; legw = w*0.21; x0 = s*0.14; ybot = s*oy + w*mask_full.height/mask_full.width
        for x in (x0 + legw/2, x0 + w - legw/2):
            c2.arc(x, ybot - legw*0.3, legw*0.62, 0, 2*math.pi); c2.set_source_rgb(.98, .75, .15); c2.fill()
        im = Image.alpha_composite(im, to_pil(surf2))
    return im

sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
for name, fn in (('radar', variant_radar), ('nodes', variant_nodes)):
    imgs = [fn(sz) for sz in sizes]
    imgs[-1].save(f'./netscan_{name}.ico', sizes=[(i.width, i.height) for i in imgs], append_images=imgs[:-1])
    imgs[-1].save(f'./netscan_{name}_256.png')
    # Vorschau
    prev = Image.new('RGBA', (560, 300), (243, 244, 246, 255)); x = 10
    for im in [fn(256)] + [fn(sz) for sz in (64, 48, 32, 24, 16)]:
        prev.paste(im, (x, 290 - im.height - 10 if im.width < 256 else 22), im); x += im.width + 14
    prev.save(f'./preview_{name}.png')
a = Image.open('./preview_radar.png'); b = Image.open('./preview_nodes.png')
both = Image.new('RGBA', (560, 600), (255,255,255,255)); both.paste(a, (0,0)); both.paste(b, (0,300)); both.save('./preview.png')
