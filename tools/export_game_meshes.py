"""Export KESHIPIN XR game meshes from the proposal concept geometry.

Usage:
  blender -b -P export_game_meshes.py -- <output_dir>

Authoring uses Blender metres, Z up, matching render_scenes.py.
FBX export converts to Unity Y up.
"""

import math
import random
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1 :]
OUT = Path(ARGS[0]).resolve()
OUT.mkdir(parents=True, exist_ok=True)

ERASER_LENGTH = 0.043
ERASER_WIDTH = 0.017
ERASER_HEIGHT = 0.011
SCALE = ERASER_LENGTH / 0.060


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def box(name, size, location, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel > 0.0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 3
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj


def cylinder(name, radius, depth, location, vertices=24):
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=vertices, radius=radius, depth=depth, location=location
    )
    obj = bpy.context.object
    obj.name = name
    return obj


def cone(name, radius, depth, location, vertices=6, rotation=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cone_add(
        vertices=vertices,
        radius1=radius,
        depth=depth,
        location=location,
        rotation=rotation,
    )
    obj = bpy.context.object
    obj.name = name
    return obj


def empty(name):
    obj = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(obj)
    return obj


def parent_all(parent, parts):
    for part in parts:
        part.parent = parent


def tube(name, start, end, radius):
    start_v = Vector(start)
    end_v = Vector(end)
    direction = end_v - start_v
    length = direction.length
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=8,
        radius=radius,
        depth=max(length, 0.0001),
        location=(start_v + end_v) * 0.5,
    )
    obj = bpy.context.object
    obj.name = name
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = direction.to_track_quat("Z", "Y")
    return obj


def wire_box(parent, size, radius=0.0011, centered=False):
    hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
    z0, z1 = (-hz, hz) if centered else (0.0, hz * 2.0)
    corners = [
        (-hx, -hy, z0),
        (hx, -hy, z0),
        (hx, hy, z0),
        (-hx, hy, z0),
        (-hx, -hy, z1),
        (hx, -hy, z1),
        (hx, hy, z1),
        (-hx, hy, z1),
    ]
    edges = (
        (0, 1),
        (1, 2),
        (2, 3),
        (3, 0),
        (4, 5),
        (5, 6),
        (6, 7),
        (7, 4),
        (0, 4),
        (1, 5),
        (2, 6),
        (3, 7),
    )
    parts = []
    for i, (a, b) in enumerate(edges):
        parts.append(tube("Wire%02d" % i, corners[a], corners[b], radius))
    parent_all(parent, parts)
    return parts


def export_selected(path):
    bpy.ops.export_scene.fbx(
        filepath=str(path),
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        bake_space_transform=True,
        add_leaf_bones=False,
        mesh_smooth_type="FACE",
        path_mode="AUTO",
    )


def select_tree(root):
    bpy.ops.object.select_all(action="DESELECT")
    stack = [root]
    while stack:
        obj = stack.pop()
        obj.select_set(True)
        stack.extend(list(obj.children))
    bpy.context.view_layer.objects.active = root


def export_root(root, filename):
    select_tree(root)
    export_selected(OUT / filename)


def make_eraser():
    reset_scene()
    root = empty("Eraser")
    core = box("Core", (ERASER_LENGTH, ERASER_WIDTH, ERASER_HEIGHT), (0.0, 0.0, 0.0), bevel=0.0022)
    sleeve_len = 0.040 * SCALE
    sleeve = box(
        "Sleeve",
        (sleeve_len, ERASER_WIDTH + 0.0012, ERASER_HEIGHT + 0.0012),
        (-0.0095 * SCALE, 0.0, 0.0),
        bevel=0.0012,
    )
    band = box(
        "Band",
        (sleeve_len + 0.0004, 0.0032, ERASER_HEIGHT + 0.0014),
        (-0.0095 * SCALE, 0.0, 0.0),
        bevel=0.0004,
    )
    parent_all(root, (core, sleeve, band))
    export_root(root, "Eraser.fbx")


