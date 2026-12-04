"""Add a parcel pickup animation to the courier.

The courier crouches, picks a cardboard parcel up off the ground with both hands,
lifts it over the right shoulder and drops it into the backpack. The bag lid opens
for the parcel and shuts again.

What this adds to the courier file:
  Parcel   a cardboard box with yellow tape, skinned to a new "parcel" bone. Its rest place
           is inside the backpack, so in Idle and Walk it is hidden in the closed bag.
  bag_lid  a new bone. The bag's lid and carry handle follow it, so the lid can open.
  Bag      gets an opening under the lid (dark inside), so the parcel really goes in.
  Pickup   a new 60-frame action (2.5 s at 24 fps). It starts and ends on the first
           frame of Idle, so the game can blend into it and back out.
Idle and Walk are not changed, except that they also hold the two new bones in their rest places.

Run (Blender 5):
  Blender -b Game/ParcelRush/ArtSource/main_character-walk-animation_outfits.blend
          --python add_pickup_animation.py --
          Game/ParcelRush/ArtSource/main_character-walk-animation_pickup.blend
"""
import bpy
import bmesh
import math
import sys
from mathutils import Vector, Matrix, Quaternion

OUT = sys.argv[sys.argv.index("--") + 1]

# ---------------------------------------------------------------------------
# STYLE - sizes in metres. The courier is 1.72 m tall, faces -Y, and the bag is on the back (+Y).
# ---------------------------------------------------------------------------
PARCEL_SIZE = Vector((0.19, 0.13, 0.15))      # left-right, front-back, height (must fit in the bag)
PARCEL_GROUND = Vector((0.0, -0.34, 0.075))   # centre of the parcel waiting on the ground
TAPE_WIDTH = 0.045
RIM = 0.006               # wall left around the opening at the top of the bag
CAVITY_DEPTH = 0.25       # how deep the inside of the bag is
LID_OPEN = 115            # degrees
GRIP_OUT = 0.03           # wrist distance from the side of the parcel
GRIP_UP = 0.10            # wrist height above the middle of the parcel
COLOURS = {
    "ParcelCardboard": (0.56, 0.34, 0.16),
    "ParcelTape":      (0.98, 0.80, 0.12),
    "ParcelLabel":     (0.95, 0.95, 0.95),
    "BagInside":       (0.035, 0.035, 0.045),
}

# ---------------------------------------------------------------------------
# TIMING - frames at 24 fps
# ---------------------------------------------------------------------------
END = 60
GRIP = 14          # both hands on the parcel
LIFT = 28          # parcel held in front of the chest
LET_GO_L = 31      # left hand lets go
OVER = 38          # parcel over the right shoulder
RELEASE = 43       # parcel let go above the open bag
LANDED = 48        # parcel inside the bag
ARM_DOWN = 55      # right arm back by the side

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
# Body key poses: hips offset, then rotations about world axes in degrees, parent bones first.
# +X bends forward; -Z turns the right shoulder back; head -Z looks over the right shoulder.
CROUCH = dict(off=(0, 0.08, -0.45), rot=[("hips", X, 38), ("spine", X, 26), ("chest", X, 20),
                                          ("neck", X, -16), ("head", X, -10)])
TWIST = dict(off=(0, 0.0, -0.02), rot=[("hips", Z, -5), ("spine", Z, -8), ("chest", Z, -12), ("chest", X, -6),
                                        ("shoulder.R", Y, 14), ("head", Z, -28)])
POSES = {
    1: dict(),
    GRIP - 1: CROUCH,
    GRIP + 3: dict(off=(0, 0.09, -0.46), rot=CROUCH["rot"]),
    LIFT: dict(off=(0, 0.03, -0.04), rot=[("hips", X, 5), ("spine", X, 3), ("neck", X, -2), ("head", X, 6)]),
    OVER: TWIST,
    RELEASE + 1: TWIST,
    LANDED + 3: dict(off=(0, 0, -0.035), rot=[("hips", X, 3), ("chest", X, 3)]),
    END: dict(),
}
FK_BONES = ["hips", "spine", "chest", "neck", "head", "shoulder.L", "shoulder.R"]
ARM_BONES = ["upper_arm.L", "upper_arm.R", "forearm.L", "forearm.R"]

