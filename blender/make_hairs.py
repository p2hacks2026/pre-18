# 担当：るか。髪型 8 種類を頭の形に合わせて作る。mii_temp.blend は読むだけで、書き換えない。
# 使い方（リポジトリ直下で）：blender --background blender/mii_temp.blend --python blender/make_hairs.py
# 出力：unity/Assets/_Project/Art/Resources/Hair/hair_1〜8.fbx と、blender/hair.blend
import bpy, math, random, os
from mathutils import Vector
from mathutils.bvhtree import BVHTree

OUT = bpy.path.abspath('//../unity/Assets/_Project/Art/Resources/Hair/')
BLEND = bpy.path.abspath('//hair.blend')

bpy.context.view_layer.update()
head = bpy.data.objects['Head mesh']
for o in list(bpy.data.objects):
    if o.name.startswith('hair'):
        bpy.data.objects.remove(o)

ev = head.evaluated_get(bpy.context.evaluated_depsgraph_get())
me = ev.to_mesh()
verts = [head.matrix_world @ v.co for v in me.vertices]
tree = BVHTree.FromPolygons(verts, [list(p.vertices) for p in me.polygons])
ev.to_mesh_clear()
lo = Vector([min(v[i] for v in verts) for i in range(3)])
hi = Vector([max(v[i] for v in verts) for i in range(3)])
cx, cy = (lo.x + hi.x) / 2, (lo.y + hi.y) / 2
TOP = hi.z


def head_r(theta, z):
    """頭の中心軸から、向き theta・高さ z で頭の表面までの距離。theta=0 が正面(-Y)"""
    d = Vector((math.sin(theta), -math.cos(theta), 0))
    z = min(max(z, lo.z + 0.01), TOP - 0.002)
    hit = tree.ray_cast(Vector((cx, cy, z)) + d * 3, -d)
    if hit[0] is None:
        return 0.0
    return Vector((hit[0].x - cx, hit[0].y - cy, 0)).length


def curve(keys, deg):
    for (a, x), (b, y) in zip(keys, keys[1:]):
        if a <= deg <= b:
            return x + (y - x) * (deg - a) / (b - a)
    return keys[-1][1]


def smooth(keys, deg, sigma):
    if sigma <= 0:
        return curve(keys, deg)
    total = weight = 0.0
    for k in range(-8, 9):
        d = abs(deg + k * sigma / 4)
        w = math.exp(-(k / 4) ** 2)
        total += w * curve(keys, min(d, 360 - d))
        weight += w
    return total / weight


def hair_material():
    mat = bpy.data.materials.get('hair') or bpy.data.materials.new('hair')
    mat.use_nodes = True
    color = (0.075, 0.036, 0.022, 1)
    bsdf = mat.node_tree.nodes['Principled BSDF']
    bsdf.inputs['Base Color'].default_value = color
    bsdf.inputs['Roughness'].default_value = 0.7
    mat.diffuse_color = color
    return mat


