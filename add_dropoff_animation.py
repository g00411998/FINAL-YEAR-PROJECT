"""Add drop-off animation."""
import bpy
import math
import sys
from mathutils import Vector, Matrix, Quaternion

OUT = sys.argv[sys.argv.index("--") + 1]

# ---------------------------------------------------------------------------
# STYLE - sizes in metres (the same as in add_pickup_animation.py)
# ---------------------------------------------------------------------------
PARCEL_SIZE = Vector((0.19, 0.13, 0.15))      # left-right, front-back, height
PARCEL_GROUND = Vector((0.0, -0.34, 0.075))   # middle of the box when it is on the ground
CAVITY_DEPTH = 0.25       # how deep the inside of the bag is
LID_OPEN = 115            # how far the lid opens, in degrees
GRIP_OUT = 0.03           # space between the wrist and the side of the box
GRIP_UP = 0.10            # wrist height above the middle of the box
DIP = 0.06                # how far the right hand goes down into the open bag

# ---------------------------------------------------------------------------
# TIMING - frames at 24 fps
# ---------------------------------------------------------------------------
END = 60
LID_UP = 10        # lid fully open
REACH = 11         # right hand above the open bag
GRAB = 14          # right hand down in the bag, holding the box
OUT_OF_BAG = 18    # box out of the bag, just above it
OVER = 23          # box over the right shoulder
GRAB_L = 30        # left hand on the box too
FRONT = 33         # box held in front of the chest
DOWN = 45          # box on the ground
LET_GO = 47        # hands let go (the game puts its own box on the ground here)
SHRINK = 48        # the courier's box is now tiny ...
BACK_IN = 50       # ... and back inside the bag
GROW = 51          # normal size again, hidden in the closed bag

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
# Body poses at key frames: how far the hips move, then how much each bone turns (degrees).
# +X bends forward. -Z turns the right shoulder back. Head -Z looks over the right shoulder.
CROUCH = dict(off=(0, 0.08, -0.45), rot=[("hips", X, 38), ("spine", X, 26), ("chest", X, 20),
                                          ("neck", X, -16), ("head", X, -10)])
TWIST = dict(off=(0, 0.0, -0.02), rot=[("hips", Z, -5), ("spine", Z, -8), ("chest", Z, -12), ("chest", X, -6),
                                        ("shoulder.R", Y, 14), ("head", Z, -28)])
POSES = {
    1: dict(),
    REACH: TWIST,
    OVER: TWIST,
    FRONT: dict(off=(0, 0.03, -0.04), rot=[("hips", X, 5), ("spine", X, 3), ("neck", X, -2), ("head", X, 6)]),
    DOWN - 1: dict(off=(0, 0.09, -0.46), rot=CROUCH["rot"]),
    LET_GO + 1: CROUCH,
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


# ---------------------------------------------------------------------------
# 1. Find the bag opening and the lid (made by add_pickup_animation.py)
# ---------------------------------------------------------------------------
in_bag = rig.data.bones["parcel"].head_local.copy()          # middle of the box inside the bag
sx, sy, sz = PARCEL_SIZE
opening_z = in_bag.z - sz / 2 - 0.004 + CAVITY_DEPTH          # height of the top of the bag

rig.data.pose_position = 'REST'
update()
to_arm = rig.matrix_world.inverted() @ bag.matrix_world
lid_i = bag.vertex_groups["bag_lid"].index
lid_pts = [to_arm @ v.co for v in bag.data.vertices if any(g.group == lid_i and g.weight > 0.5 for g in v.groups)]
lo = Vector([min(p[i] for p in lid_pts) for i in range(3)])
hi = Vector([max(p[i] for p in lid_pts) for i in range(3)])
rig.data.pose_position = 'POSE'
print(f"BAG box in bag {tuple(round(c, 3) for c in in_bag)}  opening z {opening_z:.3f}  lid {lo} .. {hi}")

# ---------------------------------------------------------------------------
# 2. Start pose = first frame of Idle. Every bone starts and ends in this pose.
# ---------------------------------------------------------------------------
ad = rig.animation_data


def use_action(act):
    ad.action = act
    if ad.action_slot is None:
        ad.action_slot = act.slots[0]


use_action(bpy.data.actions["Idle"])
scene.frame_set(1)
NEUTRAL = {pb.name: (pb.location.copy(), pb.rotation_quaternion.copy()) for pb in rig.pose.bones}

old = bpy.data.actions.get("Dropoff")
if old:
    bpy.data.actions.remove(old)
dropoff = bpy.data.actions.new("Dropoff")
dropoff.use_fake_user = True
dropoff.use_frame_range = True
dropoff.frame_start, dropoff.frame_end = 1, END
ad.action = dropoff


def key(pb, frame, loc=True):
    if loc:
        pb.keyframe_insert("location", frame=frame, group=pb.name)
    pb.keyframe_insert("rotation_quaternion", frame=frame, group=pb.name)


def set_neutral():
    for pb in rig.pose.bones:
        pb.location, pb.rotation_quaternion = NEUTRAL[pb.name][0].copy(), NEUTRAL[pb.name][1].copy()
    update()


# (if a bone has no keys in an animation, Unity snaps it back to the default pose)
set_neutral()
for pb in rig.pose.bones:
    key(pb, 1)
    key(pb, END)

# ---------------------------------------------------------------------------
# 3. Body: poses for the hips, spine, chest, neck, head and shoulders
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
# 4. The box's path, the lid, and the arms (hands pulled to the box, then saved as normal keys)
# ---------------------------------------------------------------------------
chest_rest = rig.data.bones["chest"].matrix_local.copy()
parcel_rest = rig.data.bones["parcel"].matrix_local.copy()
lid_rest = rig.data.bones["bag_lid"].matrix_local.copy()
parcel_rest_rot = parcel_rest.to_3x3().to_4x4()


def chest_delta():
    """How far the chest (and so the bag) has moved from the standing pose."""
    return rig.pose.bones["chest"].matrix @ chest_rest.inverted()


C1 = Vector((0.0, -0.30, 0.98))       # held in front of the chest
S1 = Vector((-0.27, -0.12, 1.30))     # coming down by the right shoulder
S2 = Vector((-0.30, 0.05, 1.50))      # over the right shoulder, not touching the cap
R_SIDE = Vector((-0.40, 0.10, 1.05))  # where the right hand starts from, by the side
L_SIDE = Vector((0.32, 0.02, 0.86))   # where the left hand comes from
above_bag_rest = Vector((in_bag.x, in_bag.y, opening_z + sz / 2 + 0.09))   # just above the hole
grab_rest = above_bag_rest - Vector((0, 0, DIP))                          # the hand goes this far in

scene.frame_set(OUT_OF_BAG)
A = chest_delta() @ above_bag_rest


def catmull(points, u):
    n = len(points) - 1
    i = min(int(u), n - 1)
    t = u - i
    p0, p1, p2, p3 = points[max(i - 1, 0)], points[i], points[i + 1], points[min(i + 2, n)]
    return 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)