def make_book():
    reset_scene()
    root = empty("Book")
    x, y, z = 0.12, 0.085, 0.025
    pages = box("Pages", (x - 0.006, y - 0.006, z - 0.004), (0.0, 0.001, 0.0))
    cover_bot = box("CoverBottom", (x, y, 0.0025), (0.0, 0.0, -z * 0.5 + 0.00125), bevel=0.0008)
    cover_top = box("CoverTop", (x, y, 0.0025), (0.0, 0.0, z * 0.5 - 0.00125), bevel=0.0008)
    spine = box("Spine", (x, 0.003, z), (0.0, -y * 0.5 + 0.0015, 0.0), bevel=0.0008)
    parent_all(root, (pages, cover_bot, cover_top, spine))
    wire = empty("Wire")
    wire.parent = root
    wire_box(wire, (x + 0.004, y + 0.004, z + 0.004), centered=True)
    export_root(root, "Book.fbx")


def make_pencil_case():
    reset_scene()
    root = empty("PencilCase")
    x, y, z = 0.09, 0.035, 0.028
    body = box("Body", (x, y, z), (0.0, 0.0, 0.0), bevel=0.006)
    parent_all(root, (body,))
    wire = empty("Wire")
    wire.parent = root
    wire_box(wire, (x + 0.004, y + 0.004, z + 0.004), centered=True)
    export_root(root, "PencilCase.fbx")


def make_ruler():
    reset_scene()
    root = empty("Ruler")
    length, thickness, height = 0.16, 0.022, 0.006
    body = box("Body", (length, thickness, height), (0.0, 0.0, 0.0), bevel=0.0006)
    ticks = []
    count = 16
    for i in range(count + 1):
        tall = 0.0032 if i % 2 == 0 else 0.002
        x = -length * 0.5 + 0.004 + i * (length - 0.008) / count
        ticks.append(
            box(
                "Tick%02d" % i,
                (0.0006, tall, 0.0012),
                (x, thickness * 0.5 - tall * 0.5, height * 0.5 + 0.0004),
            )
        )
    parent_all(root, [body] + ticks)
    export_root(root, "Ruler.fbx")


def make_cup():
    reset_scene()
    root = empty("Cup")
    body = cylinder("Body", 0.02, 0.05, (0.0, 0.0, 0.0), vertices=20)
    parent_all(root, (body,))
    wire = empty("Wire")
    wire.parent = root
    wire_box(wire, (0.044, 0.044, 0.054), centered=True)
    export_root(root, "Cup.fbx")


