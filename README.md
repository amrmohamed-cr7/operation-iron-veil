# OPERATION: IRON VEIL — Milestone 1 (Unity 6 foundation)

First-person foundation for an offline Android FPS: Unity 6 + URP project, a real
CharacterController player, a responsive first-person camera, keyboard/mouse development input,
a multi-touch Android HUD, and a collision test environment built from CC0 art.

This repository is the milestone 1 deliverable. Weapons, enemies, mission logic and campaign
content are **not** part of this milestone and are not faked here.

## Project facts

| Item | Value |
| --- | --- |
| Unity editor | 6000.0.64f1 (revision 5360b7cd7953) |
| Render pipeline | Universal RP 17.0.4 (HDR off, MSAA 2x, render scale 1, shadow distance 32 m) |
| Input | Input System 1.20.2, Active Input Handling = Input System package only |
| Package id | `com.amr.ironveil` |
| Orientation | Landscape left/right only |
| Min SDK / target | 23 / automatic (highest installed) |
| Scripting backend | Mono, ARM64 |
| Graphics API | OpenGL ES 3 |
| Colour space | Linear |
| Test scene | `Assets/_Project/Scenes/PF_TestEnvironment.unity` |

## Layout

```
Assets/_Project/
  Scripts/Core/     game state, settings model + storage, spawn, fall reset, self check
  Scripts/Input/    PlayerInputReader: the single input authority
  Scripts/Player/   PlayerMotor (CharacterController), PlayerLook, PlayerCameraRig, footsteps
  Scripts/UI/       virtual joystick, touch look area, touch buttons, safe area, HUD, debug overlay
  Editor/           project setup, URP setup, input actions generation, art pipeline,
                    scene builder, integrity check, build entry point, play mode self test
  Scenes/           generated test environment
  Prefabs/          generated Player prefab
  Settings/         generated input actions asset and URP assets
  Art/              CC0 art downloaded by tools/fetch_assets.sh (not committed)
```

The scene, prefab, materials, input actions asset and URP assets are **generated from code** by
`IronVeil.EditorTools.SceneBuilder` because this project is built without a GUI editor. The output
is a normal Unity project: open it in the editor and everything is a real, inspectable asset.

## Controls

Development (keyboard/mouse):

| Action | Binding |
| --- | --- |
| Move | WASD |
| Look | Mouse |
| Sprint (hold) | Left Shift |
| Crouch (hold) | Left Ctrl or C |
| Jump | Space |
| Interact / Reload / Switch weapon | E / R / Q |
| Pause | Escape |
| Debug overlay | F3 |

Android (touch): left joystick for movement, drag anywhere on the right side to look, buttons for
JUMP, SPRINT (hold), CROUCH (hold) and pause.

## Build

Local build with a Unity 6000.0.64f1 installation that has Android Build Support:

```
Unity -batchmode -nographics -quit -buildTarget Android -projectPath . \
      -executeMethod IronVeil.EditorTools.ProjectSetup.Configure -logFile -
Unity -batchmode -nographics -quit -buildTarget Android -projectPath . \
      -executeMethod IronVeil.EditorTools.BuildScript.Build -logFile -
```

`ProjectSetup.Configure` must run in its own editor process because the Active Input Handling change
requires a domain reload. `BuildScript.Build` then regenerates the scene, runs the integrity check,
and builds `build/iron-veil.apk`.

CI: `.github/workflows/build-android.yml` runs the same two steps on GitHub Actions, using the
official Unity CLI, a Unity Personal licence activated on the runner, and the pinned CC0 art
download. The APK and build logs are uploaded as artifacts.

## Art

All third-party art is CC0 and pinned by URL in `assets/manifest.json`; `CREDITS.md` is generated
from the same file. Textures are imported at 2K with ASTC compression for Android, models keep
their full detail, and performance is controlled by quality levels (shadow distance, LOD bias,
anisotropic filtering) rather than by shrinking the art.

## Status

See `docs/IMPLEMENTATION_STATUS.md` for what is implemented, what is partial and what is
**NOT TESTED**. Nothing in this project is claimed to work on a physical device until it has been
run on one.