def parcel_matrix(f):
    """Where the box is (place and turn) at frame f. Set the pose for frame f first."""
    d = chest_delta()
    if f <= GRAB:                                 # still in the bag (moves with the bag)
        return d @ parcel_rest
    if f <= OUT_OF_BAG:                           # pulled up out of the bag
        t = (f - GRAB) / (OUT_OF_BAG - GRAB)
        pos = in_bag.lerp(above_bag_rest, 1 - (1 - t) ** 2)
        return d @ Matrix.Translation(pos) @ parcel_rest_rot
    if f <= FRONT:                                # over the shoulder to the front
        s = smooth((f - OUT_OF_BAG) / (FRONT - OUT_OF_BAG))
        pos = catmull([A, S2, S1, C1], 3 * s)
        q = Quaternion().slerp(d.to_quaternion(), 1 - s)
    elif f <= DOWN:                               # down to the ground
        pos, q = C1.lerp(PARCEL_GROUND, smooth((f - FRONT) / (DOWN - FRONT))), Quaternion()
    else:                                         # on the ground
        pos, q = PARCEL_GROUND, Quaternion()
    return Matrix.Translation(pos) @ q.to_matrix().to_4x4() @ parcel_rest_rot


# lid: opens before the hand comes, closes after the box is out (with a small bounce)
pivot = Vector(rig.data.bones["bag_lid"].head_local)
near_edge = Vector((pivot.x, lo.y, hi.z))
sign = 1
for s in (1, -1):
    r = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(30 * s), 4, 'X') @ Matrix.Translation(-pivot)
    if (r @ near_edge).z > near_edge.z:
        sign = s
lid_pb = rig.pose.bones["bag_lid"]
for frame, deg in ((1, 0), (3, 0), (LID_UP, LID_OPEN), (OUT_OF_BAG, LID_OPEN), (OUT_OF_BAG + 6, 0),
                   (OUT_OF_BAG + 8, 9), (OUT_OF_BAG + 10, 0), (END, 0)):
    world = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(deg * sign), 4, 'X') @ Matrix.Translation(-pivot)
    basis = lid_rest.inverted() @ world @ lid_rest
    lid_pb.location = basis.to_translation()
    lid_pb.rotation_quaternion = basis.to_quaternion()
    key(lid_pb, frame)

