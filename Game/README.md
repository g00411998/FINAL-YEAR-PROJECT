# Unity game

Create the Parcel Rush Unity project in this folder.

In Unity, use **Visible Meta Files** and **Force Text** for version-control-friendly files.

## Presentation build

Open `ParcelRush/Assets/Scenes/ParcelPanic_Presentation.unity` and press Play. It is the first scene in the build list and adds the title/how-to screens, timed delivery loop, combo scoring, moving traffic, boost pads, traffic pause, results screen, local best score, cloud layer and circular route map.

The courier source blends are kept in `ParcelRush/ArtSource/`. Unity imports the walk-animated FBX from `ParcelRush/Assets/Resources/Models/Courier/` and creates its Idle/Walk controller through the editor importer.

The presentation scene is offline and self-contained; live Dispatcher networking is not represented as working functionality.
