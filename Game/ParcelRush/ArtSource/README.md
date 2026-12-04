# Courier source assets

The original Blender files are preserved here. `main_character-walk-animation.blend` is the rigged courier with Idle and Walk animations; `main_character_9.blend` is the alternate unanimated version. The game imports `Assets/Resources/Models/Courier/ParcelPanicCourier.fbx`, exported from the rigged file with the blockout proxy body omitted. Unity's editor import script configures the two clips and builds the simple Idle/Walk animator controller on import.

## Backpack and outfits (current game model)

The game model is built in two steps from `main_character-walk-animation.blend`,

In the game, `Assets/Scripts/CourierOutfits.cs` shows either the classic clothes or the `Uniform_` clothes: CLASSIC, ORANGE UNIFORM, or PURPLE UNIFORM (the uniform recoloured with the colours from `main_character_v017_uniform.blend`). Players switch with the OUTFIT button on the main menu or the C key, and the choice is remembered.