def make_ice():
    reset_scene()
    root = empty("IcePatch")
    rng = random.Random(4)
    radius = 0.05
    points = []
    for i in range(22):
        a = 2.0 * math.pi * i / 22.0
        r = radius * (1.0 + rng.uniform(-0.13, 0.13))
        points.append((r * 1.25 * math.cos(a), r * 0.85 * math.sin(a)))
    mesh = bpy.data.meshes.new("Surface")
    bm = bmesh.new()
    face = bm.faces.new([bm.verts.new((x, y, 0.0006)) for x, y in points])
    if face.normal.z < 0:
        face.normal_flip()
    extruded = bmesh.ops.extrude_face_region(bm, geom=[face])
    verts = [v for v in extruded["geom"] if isinstance(v, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=verts, vec=(0.0, 0.0, 0.0026))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    surface = bpy.data.objects.new("Surface", mesh)
    bpy.context.collection.objects.link(surface)
    shards = []
    for i in range(18):
        x, y = points[rng.randrange(len(points))]
        height = rng.uniform(0.008, 0.022)
        shards.append(
            cone(
                "Shard%02d" % i,
                height * 0.24,
                height,
                (x + rng.uniform(-0.004, 0.004), y + rng.uniform(-0.004, 0.004), height * 0.5),
                rotation=(rng.uniform(-0.4, 0.4), rng.uniform(-0.4, 0.4), 0.0),
            )
        )
    parent_all(root, [surface] + shards)
    export_root(root, "IcePatch.fbx")


def make_board_frame():
    reset_scene()
    root = empty("BoardFrame")
    hx, hy = 0.30 - 0.012, 0.20 - 0.012
    lift = 0.0015
    parts = [
        box("EdgeYN", (hx * 2.0, 0.004, 0.002), (0.0, -hy, lift)),
        box("EdgeYP", (hx * 2.0, 0.004, 0.002), (0.0, hy, lift)),
        box("EdgeXP", (0.004, hy * 2.0, 0.002), (hx, 0.0, lift)),
        box("EdgeXN", (0.004, hy * 2.0, 0.002), (-hx, 0.0, lift)),
    ]
    parent_all(root, parts)
    export_root(root, "BoardFrame.fbx")


def make_arrow():
    reset_scene()
    root = empty("CpuArrow")
    width = 0.012
    # Blender -Y becomes Unity +Z after this FBX axis conversion.
    start = Vector((0.0, 0.04, 0.003))
    end = Vector((0.0, -0.05, 0.003))
    d = (end - start).normalized()
    n = Vector((-d.y, d.x, 0.0))
    head = end - d * width * 2.4
    pts = [
        start + n * width * 0.25,
        head + n * width * 0.5,
        head + n * width * 1.25,
        end,
        head - n * width * 1.25,
        head - n * width * 0.5,
        start - n * width * 0.25,
    ]
    mesh = bpy.data.meshes.new("Arrow")
    bm = bmesh.new()
    face = bm.faces.new([bm.verts.new((p.x, p.y, p.z)) for p in pts])
    if face.normal.z < 0:
        face.normal_flip()
    extruded = bmesh.ops.extrude_face_region(bm, geom=[face])
    verts = [v for v in extruded["geom"] if isinstance(v, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=verts, vec=(0.0, 0.0, 0.0014))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    arrow = bpy.data.objects.new("Arrow", mesh)
    bpy.context.collection.objects.link(arrow)
    parent_all(root, (arrow,))
    export_root(root, "CpuArrow.fbx")


def make_watch():
    reset_scene()
    root = empty("WatchBody")
    case = cylinder("Case", 0.021, 0.008, (0.0, 0.0, 0.0), vertices=32)
    rim = cylinder("Rim", 0.023, 0.0024, (0.0, 0.0, 0.0042), vertices=32)
    strap_parts = [case, rim]
    for side, name in ((1.0, "StrapA"), (-1.0, "StrapB")):
        for step in range(5):
            angle = side * (0.55 + step * 0.28)
            radius = 0.034
            loc = (0.0, math.sin(angle) * radius, -math.cos(angle) * radius + 0.004)
            piece = box(name + str(step), (0.018, 0.011, 0.0032), loc)
            piece.rotation_euler = (angle, 0.0, 0.0)
            strap_parts.append(piece)
        lug = box(name + "Lug", (0.016, 0.008, 0.004), (0.0, side * 0.022, 0.0))
        strap_parts.append(lug)
    buckle = box("Buckle", (0.012, 0.006, 0.004), (0.0, 0.0, -0.034))
    strap_parts.append(buckle)
    parent_all(root, strap_parts)
    export_root(root, "WatchBody.fbx")


def make_card():
    reset_scene()
    root = empty("IceCard")
    body = box("Body", (0.038, 0.054, 0.0016), (0.0, 0.0, 0.0), bevel=0.004)
    parent_all(root, (body,))
    export_root(root, "IceCard.fbx")


def make_starburst():
    reset_scene()
    root = empty("Starburst")
    rng = random.Random(2)
    radius = 0.034
    spikes = []
    for i in range(11):
        a = 2.0 * math.pi * (i + rng.uniform(-0.2, 0.2)) / 11.0
        r0, r1 = radius * 0.62, radius * rng.uniform(1.0, 1.55)
        lift = rng.uniform(0.0, 0.014)
        start = (r0 * math.cos(a), r0 * math.sin(a), 0.012 + lift)
        end = (r1 * math.cos(a), r1 * math.sin(a), 0.012 + lift * 1.6)
        spikes.append(tube("Spike%02d" % i, start, end, 0.0014))
    parent_all(root, spikes)
    export_root(root, "Starburst.fbx")


def main():
    make_eraser()
    make_book()
    make_pencil_case()
    make_ruler()
    make_cup()
    make_ice()
    make_board_frame()
    make_arrow()
    make_watch()
    make_card()
    make_starburst()
    print("EXPORTED", OUT)


if __name__ == "__main__":
    main()
