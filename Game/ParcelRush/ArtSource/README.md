# Courier files

This folder has the Blender files for the courier  and the script that makes the game sounds.

## Blender files

| File | What is in it |
|---|---|
| `main_character-walk-animation.blend` | The first courier: skeleton, Idle and Walk animations. |
| `main_character_9.blend` | An older courier with no animations. |
| `main_character-walk-animation_bag.blend` | The first courier + the yellow backpack. |
| `main_character-walk-animation_outfits.blend` | The bag file + the uniform clothes. |
| `main_character-walk-animation_pickup.blend` | The outfits file + the pickup animation. **The game uses this one.** |

Each file is made from the one above it by a script. The scripts are in the main project folder.

##  game model 

Open Terminal in the main project folder. `Blender` below means `/Applications/Blender.app/Contents/MacOS/Blender`.

1. Add the backpack:
   ```
   Blender -b Art/MainCharacter/main_character_v011_walk.blend --python add_backpack.py -- Game/ParcelRush/ArtSource/main_character-walk-animation_bag.blend
   ```
2. Add the uniform clothes:
   ```
   Blender -b Game/ParcelRush/ArtSource/main_character-walk-animation_bag.blend --python add_uniform_outfits.py -- Art/MainCharacter/main_character_v018_orange.blend Game/ParcelRush/ArtSource/main_character-walk-animation_outfits.blend
   ```
3. Add the pickup animation:
   ```
   Blender -b Game/ParcelRush/ArtSource/main_character-walk-animation_outfits.blend --python add_pickup_animation.py -- Game/ParcelRush/ArtSource/main_character-walk-animation_pickup.blend
   ```
4. Export the model for Unity:
   ```
   Blender -b Game/ParcelRush/ArtSource/main_character-walk-animation_pickup.blend --python export_presentation_courier_fbx.py -- Game/ParcelRush/Assets/Resources/Models/Courier/ParcelPanicCourier.fbx
   ```

## What the courier has

- **Backpack:** a yellow box bag with straps. Its lid can open.
- **Animations:**
  - **Idle** and **Walk** play again and again.
  - **Pickup** plays once (2.5 seconds). The courier picks up a box from the ground and puts it in the backpack.
- **Outfits:** CLASSIC, ORANGE UNIFORM and PURPLE UNIFORM. The purple one uses the colours from `main_character_v017_uniform.blend`.

## In the game

- Unity uses `Assets/Resources/Models/Courier/ParcelPanicCourier.fbx`.
- When Unity loads this file, `Assets/Editor/ParcelPanicCourierImportSetup.cs` sets up the animations for you.
- **Change outfit:** the OUTFIT button on the main menu, or the C key. The game remembers your choice. (Code: `Assets/Scripts/CourierOutfits.cs`)
- **Pickup:** walk into the yellow marker. The courier stops for about 2 seconds to pick up the box.

## Sounds

`make_game_sounds.py` makes all the music and sound effects. They are made from simple sound waves, so they are ours and free to use.

To make them again:
```
python3 Game/ParcelRush/ArtSource/make_game_sounds.py
```

The files go into `Assets/Resources/Audio/`:

| File | When it plays |
|---|---|
| `music_loop.wav` | Background music (32 seconds, repeats) |
| `pickup_pop.wav` | You pick up a parcel |
| `delivery_ding.wav` | You deliver a parcel |
| `car_horn.wav` | A car hits you |
| `tick.wav`, `tock.wav` | The last 10 seconds of the timer |
| `times_up.wav` | Time runs out |

`Assets/Scripts/ParcelPanicAudio.cs` plays them.

**Sound settings:** press the SETTINGS button on the main menu or the pause screen. You can change the music volume and the effects volume, or turn all sound off. The M key also turns sound on and off. The game remembers your settings.