scene = bpy.context.scene
rig = bpy.data.objects["CourierRig"]
bag = bpy.data.objects["Bag"]


def update():
    bpy.context.view_layer.update()


def smooth(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def material(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    rgba = (*COLOURS[name], 1.0)
    m.diffuse_color = rgba
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Roughness"].default_value = 0.75
    return m


# ---------------------------------------------------------------------------
# 1. The bag: find the lid, cut an opening under it
# ---------------------------------------------------------------------------
rig.data.pose_position = 'REST'
update()
to_arm = rig.matrix_world.inverted() @ bag.matrix_world     # bag mesh -> armature space

bm = bmesh.new()
bm.from_mesh(bag.data)
bm.verts.ensure_lookup_table()
deform = bm.verts.layers.deform.verify()

comp = [-1] * len(bm.verts)
comps = []
for start in bm.verts:
    if comp[start.index] >= 0:
        continue
    stack, members = [start], []
    comp[start.index] = len(comps)
    while stack:
        v = stack.pop()
        members.append(v)
        for e in v.link_edges:
            o = e.other_vert(v)
            if comp[o.index] < 0:
                comp[o.index] = len(comps)
                stack.append(o)
    comps.append(members)


def zs(vs):
    return [(to_arm @ v.co).z for v in vs]


body = min(comps, key=lambda c: min(zs(c)))
body_set = set(body)
body_top = max(zs(body))
lid_verts = [v for c in comps if c is not body and min(zs(c)) > body_top - 0.02 for v in c]
lid_pts = [to_arm @ v.co for v in lid_verts]
lo = Vector([min(p[i] for p in lid_pts) for i in range(3)])
hi = Vector([max(p[i] for p in lid_pts) for i in range(3)])
print(f"BAG parts={len(comps)} body_top={body_top:.3f} lid+handle verts={len(lid_verts)} lid box {lo} .. {hi}")

# the flat top of the bag body (it sits 1 cm inside the closed lid)
rot = to_arm.to_3x3()
tops = [f for f in bm.faces if all(v in body_set for v in f.verts) and (rot @ f.normal).normalized().z > 0.999]
top_z = max((to_arm @ f.calc_center_median()).z for f in tops)
top = max((f for f in tops if (to_arm @ f.calc_center_median()).z > top_z - 0.001), key=lambda f: f.calc_area())
opening = [to_arm @ v.co for v in top.verts]
op_lo = Vector([min(p[i] for p in opening) for i in range(3)])
op_hi = Vector([max(p[i] for p in opening) for i in range(3)])

inside_mat = len(bag.data.materials)
bag.data.materials.append(material("BagInside"))
bmesh.ops.inset_region(bm, faces=[top], thickness=RIM, depth=0.0, use_even_offset=True)
ext = bmesh.ops.extrude_face_region(bm, geom=[top])
new_verts = [g for g in ext['geom'] if isinstance(g, bmesh.types.BMVert)]
new_faces = [g for g in ext['geom'] if isinstance(g, bmesh.types.BMFace)]
bmesh.ops.translate(bm, verts=new_verts, vec=to_arm.inverted().to_3x3() @ Vector((0, 0, -CAVITY_DEPTH)))
bmesh.ops.delete(bm, geom=[top], context='FACES')

# the bag body after the cut (it now has the rim and the inside walls too)
body_set, stack = {body[0]}, [body[0]]
while stack:
    for e in stack.pop().link_edges:
        for o in e.verts:
            if o not in body_set:
                body_set.add(o)
                stack.append(o)
chest_i = bag.vertex_groups["chest"].index
lid_i = bag.vertex_groups.new(name="bag_lid").index
for v in body_set:
    v[deform].clear()
    v[deform][chest_i] = 1.0
for v in lid_verts:
    v[deform].clear()
    v[deform][lid_i] = 1.0
body_faces = [f for f in bm.faces if f.verts[0] in body_set]
new_set = set(new_verts)
inner = set(new_faces) | {f for f in body_faces if any(v in new_set for v in f.verts)}
for f in inner:
    f.material_index = inside_mat
    f.smooth = False
bmesh.ops.recalc_face_normals(bm, faces=body_faces)
bm.to_mesh(bag.data)
bm.free()
bag.data.update()

inner_lo = op_lo + Vector((RIM, RIM, 0))
inner_hi = op_hi - Vector((RIM, RIM, 0))
floor_z = op_lo.z - CAVITY_DEPTH
in_bag = Vector(((inner_lo.x + inner_hi.x) / 2, (inner_lo.y + inner_hi.y) / 2, floor_z + PARCEL_SIZE.z / 2 + 0.004))
print(f"BAG opening x {inner_lo.x:.3f}..{inner_hi.x:.3f}  y {inner_lo.y:.3f}..{inner_hi.y:.3f}  floor z {floor_z:.3f}"
      f"  parcel fits: {PARCEL_SIZE.x < inner_hi.x - inner_lo.x and PARCEL_SIZE.y < inner_hi.y - inner_lo.y and PARCEL_SIZE.z < CAVITY_DEPTH}")

# ---------------------------------------------------------------------------
# 2. Two new bones, both on the chest (the bone the bag follows)
# ---------------------------------------------------------------------------
rig.hide_set(False)
bpy.context.view_layer.objects.active = rig
rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
eb = rig.data.edit_bones
lid_b = eb.new("bag_lid")                     # lies on the hinge: the back-bottom edge of the lid
lid_b.head = (lo.x, hi.y, lo.z)
lid_b.tail = (hi.x, hi.y, lo.z)
lid_b.roll = 0.0
parcel_b = eb.new("parcel")                   # rest place: inside the bag
parcel_b.head = in_bag
parcel_b.tail = in_bag + Vector((0, 0, 0.12))
parcel_b.roll = 0.0
for b in (lid_b, parcel_b):
    b.parent = eb["chest"]
    b.use_connect = False
    b.use_deform = True
bpy.ops.object.mode_set(mode='OBJECT')
for name in ("bag_lid", "parcel"):
    rig.pose.bones[name].rotation_mode = 'QUATERNION'

# ---------------------------------------------------------------------------
# 3. The parcel: a cardboard box with a tape band and a label
# ---------------------------------------------------------------------------
pm = bmesh.new()


def box(centre, size, mat, bevel=0.0):
    r = bmesh.ops.create_cube(pm, size=1.0)
    vs = r['verts']
    for v in vs:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(centre)
    faces = {f for v in vs for f in v.link_faces}
    for f in faces:
        f.material_index = mat
    if bevel:
        edges = list({e for v in vs for e in v.link_edges})
        for f in bmesh.ops.bevel(pm, geom=edges, offset=bevel, segments=2, profile=0.5,
                                 affect='EDGES', clamp_overlap=True)['faces']:
            f.material_index = mat


sx, sy, sz = PARCEL_SIZE
box((0, 0, 0), (sx, sy, sz), 0, bevel=0.006)
box((0, 0, 0), (TAPE_WIDTH, sy + 0.003, sz + 0.003), 1)
box((0.06, 0.0, sz / 2 + 0.0015), (0.06, 0.075, 0.0035), 2)
for v in pm.verts:
    v.co += in_bag
for f in pm.faces:
    f.smooth = False
parcel_me = bpy.data.meshes.new("Parcel")
pm.to_mesh(parcel_me)
pm.free()
for name in ("ParcelCardboard", "ParcelTape", "ParcelLabel"):
    parcel_me.materials.append(material(name))
parcel = bpy.data.objects.new("Parcel", parcel_me)
bag.users_collection[0].objects.link(parcel)
parcel.vertex_groups.new(name="parcel").add(list(range(len(parcel_me.vertices))), 1.0, 'REPLACE')
mod = parcel.modifiers.new("Armature", 'ARMATURE')
mod.object = rig
parcel.parent = rig
parcel.matrix_parent_inverse = rig.matrix_world.inverted()

# ---------------------------------------------------------------------------
# 4. Neutral pose = first frame of Idle; also park the new bones in Idle and Walk
# ---------------------------------------------------------------------------
rig.data.pose_position = 'POSE'
ad = rig.animation_data


def use_action(act):
    ad.action = act
    if ad.action_slot is None:
        ad.action_slot = act.slots[0]


for act in (bpy.data.actions["Idle"], bpy.data.actions["Walk"]):
    use_action(act)
    scene.frame_set(int(act.frame_range[0]))
    for name in ("bag_lid", "parcel"):
        pb = rig.pose.bones[name]
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.keyframe_insert("location", frame=act.frame_range[0], group=name)
        pb.keyframe_insert("rotation_quaternion", frame=act.frame_range[0], group=name)

use_action(bpy.data.actions["Idle"])
scene.frame_set(1)
NEUTRAL = {pb.name: (pb.location.copy(), pb.rotation_quaternion.copy()) for pb in rig.pose.bones}

pickup = bpy.data.actions.new("Pickup")
pickup.use_fake_user = True
pickup.use_frame_range = True
pickup.frame_start, pickup.frame_end = 1, END
ad.action = pickup


def key(pb, frame, loc=True):
    if loc:
        pb.keyframe_insert("location", frame=frame, group=pb.name)
    pb.keyframe_insert("rotation_quaternion", frame=frame, group=pb.name)


def set_neutral():
    for pb in rig.pose.bones:
        pb.location, pb.rotation_quaternion = NEUTRAL[pb.name][0].copy(), NEUTRAL[pb.name][1].copy()
    update()


# every bone starts and ends on the Idle pose (bones not animated in a clip would otherwise
# snap to the bind pose in Unity)
set_neutral()
for pb in rig.pose.bones:
    key(pb, 1)
    key(pb, END)

# ---------------------------------------------------------------------------
# 5. Body: key poses on hips, spine, chest, neck, head, shoulders
# ---------------------------------------------------------------------------
last_q = {}
for frame, spec in sorted(POSES.items()):
    set_neutral()
    hips = rig.pose.bones["hips"]
    hips.matrix = Matrix.Translation(Vector(spec.get("off", (0, 0, 0)))) @ hips.matrix
    update()
    for name, axis, deg in spec.get("rot", []):
        pb = rig.pose.bones[name]
        m = pb.matrix.copy()
        h = m.translation.copy()
        pb.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-h) @ m
        update()
    for name in FK_BONES:
        pb = rig.pose.bones[name]
        q = pb.rotation_quaternion.copy()
        if name in last_q and q.dot(last_q[name]) < 0:
            q.negate()
            pb.rotation_quaternion = q
        last_q[name] = q
        key(pb, frame, loc=(name == "hips"))

# ---------------------------------------------------------------------------
# 6. Parcel path, lid, and the arms (IK onto the parcel, then baked to plain keys)
# ---------------------------------------------------------------------------
chest_rest = rig.data.bones["chest"].matrix_local.copy()
parcel_rest = rig.data.bones["parcel"].matrix_local.copy()
lid_rest = rig.data.bones["bag_lid"].matrix_local.copy()
parcel_rest_rot = parcel_rest.to_3x3().to_4x4()


def chest_delta():
    """Where the chest (and so the bag) has moved to, compared with the rest pose."""
    return rig.pose.bones["chest"].matrix @ chest_rest.inverted()


C1 = Vector((0.0, -0.30, 0.98))       # held in front of the chest
S1 = Vector((-0.27, -0.12, 1.30))     # coming up by the right shoulder
S2 = Vector((-0.30, 0.05, 1.50))      # over the right shoulder, clear of the cap
L_SIDE = Vector((0.32, 0.02, 0.86))   # where the left hand goes after letting go
R_SIDE = Vector((-0.40, 0.10, 1.05))  # the right hand comes down by the side, clear of the bag
above_bag_rest = Vector((in_bag.x, in_bag.y, op_hi.z + sz / 2 + 0.09))   # just above the opening

scene.frame_set(RELEASE)
A = chest_delta() @ above_bag_rest


def catmull(points, u):
    n = len(points) - 1
    i = min(int(u), n - 1)
    t = u - i
    p0, p1, p2, p3 = points[max(i - 1, 0)], points[i], points[i + 1], points[min(i + 2, n)]
    return 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)


