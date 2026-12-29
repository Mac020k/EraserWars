# KESHIPIN XR

KESHIPIN XR is a mixed reality tabletop game for XREAL AURA.
This Unity project lives on the `XR` branch of [Mac020k/EraserWars](https://github.com/Mac020k/EraserWars).
The Windows PC game stays on `main`. This branch keeps only the XR game.

You flick virtual erasers across a real desk and knock the CPU eraser off the edge.
Books, pencil cases, and four magic cards change the match.

The parent repository is [Mac020k/XRealAurathon](https://github.com/Mac020k/XRealAurathon).
"KESHIPIN XR" is a working title.

## Requirements

- Unity Editor `6000.6.9f1`.
- Git LFS. `.gitattributes` routes `*.wav` and other binaries through LFS.
- Unity Android Build Support, for device builds.

The Android XR Emulator [does not support Unity apps](https://developer.android.com/develop/xr/jetpack-xr-sdk/run/create-avds/xr-headsets-glasses).
Test in the Unity Editor until AURA hardware is available.

## Setup

1. Install Git LFS and run `git lfs install` once per machine.
2. Clone this repository and check out `XR`.

   ```powershell
   git clone https://github.com/Mac020k/EraserWars.git
   cd EraserWars
   git checkout XR
   git lfs pull
   ```

3. Open the `EraserWars` folder in Unity Hub with `6000.6.9f1`.
4. Play `Assets/KeshipinXr/Scenes/KeshipinXr.unity`.

In the Editor, if hands are not tracked, use the desktop fallback: WASD to move, right mouse to look, left mouse to pinch or place, and hold F to charge a flick.
The fallback is off in Android builds.

Editor Play Mode uses AR Foundation XR Simulation on Standalone.

## Build an Android APK

Android builds use OpenXR with Vulkan, IL2CPP, and ARM64.
Unity rejects Android builds when the project path contains non-ASCII characters.
Keep the project in an ASCII-only path, or map its parent folder to a drive letter with `subst` and open it from there.

1. Choose `Keshipin XR > Configure Android OpenXR`.
2. Choose `Keshipin XR > Build Android APK`. The output is `Builds/KESHIPIN-XR.apk`.

The same steps run in batch mode through `KeshipinXr.Editor.XrProjectSetup.ConfigureAndBuildAndroidApk` with `-buildTarget Android`.

## Folder layout

```text
Assets/
  KeshipinXr/
    Runtime/     Match, board, hands, CPU, glass UI, audio
    Editor/      Package install, OpenXR setup, APK build, play probe
    Scenes/      KeshipinXr.unity and FlickMeter.unity
    Resources/   Models, shaders, fonts, icons, and sounds loaded by name
    Simulation/  XR Simulation environment prefab
  XR/            XR Management, OpenXR, and simulation settings
  Plugins/Android/
  Settings/      URP assets kept for the Android XR pipeline
Packages/
ProjectSettings/
tools/
  export_game_meshes.py
  generate_sfx.py
```

`KeshipinXr.Runtime` and `KeshipinXr.Editor` are the only game assemblies.
PC folders such as `Assets/_Project`, classroom scenes, Fish-Net, and Steam files are not on this branch.

## Gameplay

Pull back from your eraser and release to shoot, or charge a finger flick.
The eraser stays still while you pull, and an arrow shows the direction and how far it would slide.
The arrow stops 4 cm past the board edge, so an arrow that crosses the edge means a free slide would fall off.

`Runtime/Core/ShotPhysics.cs` measures shot power as free-slide distance, up to 50 cm on the desk.
The aim arrow, the match, and the CPU all use it.
Erasers slow down at a constant rate, and a square hit passes on about 86% of the slide the striker has left.
A full-power hit from 20 cm away sends the other eraser about 27 cm.

You shoot first, which tends to pin the CPU near an edge.
To make up for that, the CPU starts near the middle with more room behind it, and you start closer to your corner.

`Runtime/Match/CpuShotPlan.cs` sets the CPU's power range from the gap to you, the room behind you, and whether one shot can knock you off.
The top of the range is the power that reliably knocks you off, or the strongest safe push when that is out of reach.
The CPU draws a random power from the range and aims near your centre with up to 2 degrees of error.
Your shot strength setting does not affect the CPU.

Coral marks your turn and light blue marks the CPU's turn. `Runtime/Core/TurnStyle.cs` holds both colors.

Four cards fan out above the watch on your turn: Ice Field, Bounce Pad, Big Eraser, and Second Wind.
Tap a card to select it. Tap the same card again to clear the selection.
Ice Field and Bounce Pad wait for a point on the desk, then place a patch or a 10 cm rubber circle.
Big Eraser grows your eraser to 1.4 times its length and width. Second Wind rests this turn, then gives two weak shots on the next turn.
One card works per player turn, then all four stay dimmed until your next turn.
Hold a card for about half a second to enlarge it and read what it does.
Marks around the eraser show a grown size, a heavy rest, a weak shot, and remaining shots.
Ice and Bounce Pad stay visible on the desk.

## Visuals and UI

The board models in `Assets/KeshipinXr/Resources/KeshipinXr/Models/` are exported from the geometry in the proposal's concept renders.
Regenerate them with Blender 4.2:

```powershell
blender -b -P tools/export_game_meshes.py -- Assets/KeshipinXr/Resources/KeshipinXr/Models
```

`BoardSurface.shader` draws the models without scene lights, including the cyan hologram obstacles and cracked ice.
The ruler and cup use the same hologram style as the book and pencil case.
The default view keeps the real desk visible and draws obstacles as holograms.
Settings can switch to a wood-textured desk with solid tabletop objects, or to a full VR classroom.
The wooden top is a rounded rectangle slightly larger than the 60 x 40 cm battle area, so the board stays on the desk.
Full VR adds four legs, a tray, and a classroom with a chalkboard, windows, curtains, and nearby desks.
The classroom textures are copies of the PC project's `Tex_DeskGrain`, `Tex_Linoleum`, `Tex_WallPlaster`, `Tex_Cork`, `Tex_Schoolyard`, and `Tex_YardGround`.
`Runtime/Board/ObstacleLook.cs` paints the book cover, denim pencil case, ruler scale, and ceramic cup at runtime, and `BoardSurface.shader` maps each painting by box side.

Menus, settings, the watch, the four cards, and the turn HUD share the widgets in `Runtime/Ui/`.
`UiGlass.shader` draws squircle, capsule, and circle glass surfaces.
Windows appear in front of the head and follow it while the lock in the top-right corner is open.
Press the lock to close it. It turns red, and the window stays in the room.
Each screen highlights at most one primary action.
The house in the top-left corner of the start screen and the settings leaves the app for the OS home screen.
The X to the right of the lock closes settings, how to play, and the board status.

The watch opens its windows when a press ends.
A tap opens settings, a slide of 2 cm to the left opens how to play, and a slide of 2 cm to the right opens the board status.
While you press, the large white icon on the watch face is the window that opens on release. Slide back toward the start to return to settings.
How to play explains the game in four lines. The board status lists whether the board is placed, the obstacle count, each ice patch and bounce pad with its remaining seconds, and, during a match, the turn, the time left, and the active effects.
`Runtime/Core/WatchSlide.cs` holds the slide distances, and `Runtime/Ui/WatchFaceMarks.cs` draws the book and board icons from glass shapes, without SVG files.

Text uses Zen Kaku Gothic New, whose license is in `Resources/KeshipinXr/Fonts/OFL.txt`.
Volume rows step from 0% to 100% by 20%, then return to 0%. Shot power starts at 20%. Text size is a setting.

The icons are original drawings in `Resources/KeshipinXr/Icons/*.svg`.
Unity does not expose SVG text at runtime, so `Runtime/Ui/UiGlyphs.cs` repeats each path and rasterizes it to a texture.
When you change an icon, change both files. `RunVerification` fails if they differ.

Before the match starts, a placed obstacle can be moved, rotated, changed to another type, or deleted.

## Verify in the Editor

`KeshipinXr.Editor.XrPlayProbe.RunGameplay` checks shot distances, hits, the pull, turn colors, the CPU's knock-off rate and planning time, and the win rate of a scripted player over 300 matches.
`KeshipinXr.Editor.XrPlayProbe.RunVerification` plays through the scenes in batch mode and drives input from code.
Both write a report and screenshots to `Logs/keshipin-verify/`, and exit with 0 when every check passes.

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.6.9f1\Editor\Unity.exe' -batchmode -projectPath . -executeMethod KeshipinXr.Editor.XrPlayProbe.RunVerification -logFile Logs\verify.log
```

## Sound effects

Runtime clips live in `Assets/KeshipinXr/Resources/KeshipinXr/`.
Regenerate them with:

```powershell
python tools/generate_sfx.py
```

Menu and match music are original 16-second loops in C major and D major, with soft chords and plucked pentatonic notes.

## PC game

Open `main` to work on the Windows Eraser Wars project.
Do not merge `XR` into `main` unless that merge is requested.
