# Courier source assets

The original Blender files are preserved here. `main_character-walk-animation.blend` is the rigged courier with Idle and Walk animations; `main_character_9.blend` is the alternate unanimated version. The game imports `Assets/Resources/Models/Courier/ParcelPanicCourier.fbx`, exported from the rigged file with the blockout proxy body omitted. Unity's editor import script configures the two clips and builds the simple Idle/Walk animator controller on import.

## Backpack and outfits (current game model)

The game model is built in two steps from `main_character-walk-animation.blend`,

### Pickup animation

`main_character-walk-animation_pickup.blend` is `_outfits.blend` plus a parcel pickup, added by `add_pickup_animation.py`:

```
Blender -b Game/ParcelRush/ArtSource/main_character-walk-animation_outfits.blend --python add_pickup_animation.py -- Game/ParcelRush/ArtSource/main_character-walk-animation_pickup.blend
```

- **Pickup** action (frames 1-60, 2.5 s): the courier crouches, lifts a cardboard parcel off the ground with both hands, raises it over the right shoulder and drops it into the backpack. The bag lid opens for it and shuts again. The action starts and ends on the first frame of Idle.
- **Parcel** mesh on a new `parcel` bone. Its rest place is inside the bag, so in Idle and Walk it is hidden in the closed bag.
- **bag_lid** bone: the bag's lid and handle follow it. The bag now has a dark opening under the lid.
- Idle and Walk are unchanged, apart from holding the two new bones in their rest places.

The game FBX is now exported from `_pickup.blend` (same command and settings as before), so it has three clips: Idle and Walk (looping) and Pickup (plays once).

In the game, `ParcelPanicCourierImportSetup.cs` adds a `Pickup` trigger and a Pickup state to the courier's animator controller (from Any State, then back to Idle). In the Presentation scene, `ParcelPanicPresentationRuntime.cs` fires it when the courier walks into the yellow pickup marker: the courier turns to face the marker, stops for about 2.3 s while the clip plays, then can move again. The old box shown on the courier's back is switched off, because the parcel now goes into the bag.

In the game, `Assets/Scripts/CourierOutfits.cs` shows either the classic clothes or the `Uniform_` clothes: CLASSIC, ORANGE UNIFORM, or PURPLE UNIFORM (the uniform recoloured with the colours from `main_character_v017_uniform.blend`). Players switch with the OUTFIT button on the main menu or the C key, and the choice is remembered.