def parcel_matrix(f):
    """World (armature) matrix of the parcel at frame f. Needs the pose at f to be evaluated."""
    d = chest_delta()
    d_rot = d.to_quaternion()
    if f >= LANDED:
        return d @ parcel_rest
    if f >= RELEASE:                              # falling into the bag, in the bag's own space
        t = (f - RELEASE) / (LANDED - RELEASE)
        pos = above_bag_rest.lerp(in_bag, t * t)
        return d @ Matrix.Translation(pos) @ parcel_rest_rot
    if f <= GRIP + 2:
        pos, q = PARCEL_GROUND, Quaternion()
    elif f <= LIFT:
        pos, q = PARCEL_GROUND.lerp(C1, smooth((f - GRIP - 2) / (LIFT - GRIP - 2))), Quaternion()
    else:
        s = smooth((f - LIFT) / (RELEASE - LIFT))
        pos = catmull([C1, S1, S2, A], 3 * s)
        q = Quaternion().slerp(d_rot, s)
    return Matrix.Translation(pos) @ q.to_matrix().to_4x4() @ parcel_rest_rot


# lid: closed, opens as the parcel comes over the shoulder, shuts after it lands (with a small bounce)
pivot = Vector(rig.data.bones["bag_lid"].head_local)
near_edge = Vector((pivot.x, lo.y, hi.z))
sign = 1
for s in (1, -1):
    r = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(30 * s), 4, 'X') @ Matrix.Translation(-pivot)
    if (r @ near_edge).z > near_edge.z:
        sign = s
