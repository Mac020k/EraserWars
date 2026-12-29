# KESHIPIN XR

KESHIPIN XR is a mixed reality tabletop game for XREAL AURA.
This Unity project lives on the `XR` branch of [Mac020k/EraserWars](https://github.com/Mac020k/EraserWars).
The Windows PC game stays on `main`. This branch keeps only the XR game.

You flick virtual erasers across a real desk and knock the CPU eraser off the edge.
Books, pencil cases, and an ice card change the desk during the match.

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

If hands are not tracked, use the desktop fallback: WASD to move, right mouse to look, left mouse to pinch or place, and hold F to charge a flick.

Editor Play Mode uses AR Foundation XR Simulation on Standalone.
Android device builds are planned to use OpenXR.

## Folder layout

```text
Assets/
  KeshipinXr/
    Runtime/     Match, board, hands, CPU, watch UI, audio
    Editor/      Package install, OpenXR setup, play probe
    Scenes/      KeshipinXr.unity and FlickMeter.unity
    Resources/   Runtime sound effects loaded by name
    Simulation/  XR Simulation environment prefab
  XR/            XR Management, OpenXR, and simulation settings
  Plugins/Android/
  Settings/      URP assets kept for the Android XR pipeline
Packages/
ProjectSettings/
tools/
  generate_sfx.py
```

`KeshipinXr.Runtime` and `KeshipinXr.Editor` are the only game assemblies.
PC folders such as `Assets/_Project`, classroom scenes, Fish-Net, and Steam files are not on this branch.

## Sound effects

Runtime clips live in `Assets/KeshipinXr/Resources/KeshipinXr/`.
Regenerate them with:

```powershell
python tools/generate_sfx.py
```

## PC game

Open `main` to work on the Windows Eraser Wars project.
Do not merge `XR` into `main` unless that merge is requested.