def make(name, hem, cols=144, rows=40, offset=0.045, sigma=4.0, hang=False,
         back=0.0, side=0.0, tip=0.0,           # 後ろ・横のふくらみ、毛先の反り（＋外はね / －内巻き）
         zig=0.0, period=0, front_zig=None,     # 毛先のギザギザ（深さと、何列ごとか）
         spike=0.0, flat=False, seed=1,         # 表面のとがり
         part=0.0, dome=None):                  # 分け目の深さ、大きなふくらみ(中心の高さ, 半分の高さ, 前の半径, 後ろの半径)
    rnd = random.Random(seed)
    top = dome[0] + dome[1] if dome else TOP + offset
    pts, faces = [Vector((cx, cy, top))], []
    noise = [[rnd.random() for _ in range(cols)] for _ in range(rows + 1)]
    for j in range(1, rows + 1):
        s = j / rows
        for i in range(cols):
            theta = math.tau * i / cols
            deg = math.degrees(theta)
            deg = 360 - deg if deg > 180 else deg
            bottom = smooth(hem, deg, sigma)
            wave = 0.0
            if period:  # 0=束の間、1=毛先
                wave = 1 - abs((i % period) / period - 0.5) * 2
                depth = front_zig if front_zig is not None and deg < 52 else zig
                bottom += depth * (0.5 - wave)
            z = top - (top - bottom) * s ** 1.5
            zr = z - offset * max(0.0, 1 - (top - z) / 0.25)
            r = head_r(theta, zr)
            if hang and zr < 1.85:  # 耳より下は、上の一番広い所からまっすぐ垂らす
                for k in range(1, 12):
                    r = max(r, head_r(theta, zr + (TOP - zr) * k / 12))
            low = max(0.0, min(1.0, (2.0 - z) / 0.45))
            sideness = max(0.0, min(1.0, (deg - 40) / 30))
            backness = max(0.0, min(1.0, (deg - 80) / 60))
            add = offset + side * sideness * low + back * backness * math.sin(math.pi * min(1.0, s))
            add += tip * sideness * max(0.0, (s - 0.75) / 0.25) ** 2 * (0.5 + wave if period else 1.0)
            # とがりは、まばらに互い違いに置く
            if spike and j % 2 == 0 and j < rows and i % 4 == (j // 2 % 2) * 2 and (deg > 50 or s < 0.5):
                add += spike * (0.8 + 0.4 * noise[j][i])
            if part:
                add -= part * math.exp(-(deg / 5.0) ** 2) * max(0.0, 1 - s * 0.3) * min(1.0, max(0.0, s * 5 - 1))
            rr = max(r + add, head_r(theta, z) + 0.022)
            if dome:
                zc, half, front, rear = dome
                big = front + (rear - front) * min(1.0, deg / 90)
                near = head_r(theta, z) + 0.03
                rr = max(big * math.sqrt(max(0.0, 1 - ((z - zc) / half) ** 2)), near)
                tuck = max(0.0, (s - 0.55) / 0.45) ** 2
                rr = rr * (1 - tuck) + near * tuck
            pts.append(Vector((cx + math.sin(theta) * rr, cy - math.cos(theta) * rr, z)))
    ring = lambda j, i: 1 + (j - 1) * cols + i % cols
    for i in range(cols):
        faces.append((0, ring(1, i), ring(1, i + 1)))
    for j in range(1, rows):
        for i in range(cols):
            faces.append((ring(j, i), ring(j + 1, i), ring(j + 1, i + 1), ring(j, i + 1)))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(pts, [], faces)
    mesh.update()
    for p in mesh.polygons:
        p.use_smooth = not flat
    mesh.materials.append(hair_material())
    ob = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(ob)
    mod = ob.modifiers.new('thick', 'SOLIDIFY')
    mod.thickness = 0.018
    outward = sum(p.normal.dot(p.center - Vector((cx, cy, 1.75))) for p in mesh.polygons) > 0
    mod.offset = -1 if outward else 1
    return ob


def part_object(name, pts, faces):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(pts, [], faces)
    mesh.update()
    for p in mesh.polygons:
        p.use_smooth = True
    mesh.materials.append(hair_material())
    ob = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def blob(center, rx, ry, rz, around=16, down=10):
    """丸いかたまり（結び目）"""
    c = Vector(center)
    pts, faces = [c + Vector((0, 0, rz))], []
    for j in range(1, down):
        a = math.pi * j / down
        for i in range(around):
            b = math.tau * i / around
            pts.append(c + Vector((rx * math.sin(a) * math.cos(b), ry * math.sin(a) * math.sin(b), rz * math.cos(a))))
    pts.append(c - Vector((0, 0, rz)))
    ring = lambda j, i: 1 + (j - 1) * around + i % around
    for i in range(around):
        faces.append((0, ring(1, i), ring(1, i + 1)))
        faces.append((len(pts) - 1, ring(down - 1, i + 1), ring(down - 1, i)))
    for j in range(1, down - 1):
        for i in range(around):
            faces.append((ring(j, i), ring(j + 1, i), ring(j + 1, i + 1), ring(j, i + 1)))
    return part_object("blob", pts, faces)


def tail(path, radii, around=16):
    """通る点と太さを指定した、先の細い束（左右に平らにしない丸い筒）"""
    path = [Vector(p) for p in path]
    pts, faces = [], []
    for k, p in enumerate(path):
        d = (path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]).normalized()
        u = Vector((1, 0, 0))
        v = d.cross(u).normalized()
        for i in range(around):
            b = math.tau * i / around
            pts.append(p + (u * math.cos(b) + v * math.sin(b)) * radii[k])
    for k in range(len(path) - 1):
        for i in range(around):
            a, n = k * around + i, k * around + (i + 1) % around
            faces.append((a, n, n + around, a + around))
    faces.append(tuple(reversed(range(around))))
    faces.append(tuple(range(len(pts) - around, len(pts))))
    return part_object("tail", pts, faces)