lid_pb = rig.pose.bones["bag_lid"]
for frame, deg in ((1, 0), (LIFT + 3, 0), (OVER - 1, LID_OPEN), (OVER + 2, LID_OPEN - 6), (LANDED, LID_OPEN),
                   (LANDED + 5, 0), (LANDED + 7, 9), (LANDED + 9, 0), (END, 0)):
    world = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(deg * sign), 4, 'X') @ Matrix.Translation(-pivot)
    basis = lid_rest.inverted() @ world @ lid_rest
    lid_pb.location = basis.to_translation()
    lid_pb.rotation_quaternion = basis.to_quaternion()
    key(lid_pb, frame)

# the meshes are not needed while baking bones: switch their deformation off (much faster)
saved = []
for o in rig.children:
    for m in o.modifiers:
        saved.append((m, m.show_viewport))
        m.show_viewport = False

targets, poles, iks = {}, {}, {}
for side in ("L", "R"):
    targets[side] = bpy.data.objects.new("ik_target." + side, None)
    poles[side] = bpy.data.objects.new("ik_pole." + side, None)
    for o in (targets[side], poles[side]):
        scene.collection.objects.link(o)
    c = rig.pose.bones["forearm." + side].constraints.new('IK')
    c.target, c.pole_target, c.chain_count, c.use_tail = targets[side], poles[side], 2, True
    iks[side] = c


