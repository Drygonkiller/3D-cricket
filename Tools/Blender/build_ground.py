"""Generate the metre-scale stadium, textures, editable source and Unity FBX."""

from array import array
import json
import math
from pathlib import Path

import bpy


ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets' / 'Ground'
SOURCES = ROOT / 'Tools' / 'Blender' / 'Source'
OUT.mkdir(parents=True, exist_ok=True)
SOURCES.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = 'METRIC'
bpy.context.scene.unit_settings.scale_length = 1.0

HALF_PITCH, HALF_WIDTH = 10.06, 1.525
POPPING, WIDE = HALF_PITCH - 1.22, .89
SQUARE, STRAIGHT = 58, 62
TAU = math.tau
groups = {}
stats = {}


def material(name, color, image=None):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    if image:
        mat.use_nodes = True
        tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
        tex.image = image
        mat.node_tree.links.new(tex.outputs['Color'], mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
    return mat


def texture(name, w, h, pixel):
    img = bpy.data.images.new(name, width=w, height=h, alpha=False)
    rows = array('f')
    for j in range(h):
        for i in range(w):
            rows.extend((*pixel(i, j, w, h), 1))
    img.pixels.foreach_set(rows)
    img.filepath_raw = str(OUT / f'{name}.png')
    img.file_format = 'PNG'
    img.save()
    img.pack()
    return img


def noise(x, y):
    return (((x * 73856093) ^ (y * 19349663) ^ (x * y * 83492791)) & 1023) / 1023


def grass(i, j, w, h):
    u, v = (i / w * 2 - 1), (j / h * 2 - 1)
    ring = int(math.hypot(u, v) * 12) % 2
    grain = (noise(i, j) - .5) * .035
    return (.075 + .023 * ring + grain, .27 + .052 * ring + grain, .101 + .021 * ring + grain * .6)


def pitch(i, j, w, h):
    x, y = (j / h * 2 - 1) * HALF_WIDTH, (i / w * 2 - 1) * HALF_PITCH
    ay, ax = abs(y), abs(x)
    white = (HALF_PITCH - ay < .024 or abs(ay - POPPING) < .026 or
             (abs(ax - 1.32) < .027 and ay > POPPING - .68) or
             (abs(ax - WIDE) < .025 and POPPING + .05 < ay < HALF_PITCH - .06))
    if white:
        return (.91, .91, .84)
    edge = max(0, min(1, (ax - .82) / .7))
    n = (noise(i, j) - .5) * .16
    scuff = max(0, 1 - ((ay - POPPING + .55) / 1.1)**2 - ((ax - .48) / .4)**2)
    scar = scuff * (.11 + .14 * noise(i // 13, j // 5))
    return (.66 - edge * .22 + n - scar, .52 - edge * .09 + n - scar, .31 - edge * .07 + n * .7 - scar * .7)


FONT = {
    'A': ('01110','10001','10001','11111','10001','10001','10001'), 'C': ('01111','10000','10000','10000','10000','10000','01111'),
    'B': ('11110','10001','10001','11110','10001','10001','11110'), 'E': ('11111','10000','10000','11110','10000','10000','11111'),
    'F': ('11111','10000','10000','11110','10000','10000','10000'), 'H': ('10001','10001','10001','11111','10001','10001','10001'),
    'I': ('11111','00100','00100','00100','00100','00100','11111'), 'K': ('10001','10010','10100','11000','10100','10010','10001'),
    'L': ('10000','10000','10000','10000','10000','10000','11111'), 'M': ('10001','11011','10101','10101','10001','10001','10001'),
    'O': ('01110','10001','10001','10001','10001','10001','01110'), 'P': ('11110','10001','10001','11110','10000','10000','10000'),
    'R': ('11110','10001','10001','11110','10100','10010','10001'), 'S': ('01111','10000','10000','01110','00001','00001','11110'),
    'T': ('11111','00100','00100','00100','00100','00100','00100'), 'V': ('10001','10001','10001','10001','10001','01010','00100'),
    'W': ('10001','10001','10001','10101','10101','11011','10001'), 'Y': ('10001','10001','01010','00100','00100','00100','00100')}
BRANDS = ['VOLT COLA','AERO TYRES','SWIFTPAY','KITE MOBILE','ORBIT TEA','PACE SHOES']
BRAND_COLORS = [(.36,.025,.03),(.022,.12,.31),(.09,.23,.18),(.28,.075,.24),(.32,.15,.028),(.08,.11,.15)]


def ad_atlas(i, j, w, h):
    slot = min(5, j * 6 // h)
    local_y = j % 64
    label = BRANDS[slot]
    first = (w - len(label) * 24) // 2
    column, pixel_x = divmod(i - first, 24)
    row = (47 - local_y) // 4
    if 0 <= row < 7 and 0 <= column < len(label) and pixel_x < 20:
        glyph = FONT.get(label[column])
        if glyph and glyph[row][pixel_x // 4] == '1':
            return (.95, .93, .78)
    if local_y in range(6, 10):
        return (.82, .64, .30)
    return BRAND_COLORS[slot]


def crowd_atlas(i, j, w, h):
    cx, cy = (i % 16) / 16 - .5, (j % 24) / 24
    c = noise(i // 16, j // 24)
    if cx * cx + (cy - .72)**2 < .035:
        return (.35 + .25 * c, .22 + .18 * c, .13 + .12 * c)
    if abs(cx) < .34 and .08 < cy < .60:
        return (.12 + .68 * c, .16 + .66 * noise(j // 24, i // 16), .3 + .44 * (1 - c))
    return (.072, .09, .10)


m_grass = material('MownGrass', (.10,.31,.13), texture('Outfield2048', 2048, 2048, grass))
m_pitch = material('WornPitch', (.63,.50,.32), texture('Pitch1024x256', 1024, 256, pitch))
m_ad = material('Advertising', (.08,.12,.16), texture('AdvertisingAtlas', 512, 384, ad_atlas))
m_crowd = material('Crowd', (.55,.58,.60), texture('CrowdAtlas', 256, 96, crowd_atlas))
m_strip = material('PracticeSquare', (.52,.43,.245))
m_concrete = material('Concrete', (.48,.52,.55))
m_dark = material('Steel', (.075,.115,.145))
m_roof = material('Roof', (.17,.26,.29))
m_rope = material('Rope', (.91,.86,.64))
m_white = material('Chalk', (.86,.86,.80))
m_tree = material('Trees', (.085,.20,.15))
m_wall = material('Buildings', (.32,.40,.44))
m_screen = material('ScoreScreen', (.03,.05,.07))


def mesh(name, vs, faces, mat, uv=None, batch='Stadium'):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vs, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    data.materials.append(mat)
    if uv:
        layer = data.uv_layers.new()
        for loop in data.loops:
            layer.data[loop.index].uv = uv[loop.vertex_index]
    if batch:
        groups.setdefault((batch, mat.name), []).append(obj)
    return obj


def box(name, xyz, size, mat, angle=0, batch='Stadium'):
    x, y, z = xyz
    a, b, h = (s / 2 for s in size)
    cs, sn = math.cos(angle), math.sin(angle)
    verts = [(x + u * cs - v * sn, y + u * sn + v * cs, z + w)
             for w in (-h, h) for u, v in ((-a,-b),(a,-b),(a,b),(-a,b))]
    faces = [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
    return mesh(name, verts, faces, mat, batch=batch)


def quad(name, points, mat, uv=None, batch='Stadium'):
    return mesh(name, points, [(0,1,2,3)], mat, uv or [(0,0),(1,0),(1,1),(0,1)], batch)


def patch(name, x, y, z, dx, dy, mat, uv=None):
    return quad(name, [(x-dx,y-dy,z),(x+dx,y-dy,z),(x+dx,y+dy,z),(x-dx,y+dy,z)], mat, uv)


patch('Outfield',0,0,0,77,77,m_grass, [(-.164,-.121),(1.164,-.121),(1.164,1.121),(-.164,1.121)])
for x in (-8.4,-5.2,5.2,8.4):
    patch('Adjacent wicket square',x,0,.006,1.52,10.35,m_strip)
patch('Match pitch',0,0,.008,HALF_WIDTH,HALF_PITCH,m_pitch,[(0,0),(0,1),(1,1),(1,0)])

for end in (-1, 1):
    # White paint continuation beyond the pitch texture.
    for side in (-1, 1):
        patch('Popping crease extension',side*1.785,end*POPPING,.014,.26,.023,m_white)
    for n in (-1,0,1):
        box('Stump',(.1016*n,end*HALF_PITCH,.7112/2),(.0254,.0254,.7112),m_white)
    for n in (-1,1):
        box('Bail',(.051*n,end*HALF_PITCH,.717),(.112,.021,.017),m_white)
    box('Sightscreen frame',(0,end*66,4.0),(14.7,.65,8.0),m_dark)
    box('Sightscreen', (0,end*65.63,4.45),(14,.17,6.65),m_white)
    box('Sightscreen rear', (0,end*66.37,4.45),(14,.17,6.65),m_white)

rope_vertices, rope_faces = [], []
for i in range(144):
    a = TAU * i / 144
    for j in range(6):
        b = TAU * j / 6
        rope_vertices.append(((SQUARE + .095*math.cos(b))*math.cos(a),
                              (STRAIGHT + .095*math.cos(b))*math.sin(a), .10 + .095*math.sin(b)))
for i in range(144):
    for j in range(6):
        ni, nj = (i+1)%144, (j+1)%6
        rope_faces.append((i*6+j,i*6+nj,ni*6+nj,ni*6+j))
mesh('Boundary tube', rope_vertices, rope_faces, m_rope)

for i in range(28):
    a = TAU * (i + .5) / 28
    x,y = (SQUARE+1.3)*math.cos(a), (STRAIGHT+1.3)*math.sin(a)
    tx,ty = -math.sin(a)*2.45, math.cos(a)*2.45
    lo,hi = ((i%6)*64+1)/384, ((i%6+1)*64-1)/384
    quad('Advert board',[(x-tx,y-ty,.12),(x+tx,y+ty,.12),(x+tx,y+ty,1.12),(x-tx,y-ty,1.12)],
         m_ad,[(0,lo),(1,lo),(1,hi),(0,hi)])
    box('Board bracket',(x+.11*math.cos(a),y+.11*math.sin(a),.5),(.22,.22,1),m_dark)

for i in range(32):
    a = TAU * (i + .5) / 32
    if abs(math.cos(a)) < .23:
        continue
    cs, sn = math.cos(a), math.sin(a)
    for row in range(6):
        high = .50 + row*.62 + (1.2 if row >= 3 else 0)
        r = 66 + row * 1.25
        x,y = r*cs,(r+4)*sn
        box('Concrete tier',(x,y,high/2),(1.85,13.1,high),m_concrete,a)
        for person in range(14):
            d = (person - 6.5) * .86
            z = high + .14 + .1*noise(i+person,row)
            u = x - sn*d - .65*cs
            v = y + cs*d - .65*sn
            s = .30
            q = ((i*13+row*5+person)%16)/16
            quad('Impostor',[(u+s*sn,v-s*cs,z),(u-s*sn,v+s*cs,z),
                            (u-s*sn,v+s*cs,z+1),(u+s*sn,v-s*cs,z+1)],m_crowd,
                 [(q,0),(q+1/16,0),(q+1/16,.25),(q,.25)],batch=f'Crowd_{i//8}')

box('Pavilion',(-68,4,3.8),(8,26,7.6),m_roof)
box('Pavilion roof',(-66,4,7.8),(14,28,.33),m_dark)
box('Pavilion windows',(-63.9,4,5.3),(.14,24,2.1),m_wall)
for side in (-1,1):
    box('Dugout base',(side*61,-9, .4),(2.1,9,.8),m_concrete)
    box('Dugout roof',(side*61,-9, 2.2),(2.7,9.8,.23),m_roof)
    box('Dugout rear',(side*62,-9, 1.2),(.21,9,2.4),m_dark)
for x in (-55,55):
    for y in (-60,60):
        box('Floodlight pylon',(x,y,12),(.8,.8,24),m_dark)
        box('Floodlight head',(x,y,24),(5.4,.48,2.5),m_dark)
        for row in range(2):
            for panel in range(5):
                box('Floodlight fixture',(x+(panel-2)*.94,y-math.copysign(.31,y),23.5+row),(.72,.21,.64),m_white)
box('Manual scoreboard building',(55,-49,3.2),(12,4,6.4),m_dark)
for i in range(7):
    box('Manual score slot',(51.2+i*1.24,-46.95,4.5),(1.08,.16,1.3),m_roof)
box('Big screen structure',(-50,52,7.4),(15.5,1.4,9),m_dark)
quad('Big_Screen',[(-57.4,51.22,3.4),(-42.6,51.22,3.4),(-42.6,51.22,11.4),(-57.4,51.22,11.4)],m_screen,batch=None)

for i in range(70):
    a = TAU*i/70
    r = 86 + 3*noise(i,31)
    x,y = math.cos(a)*r,math.sin(a)*r
    height = 2.8 + 3.8*noise(i,3)
    vertices = [(x+1.7*math.cos(j*TAU/5),y+1.6*math.sin(j*TAU/5),0.2) for j in range(5)] + [(x,y,height)]
    mesh('Tree silhouette', vertices, [(j,(j+1)%5,5) for j in range(5)],m_tree,batch='Backdrop')
for i in range(9):
    x,y = -44 + 10.5*i, 95 + noise(i,19)*8
    height = 5 + 8*noise(i,13)
    box('Skyline silhouette',(x,y,height/2),(7.5,4,height),m_wall,batch='Backdrop')

for (group, mat_name), objects in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = f'{group}_{mat_name}'
    obj.data.calc_loop_triangles()
    stats[group] = stats.get(group, 0) + len(obj.data.loop_triangles)

stats['Stadium'] += 2  # Score screen, exported independently for live updates.
total = sum(stats.values())
assert stats['Backdrop'] < 2000 and total <= 60000, stats
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCES / 'RealGround.blend'), compress=True)
bpy.ops.export_scene.fbx(filepath=str(OUT / 'RealGround.fbx'), axis_forward='-Z', axis_up='Y',
                        apply_unit_scale=True, add_leaf_bones=False, use_mesh_modifiers=True, bake_anim=False)
(SOURCES / 'ground-budget.json').write_text(json.dumps({'triangles':stats,'total':total}, indent=2)+'\n')