def join(cap, parts):
    """厚みを付けた本体と、足した部品を1つにまとめる"""
    bpy.context.view_layer.objects.active = cap
    bpy.ops.object.select_all(action='DESELECT')
    cap.select_set(True)
    bpy.ops.object.modifier_apply(modifier='thick')
    for p in parts:
        p.select_set(True)
    bpy.ops.object.join()
    return cap


# (正面からの角度, 生え際・毛先の高さ)
HAIRS = [
    # 1 外はねボブ
    make('hair_1', [(0, 1.97), (44, 1.96), (54, 1.62), (68, 1.45), (180, 1.46)],
         sigma=2.5, hang=True, back=0.03, side=0.03, tip=0.06, cols=144, zig=0.10, period=16, front_zig=0.0),
    # 2 丸いボブ
    make('hair_2', [(0, 1.97), (44, 1.96), (54, 1.60), (70, 1.38), (110, 1.45), (180, 1.50)],
         sigma=3.0, hang=True, back=0.09, side=0.07, tip=-0.07),
    # 3 ロング
    make('hair_3', [(0, 1.98), (46, 1.97), (56, 1.48), (66, 1.30), (180, 1.28)],
         sigma=2.0, hang=True, side=0.02, rows=52),
    # 4 短髪
    make('hair_4', [(0, 2.00), (38, 1.97), (55, 1.86), (68, 1.74), (78, 1.74), (92, 1.84), (130, 1.66), (180, 1.58)],
         offset=0.038, sigma=4.0, zig=0.035, period=16),
    # 5 ツンツン短髪
    make('hair_5', [(0, 2.01), (36, 1.97), (55, 1.84), (72, 1.72), (95, 1.82), (135, 1.62), (180, 1.54)],
         cols=28, rows=7, offset=0.05, sigma=3.0, zig=0.09, period=2, spike=0.09, flat=True, seed=5),
    # 6 ふさふさミディアム
    make('hair_6', [(0, 2.03), (30, 1.95), (50, 1.84), (62, 1.55), (90, 1.44), (180, 1.40)],
         cols=32, rows=8, offset=0.055, sigma=3.0, hang=True, side=0.03, tip=0.03,
         zig=0.13, period=2, front_zig=0.08, spike=0.07, flat=True, seed=6),
]

# 7 ポニーテール
HAIRS.append(join(
    make('hair_7', [(0, 1.97), (42, 1.96), (55, 1.88), (66, 1.74), (80, 1.80), (100, 1.80), (135, 1.66), (180, 1.60)], offset=0.042, sigma=3.0),
    [blob((cx, cy + 0.36, 2.10), 0.075, 0.06, 0.075),
     tail([(cx, cy + 0.32, 2.09), (cx, cy + 0.43, 2.14), (cx, cy + 0.52, 2.08), (cx, cy + 0.55, 1.95), (cx, cy + 0.54, 1.82),
           (cx, cy + 0.57, 1.72), (cx, cy + 0.65, 1.66)], [0.06, 0.11, 0.135, 0.125, 0.095, 0.055, 0.002])]))
# 8 アフロ風ボリューム
HAIRS.append(make('hair_8', [(0, 2.00), (45, 1.96), (60, 1.85), (70, 1.68), (80, 1.68), (90, 1.82), (110, 1.78), (180, 1.60)],
                  offset=0.045, sigma=3.0, dome=(1.98, 0.36, 0.45, 0.53)))

# 体の原点のまま、髪だけを1つずつ書き出す
os.makedirs(OUT, exist_ok=True)
for ob in HAIRS:
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=OUT + ob.name + '.fbx', use_selection=True, object_types={'MESH'},
                             apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, bake_anim=False)

# 手直し用の .blend。顔の見た目が分かるように、キャラも一緒に残す
for ob in HAIRS[1:]:
    ob.hide_set(True)
    ob.hide_render = True
bpy.ops.wm.save_as_mainfile(filepath=BLEND, copy=True)
