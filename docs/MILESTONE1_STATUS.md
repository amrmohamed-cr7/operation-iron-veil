# Milestone 1 - status

## What exists

An installable Android APK built by CI from this repository:

- package `com.amr.ironveil`, activity `com.unity3d.player.UnityPlayerGameActivity`
- `armeabi-v7a`, Mono scripting backend, minSdk 23, landscape|portrait
- signed with the Unity debug keystore (`META-INF/CERT.SF`, `CERT.RSA`)
- produced by branch `hyp-tex`, run 52766534074, 26,793,635 bytes

The scene is generated from code (`SceneBuilder`): ground, walls, a platform with
steps, crates, a doorway, lighting, a first-person player with CharacterController,
camera rig, HUD with a virtual joystick and four touch buttons.

## What is NOT verified

- No run on a real Android device: launching, camera, touch input and frame rate are untested.
- Materials are flat grey: the CC0 art is pinned in `assets/manifest.json` and downloaded by
  `tools/fetch_assets.sh`, but the build runs with `IRONVEIL_SKIP_ART=1` (see below).
- Built-in render pipeline, not URP.
- ARMv7 only: a 64-bit-only device will refuse the install.

## Why the pipeline is built-in and art-free

The Unity editor on this runner could not import the project's assets reliably:

- working during the import queue made every import fail with
  `Import Error Code:(4) Build asset version error`, and left the input actions asset unusable
- `BuildPlayer` then failed with `Must set an output directory through
  SetCompileScriptsOutputDirectory` and crashed on a `BuildProfileContext` it could not load

What fixed the build (`hyp-tex`):

1. `EditorReadiness` waits for the editor to be idle, forces a synchronous refresh, verifies a
   probe asset, and only then hands the work to `delayCall`.
2. Nothing re-imports assets from inside the build (`AssetDatabase.ImportAsset` removed from the
   material path); input bindings are compiled in as JSON and built at runtime.
3. The build step starts the editor in the background, prints a progress line every minute, and
   always prints the log tail, so a long build no longer loses its evidence.
4. The build starts from a cold `Library` with no stale build profile.

## Next steps

- Re-enable the art (`IRONVEIL_SKIP_ART=0`) once the importer completes on this runner, or build
  on a machine where it does.
- ARM64/IL2CPP build for 64-bit-only devices.
- Real device test of movement, look, jump and touch controls.
