# Courier files

This folder has the courier's Blender files and the sound script.

## Blender files

| File | What is in it |
|---|---|
| `main_character-walk-animation.blend` | The first courier. It can stand and walk. |
| `main_character_9.blend` | An old courier. It can't move. |
| `main_character-walk-animation_bag.blend` | The courier with the yellow bag. |
| `main_character-walk-animation_outfits.blend` | The bag file with the new clothes. |
| `main_character-walk-animation_pickup.blend` | The clothes file with the pickup move. |
| `main_character-walk-animation_dropoff.blend` | The pickup file with the drop-off move. **The game uses this one.** |

A script makes each file from the one above it. The scripts are in the main project folder.

##  game model 

How I made the game model. I used Blender and Python. Each script adds one thing.

| Step | What I did | Code I used |
|---|---|---|
| 1 | Added the yellow bag | `add_backpack.py` |
| 2 | Added the uniform clothes | `add_uniform_outfits.py` |
| 3 | Made the pickup move: the courier picks up a box and puts it in the bag | `add_pickup_animation.py` |
| 4 | Made the drop-off move: the courier takes the box out of the bag and puts it on the ground | `add_dropoff_animation.py` |
| 5 | Saved the courier as an FBX file for Unity | `export_presentation_courier_fbx.py` |

## What the courier has

- **Bag:** a yellow box bag. The lid opens.
- **Moves:**
  - **Idle** (standing) and **Walk** repeat.
  - **Pickup** (2.5 seconds): the courier picks up a box and puts it in the bag.
  - **Dropoff** (2.5 seconds): the courier takes the box out of the bag and puts it on the ground.
- **Clothes:** CLASSIC, ORANGE UNIFORM and PURPLE UNIFORM. The purple colours come from `main_character_v017_uniform.blend`.

## In the game

- Unity uses `Assets/Resources/Models/Courier/ParcelPanicCourier.fbx`.
- `Assets/Editor/ParcelPanicCourierImportSetup.cs` sets up the moves when Unity loads this file.

- **Outfit shop:** I added coins and a shop. You get 50 coins for each delivery and  You  can buy outfits in the OUTFIT SHOP on the main menu: ORANGE UNIFORM costs 100 coins and PURPLE UNIFORM costs 200. CLASSIC is free. The C key changes between the outfits you have. The game remembers your coins and outfits. (Code: `Assets/Scripts/CourierOutfits.cs` and `Assets/Scripts/ParcelPanicPresentationRuntime.cs`)
- **Pickup:** walk into the yellow marker. The courier stops for 2 seconds and picks up the box.
- **Drop-off:** walk into the purple marker. The courier stops for 2 seconds and puts the box down. The box stays there until the next delivery.

## Sounds

I made the music and the sounds with `make_game_sounds.py`. It makes them from simple sound waves, so they are ours and free to use.

They are in `Assets/Resources/Audio/`:

| File | When you hear it |
|---|---|
| `music_loop.wav` | Music (32 seconds, repeats) |
| `pickup_pop.wav` | You pick up a box |
| `delivery_ding.wav` | You deliver a box |
| `car_horn.wav` | A car hits you |
| `tick.wav`, `tock.wav` | The last 10 seconds |
| `times_up.wav` | Time is over |

`Assets/Scripts/ParcelPanicAudio.cs` plays them.

**Sound settings:** press SETTINGS on the menu or the pause screen. You can change the music and sound volume, or turn all sound off. The M key also turns sound on and off. The game remembers your settings.
