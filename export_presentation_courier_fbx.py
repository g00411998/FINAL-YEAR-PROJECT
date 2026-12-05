"""Exports the courier for the game (the ParcelPanic_Presentation scene).

Run:
  Blender -b Game/ParcelRush/ArtSource/main_character-walk-animation_pickup.blend --python export_presentation_courier_fbx.py -- Game/ParcelRush/Assets/Resources/Models/Courier/ParcelPanicCourier.fbx

It exports the skeleton and all its parts, except "Body" (a grey test body the game does not use).
"""
import bpy
import os
import sys

OUT = sys.argv[sys.argv.index("--") + 1]
os.makedirs(os.path.dirname(os.path.abspath(OUT)), exist_ok=True)

rig = bpy.data.objects["CourierRig"]
meshes = [o for o in rig.children if o.type == 'MESH' and o.name != "Body"]

for o in bpy.context.view_layer.objects:
    o.select_set(False)
for o in [rig] + meshes:
    o.hide_set(False)
    o.select_set(True)
bpy.context.view_layer.objects.active = rig

bpy.ops.export_scene.fbx(
    filepath=OUT,
    use_selection=True,
    object_types={'ARMATURE', 'MESH'},
    use_mesh_modifiers=True,
    apply_scale_options='FBX_SCALE_ALL',
    add_leaf_bones=False,
    bake_anim=True,
    bake_anim_simplify_factor=0.0,
)
print(f"EXPORTED {OUT}  meshes={len(meshes)} ({', '.join(sorted(o.name for o in meshes))})  "
      f"size={os.path.getsize(OUT) / 1e6:.1f} MB")
