# 担当：るか。真ん中分けの髪を頭の形に合わせて作り直し、mii_temp.fbx に書き出す。
# 使い方（リポジトリ直下で）：blender --background blender/mii_temp.blend --python blender/make_hair.py
import bpy, sys, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree

FBX = bpy.path.abspath('//../unity/Assets/_Project/Art/mii_temp.fbx')


bpy.context.view_layer.update()
head = bpy.data.objects['Head mesh']
arm = head.parent
for o in list(bpy.data.objects):
    if o.name.startswith('hair'):
        bpy.data.objects.remove(o)

dg = bpy.context.evaluated_depsgraph_get()
ev = head.evaluated_get(dg)
me = ev.to_mesh()
verts = [head.matrix_world @ v.co for v in me.vertices]
tree = BVHTree.FromPolygons(verts, [list(p.vertices) for p in me.polygons])
ev.to_mesh_clear()
lo = Vector([min(v[i] for v in verts) for i in range(3)])
hi = Vector([max(v[i] for v in verts) for i in range(3)])
cx, cy = (lo.x + hi.x) / 2, (lo.y + hi.y) / 2
TOP = hi.z
print('HEAD', [round(v, 3) for v in lo], [round(v, 3) for v in hi])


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
            t = (deg - a) / (b - a)
            pass
            return x + (y - x) * t
    return keys[-1][1]


def smooth(keys, deg):
    """生え際がガタつかないように、前後の角度をならす"""
    ws = [(math.exp(-(k / 5.0) ** 2), min(180, abs(deg + k))) for k in range(-10, 11)]
    return sum(w * curve(keys, min(d, 360 - d)) for w, d in ws) / sum(w for w, d in ws)


def make(name, hem_keys, offset, hang, flare, curl, part):
    cols, rows = 144, 48
    pts, faces = [], []
    pts.append(Vector((cx, cy, TOP + offset)))
    for j in range(1, rows + 1):
        s = j / rows
        for i in range(cols):
            theta = math.tau * i / cols
            deg = math.degrees(theta)
            deg = 360 - deg if deg > 180 else deg
            hem = smooth(hem_keys, deg)
            top = TOP + offset
            z = top - (top - hem) * s ** 1.6
            # 頭のてっぺんより上は、丸みを保つように少し下の半径を使う
            zr = z - offset * max(0.0, 1 - (top - z) / 0.25)
            r = head_r(theta, zr)
            if hang:  # 耳より下は、上の一番広い所からまっすぐ垂らす
                for k in range(1, 12):
                    zz = zr + (TOP - zr) * k / 12
                    if zr < 1.85:
                        r = max(r, head_r(theta, zz))
            add = offset
            side = min(1.0, max(0.0, (deg - 40) / 40))
            add += flare * side * max(0.0, min(1.0, (1.95 - z) / 0.4))
            tip = max(0.0, (s - 0.82) / 0.18) ** 2
            add -= curl * tip * side
            if part:  # 真ん中の分け目
                add -= part * math.exp(-(deg / 5.0) ** 2) * max(0.0, 1 - s * 0.3) * min(1.0, max(0.0, s * 5 - 1))
            rr = max(r + add, head_r(theta, z) + 0.022)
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
        p.use_smooth = True
    mat = bpy.data.materials.get('hair') or bpy.data.materials.new('hair')
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes['Principled BSDF']
    color = (0.075, 0.036, 0.022, 1)
    bsdf.inputs['Base Color'].default_value = color
    bsdf.inputs['Roughness'].default_value = 0.7
    mat.diffuse_color = color
    mesh.materials.append(mat)
    ob = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(ob)
    mod = ob.modifiers.new('thick', 'SOLIDIFY')
    mod.thickness = 0.018
    mod.offset = -1 if sum((p.normal.dot(p.center - Vector((cx, cy, 1.75)))) for p in mesh.polygons) > 0 else 1
    # 頭の骨に付ける（見た目の位置は変えない）
    world = ob.matrix_world.copy()
    ob.parent = arm
    ob.parent_type = 'BONE'
    ob.parent_bone = 'Head'
    bpy.context.view_layer.update()
    ob.matrix_world = world
    return ob


# (正面からの角度, 生え際・毛先の高さ)
make('hair', [(0, 2.09), (10, 2.045), (25, 1.99), (40, 1.93), (50, 1.86), (62, 1.62), (74, 1.46), (95, 1.41), (180, 1.40)],
     offset=0.045, hang=True, flare=0.055, curl=0.05, part=0.02)

bpy.ops.wm.save_mainfile()
bpy.ops.object.select_all(action='DESELECT')
for o in bpy.context.view_layer.objects:
    if o.type in ('ARMATURE', 'MESH'):
        o.select_set(True)
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={'ARMATURE', 'MESH'},
                         apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                         bake_space_transform=True, add_leaf_bones=True, bake_anim=False)