# the body shape is not needed while saving the bone keys: turn it off (much faster)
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
    """Sets where the hands and elbows go at frame f, and how strongly."""
    d = chest_delta()
    # right hand: up to the bag, down into it, then holds the box
    if f < REACH:
        targets["R"].location = R_SIDE.lerp(grip("R", d @ Matrix.Translation(above_bag_rest) @ parcel_rest_rot),
                                            smooth((f - 3) / (REACH - 3)))
    elif f < GRAB:
        t = smooth((f - REACH) / (GRAB - REACH))
        targets["R"].location = grip("R", d @ Matrix.Translation(above_bag_rest.lerp(grab_rest, t)) @ parcel_rest_rot)
    else:
        box = pm
        if f <= OUT_OF_BAG:                     # the hand holds the top of the box while it comes out
            box_z = (chest_delta().inverted() @ pm).translation.z
            if box_z < grab_rest.z:
                box = d @ Matrix.Translation(grab_rest) @ parcel_rest_rot
        targets["R"].location = grip("R", box)
    if f < LET_GO:
        iks["R"].influence = smooth((f - 2) / 6)
    else:
        iks["R"].influence = 1 - smooth((f - LET_GO) / (END - 2 - LET_GO))
    # left hand: comes to the box when it is in front of the chest
    if f < LET_GO:
        targets["L"].location = L_SIDE.lerp(grip("L", pm), smooth((f - (GRAB_L - 5)) / 5))
        iks["L"].influence = smooth((f - (GRAB_L - 7)) / 5)
    else:
        targets["L"].location = grip("L", pm)
        iks["L"].influence = 1 - smooth((f - LET_GO) / (END - 2 - LET_GO))
    # elbows: the right elbow goes up high while the hand is at the bag
    poles["L"].location = (0.6, 0.35, 0.8)
    low, high = Vector((-0.6, 0.35, 0.8)), Vector((-0.75, -0.05, 1.75))
    up = smooth((f - 2) / (REACH - 2)) - smooth((f - OVER) / (FRONT - OVER))
    poles["R"].location = low.lerp(high, up)


# turn each arm so the elbow points the right way (checked with the hands on the box on the ground)
scene.frame_set(DOWN)
setup_arms(DOWN, parcel_matrix(DOWN))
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
    setup_arms(f, pm)
    update()
    arm_mats[f] = {b: rig.pose.bones[b].matrix.copy() for b in ARM_BONES}
    parcel_mats[f] = pm
    if f in (GRAB, OUT_OF_BAG, OVER, FRONT, DOWN):
        for side in ("L", "R"):
            miss = (rig.pose.bones["forearm." + side].tail - targets[side].location).length
            print(f"frame {f:2d} {side} hand misses its grip by {miss * 100:.1f} cm (IK amount {iks[side].influence:.2f})")

for side in ("L", "R"):
    rig.pose.bones["forearm." + side].constraints.remove(iks[side])
    bpy.data.objects.remove(targets[side], do_unlink=True)
    bpy.data.objects.remove(poles[side], do_unlink=True)

# the box after the hands let go: it gets tiny on the ground, goes back into the bag, then gets big again
TINY = 0.001
for f in range(SHRINK, END + 1):
    scene.frame_set(f)
    parcel_mats[f] = chest_delta() @ parcel_rest if f >= BACK_IN else parcel_mats[LET_GO]

worst = 0.0
parcel_pb = rig.pose.bones["parcel"]
for f in range(1, END + 1):
    scene.frame_set(f)
    for group in (ARM_BONES[:2], ARM_BONES[2:]):
        for b in group:
            rig.pose.bones[b].matrix = arm_mats[f][b]
        update()
    parcel_pb.scale = (1, 1, 1)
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
    size = TINY if SHRINK <= f < GROW else 1.0
    parcel_pb.scale = (size, size, size)
    parcel_pb.keyframe_insert("scale", frame=f, group="parcel")
print(f"BAKE arms: worst drift {worst * 1000:.2f} mm")

# the jump in size and place must not be smoothed out between frames
if hasattr(dropoff, "layers") and dropoff.layers:       # Blender 4.4 and newer
    fcurves = dropoff.layers[0].strips[0].channelbag(dropoff.slots[0]).fcurves
else:
    fcurves = dropoff.fcurves
for fc in fcurves:
    if 'pose.bones["parcel"]' in fc.data_path:
        for kp in fc.keyframe_points:
            if LET_GO <= kp.co.x <= GROW:
                kp.interpolation = 'CONSTANT'

for m, show in saved:
    m.show_viewport = show

# ---------------------------------------------------------------------------
# 5. Make the file open on the Dropoff animation, and save
# ---------------------------------------------------------------------------
scene.frame_start, scene.frame_end = 1, END
scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
print("ACTIONS", [(a.name, tuple(a.frame_range)) for a in bpy.data.actions])
print("SAVED", OUT)
