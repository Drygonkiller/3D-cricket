Real Ground Cricket 3D — offline 3D cricket game (in development)

## Milestone 1

Metro XI chases Coastal XI in one five-over batting innings. Call the toss, review the opposition's score, then swipe to play. Nets repeats deliveries indefinitely for practice. The intended release platform is Android in landscape orientation.

| Swipe | Stroke |
| --- | --- |
| Straight down | Defence |
| Slight diagonal | Straight drive |
| Medium left diagonal | Cover drive |
| Wide left diagonal | Cut |
| Medium right diagonal | On-drive |
| Wide right diagonal | Pull |
| Near-horizontal | Glance |
| Above the horizontal | Loft the selected stroke |

A faster swipe produces more power. Release the swipe as the ball reaches the contact plane. In the timing meter, green is perfect and amber is good. Waiting through the window leaves the ball.

## Build from a fresh clone

1. Install Unity **6000.3.10f1 LTS** with **Android Build Support**, including its SDK, NDK and OpenJDK modules. Activate the editor in Unity Hub. Install Blender 4.5 LTS or a compatible release with the FBX exporter.
2. From the repository root, set `$blender` to the Blender executable and generate the stadium. The command creates the `.blend`, FBX, PNG atlases and ground triangle report. If `Assets/Ground/RealGround.fbx` and its textures are already present, skip regeneration.

   ```powershell
   & $blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/build_ground.py
   ```

3. For the Mixamo bases, sign in with your Adobe account and download **Idle**, an in-place **Running** clip, and a **Celebration** clip. Choose **FBX for Unity** and **With Skin** so Unity can create the source humanoid avatar for each clip. Put them in `Assets/MixamoLocal/` as `Idle.fbx`, `Run.fbx`, and `Celebrate.fbx`. The rig uses authored procedural motion until all three clips are available. Keep downloaded originals local.
4. Open the project in Unity. In **Cricket → Generate Stadium and Bake Lighting**, generate the Unity scene and bake its day lightmap. For an APK, select **Cricket → Build Android APK**, which also performs the scene generation and bake. Use the Android build profile. The debug-signed ARM64 APK is written to `Builds/RealGroundCricket3D.apk`.

   From PowerShell, set `$unity` to the Unity editor executable. Starting from the repository root, the batch build command is:

   ```powershell
   & $unity -batchmode -quit -buildTarget Android -projectPath $PWD.Path `
     -executeMethod RealGroundCricket.Editor.AndroidBuild.Build -logFile android-build.log
   ```

   Add `-profileDevice` for `Builds/RealGroundCricket3D-profile.apk`, which enables on-device rendering counters. The build log includes `RGC_GEOMETRY` and `RGC_APK` records.

## EditMode tests and delivery reproduction

In Unity, run **Window → General → Test Runner → EditMode → Run All**. For a batch run, close the graphical editor first and run:

```powershell
& $unity -batchmode -nographics -projectPath $PWD.Path -runTests `
  -testPlatform EditMode -testResults EditModeResults.xml -logFile editmode.log
```

`Assets/MatchLogic` is a standalone C# assembly. Match scoring, the ball integrator, fielding resolution and opposition simulation are independent of Unity. Each ball's CSV record stores the delivery seed, swipe vector, swipe duration, timing offset, free-hit state and runs needed. To reproduce a ball, regenerate `Delivery.FromSeed(seed)`, calculate `BallPhysics.Bowl(delivery)`, and pass that flight, the recorded swipe and match context to `Batting.Resolve`.

## Physical Android acceptance

Install the profile APK with `adb install -r Builds/RealGroundCricket3D-profile.apk`. On a physical 4 GB Android phone, start a chase from the toss and play a full five overs, holding the innings open until the last legal delivery. Check touch response, the fielding camera, the result charts and a replay if triggered. Collect `RGC_DEVICE` from `adb logcat -d -s Unity`. The same report is saved as `last-chase-performance.txt` alongside `deliveries.csv` in Unity's app data.

Record the phone model and RAM, APK bytes, frame rate and p99 frame time, plus peak visible triangles and draw calls. Treat a report with invalid rendering counters as insufficient for the rendering budgets. The generator separately reports imported stadium triangles and backdrop triangles. Unity 6 build, visual, and physical-device acceptance are pending for this source checkpoint.
