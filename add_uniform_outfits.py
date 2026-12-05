"""Adds the uniform clothes to the courier, so the game can switch outfits.

Run:
  Blender -b Game/ParcelRush/ArtSource/main_character-walk-animation_bag.blend --python add_uniform_outfits.py -- Art/MainCharacter/main_character_v018_orange.blend <new file.blend>

Each uniform part is named "Uniform_..." and sits exactly on the classic part it replaces.
The uniform is hidden, so the file opens with the classic clothes.
"""
import bpy
import re
import sys

ARGS = sys.argv[sys.argv.index("--") + 1:]
UNIFORM_FILE, OUT = ARGS[0], ARGS[1]

# The uniform clothes from v018. The other parts (head, hair, hands, eyes, socks, t-shirt)
# are the same in every outfit, so they are not copied.
UNIFORM_PARTS = [
    "Cap", "Cap_Brim", "Cap_Strap",
    "Jacket", "Jacket_Bands", "Jacket_Collar", "Jacket_Details",
    "Jacket_Stripe_Forearm.L", "Jacket_Stripe_Forearm.R",
    "Jacket_Stripe_UpperArm.L", "Jacket_Stripe_UpperArm.R",
    "Trousers", "Trousers_Bands", "Trousers_Details", "Pants_Stripe.L", "Pants_Stripe.R",
    "Shoe_Details", "Shoe_Soles", "Shoe_Uppers", "Boot_Shaft.L", "Boot_Shaft.R",
]
PREFIX = "Uniform_"

rig = bpy.data.objects["CourierRig"]

# Start clean: remove uniform parts from an earlier run
for o in [o for o in bpy.data.objects if o.name.startswith(PREFIX)]:
    bpy.data.objects.remove(o, do_unlink=True)

before_objects = set(bpy.data.objects)
before_actions = set(bpy.data.actions)
before_armatures = set(bpy.data.armatures)
before_materials = set(bpy.data.materials)

with bpy.data.libraries.load(UNIFORM_FILE, link=False) as (src, dst):
    missing = [n for n in UNIFORM_PARTS if n not in src.objects]
    if missing:
        raise SystemExit(f"Not found in {UNIFORM_FILE}: {missing}")
    dst.objects = list(UNIFORM_PARTS)

parts = [o for o in dst.objects]

# a collection for the uniform, next to "Clothes"
collection = bpy.data.collections.get("Uniform") or bpy.data.collections.new("Uniform")
if collection.name not in bpy.context.scene.collection.children:
    bpy.context.scene.collection.children.link(collection)

for o in parts:
    original = re.sub(r"\.\d{3}$", "", o.name) if o.name not in UNIFORM_PARTS else o.name
    o.name = PREFIX + original
    o.data.name = PREFIX + original
    collection.objects.link(o)
    inverse = o.matrix_parent_inverse.copy()
    o.parent = rig
    o.matrix_parent_inverse = inverse
    for m in o.modifiers:
        if m.type == 'ARMATURE':
            m.object = rig

# some materials came in twice (Buckle.001, Zip.001 ...): use this file's own copy
def colour(m):
    if m and m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                return tuple(round(c, 4) for c in n.inputs["Base Color"].default_value[:4])
    return None

for o in parts:
    for slot in o.material_slots:
        m = slot.material
        base = re.sub(r"\.\d{3}$", "", m.name) if m else None
        if m and base != m.name and base in bpy.data.materials and colour(bpy.data.materials[base]) == colour(m):
            slot.material = bpy.data.materials[base]

# remove the extra things that came with the copy (v018's skeleton, its animations, unused materials)
for o in set(bpy.data.objects) - before_objects - set(parts):
    bpy.data.objects.remove(o, do_unlink=True)
for a in set(bpy.data.actions) - before_actions:
    bpy.data.actions.remove(a)
for arm in set(bpy.data.armatures) - before_armatures:
    if arm.users == 0:
        bpy.data.armatures.remove(arm)
for m in set(bpy.data.materials) - before_materials:
    if m.users == 0:
        bpy.data.materials.remove(m)

# check: each uniform part sits exactly where the classic part is
for o in parts:
    classic = bpy.data.objects.get(o.name[len(PREFIX):])
    if classic is None:
        print(f"UNIFORM {o.name:32} new part ({len(o.data.vertices)} verts)")
        continue
    same_count = len(classic.data.vertices) == len(o.data.vertices)
    gap = max(((classic.matrix_world @ a.co) - (o.matrix_world @ b.co)).length
              for a, b in zip(classic.data.vertices, o.data.vertices)) if same_count else None
    print(f"UNIFORM {o.name:32} matches classic {classic.name}: "
          f"{'yes' if same_count and gap < 1e-5 else 'NO'} (max gap {gap})")

for o in parts:
    o.hide_set(True)

print("ACTIONS", sorted(a.name for a in bpy.data.actions))
print("RIGS", sorted(o.name for o in bpy.data.objects if o.type == 'ARMATURE'))
print("MATERIALS added", sorted(m.name for m in set(bpy.data.materials) - before_materials))

bpy.context.scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
print("SAVED", OUT)