def grip(side, m):
    return m @ (parcel_rest.inverted() @ (parcel_rest.translation + Vector(((sx / 2 + GRIP_OUT) * (1 if side == "L" else -1), 0, GRIP_UP))))


def setup_arms(f, pm):
    """Place the IK targets/poles and blend amounts for frame f."""
    ramp_in = smooth((f - 2) / (GRIP - 2))
    for side, let_go, away, back in (("L", LET_GO_L, L_SIDE, 7), ("R", RELEASE, R_SIDE, ARM_DOWN - RELEASE)):
        if f <= let_go:
            targets[side].location = grip(side, pm)
            iks[side].influence = ramp_in
        else:                                   # let go: move the hand away to the side, then hand back to Idle
            t = f - let_go
            targets[side].location = grip(side, held[side]).lerp(away, smooth(t / 5))
            iks[side].influence = 1 - smooth((t - 2) / (back - 2))
    poles["L"].location = (0.6, 0.35, 0.8)
    low, high = Vector((-0.6, 0.35, 0.8)), Vector((-0.75, -0.05, 1.75))
    up = smooth((f - LIFT) / (OVER - LIFT)) - smooth((f - RELEASE) / (ARM_DOWN - RELEASE))
    poles["R"].location = low.lerp(high, up)


# pick the IK pole angle that points each elbow at its pole
held = {}
scene.frame_set(GRIP)
pm_grip = parcel_matrix(GRIP)
setup_arms(GRIP, pm_grip)
for side in ("L", "R"):
    best = None
    for deg in (-90, 90, 0, 180):
        iks[side].pole_angle = math.radians(deg)
        update()
        sh = rig.pose.bones["upper_arm." + side].head
        el = rig.pose.bones["forearm." + side].head
        wr = rig.pose.bones["forearm." + side].tail
        axis = (wr - sh).normalized()
        def off(p):
            v = p - sh
            return (v - axis * v.dot(axis)).normalized()
        score = off(el).dot(off(poles[side].location))
        if best is None or score > best[0]:
            best = (score, deg)
    iks[side].pole_angle = math.radians(best[1])
    print(f"IK {side}: pole angle {best[1]}  (elbow-to-pole alignment {best[0]:.2f})")

arm_mats, parcel_mats = {}, {}
for f in range(1, END + 1):
    scene.frame_set(f)
    pm = parcel_matrix(f)
    if f == LET_GO_L:
        held["L"] = pm.copy()
    if f == RELEASE:
        held["R"] = pm.copy()
    setup_arms(f, pm)
    update()
    arm_mats[f] = {b: rig.pose.bones[b].matrix.copy() for b in ARM_BONES}
    parcel_mats[f] = pm
    if f in (GRIP, LIFT, OVER, RELEASE):
        for side in ("L", "R"):
            miss = (rig.pose.bones["forearm." + side].tail - targets[side].location).length
            sh = rig.pose.bones["upper_arm." + side].head
            print(f"frame {f:2d} {side} hand misses its grip by {miss * 100:.1f} cm (IK amount {iks[side].influence:.2f})"
                  f"  shoulder {tuple(round(c, 2) for c in sh)}  target {tuple(round(c, 2) for c in targets[side].location)}")

for side in ("L", "R"):
    rig.pose.bones["forearm." + side].constraints.remove(iks[side])
    bpy.data.objects.remove(targets[side], do_unlink=True)
    bpy.data.objects.remove(poles[side], do_unlink=True)

worst = 0.0
parcel_pb = rig.pose.bones["parcel"]
for f in range(1, END + 1):
    scene.frame_set(f)
    for group in (ARM_BONES[:2], ARM_BONES[2:]):
        for b in group:
            rig.pose.bones[b].matrix = arm_mats[f][b]
        update()
    parcel_pb.matrix = parcel_mats[f]
    update()
    for b in ARM_BONES:
        pb = rig.pose.bones[b]
        if b in last_q and pb.rotation_quaternion.dot(last_q[b]) < 0:
            pb.rotation_quaternion = -pb.rotation_quaternion
        last_q[b] = pb.rotation_quaternion.copy()
        key(pb, f, loc=False)
        worst = max(worst, (pb.matrix.translation - arm_mats[f][b].translation).length)
    if "parcel" in last_q and parcel_pb.rotation_quaternion.dot(last_q["parcel"]) < 0:
        parcel_pb.rotation_quaternion = -parcel_pb.rotation_quaternion
    last_q["parcel"] = parcel_pb.rotation_quaternion.copy()
    key(parcel_pb, f)
print(f"BAKE arms: worst drift {worst * 1000:.2f} mm")

for m, show in saved:
    m.show_viewport = show

# ---------------------------------------------------------------------------
# 7. Open the file on the Pickup animation and save
# ---------------------------------------------------------------------------
scene.frame_start, scene.frame_end = 1, END
scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
print("ACTIONS", [(a.name, tuple(a.frame_range)) for a in bpy.data.actions])
print("SAVED", OUT)
