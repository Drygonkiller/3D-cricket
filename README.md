Real Ground Cricket 3D — offline 3D cricket game (in development)

## Milestone 2

Play both innings as Metro XI against Coastal XI in a five- or ten-over match. Pick the length and start the broadcast opening. Call the toss at the pitch, then choose which side bats first if you win. The opening can be skipped while keeping the toss and bowling choices. Switch the result charts between the two innings. Nets repeats batting deliveries indefinitely for practice. The intended release platform is Android in landscape orientation.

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

A faster swipe produces more power. The swing starts as the gesture crosses the swipe threshold. Aim to cross it as the ball reaches the crease. Perfect is within ±80 ms, Good within ±180 ms, and Early or Late extends to ±300 ms. Tap to leave the ball. The score bug shows the timing grade and ball count after each delivery.

### Bowling controls

Pick one of five eligible bowlers and a field before the over. Each bowler can bowl one over in T5 and two in T10. Drag the marker along the pitch and select pace, in swing, out swing, leg spin, off spin, slower ball or yorker. Set the speed and start the run-up. Tap as the release cursor reaches green. Perfect releases keep full movement and aim within 0.3 m of the marker. A very late release or an untapped meter scores an overstep. The opposition can bowl spin in middle overs.

The AI bats from this timing and shot table. Miss and mistime are separate timing probabilities. Attack is the chance of choosing an attacking swipe. After three similar balls in the current over, the AI multiplies its miss probability by 0.48 and its mistime probability by 0.61, and adds up to 27 percentage points to its attack probability.

| Delivery difficulty | Miss | Mistime | Attack |
| --- | ---: | ---: | ---: |
| Threat | 21% | 33% | 18% |
| Normal | 9% | 22% | 44% |
| Loose | 3% | 10% | 82% |

## Build from a fresh clone

1. Install Unity **6000.3.10f1 LTS** with **Android Build Support**, including its SDK, NDK and OpenJDK modules. Activate the editor in Unity Hub. Install Blender 4.5 LTS or a compatible release with the FBX exporter.
2. From the repository root, set `$blender` to the Blender executable and generate the stadium. The command creates the `.blend`, FBX, PNG atlases and ground triangle report. If `Assets/Ground/RealGround.fbx` and its textures are already present, skip regeneration.

   ```powershell
   & $blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/build_ground.py
   ```

3. The player FBX is committed. To regenerate it and its `.blend` source, run `& $blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/build_player.py`. The build imports the player as a humanoid, logs `RGC_PLAYER_GEOMETRY`, and uses the existing kit palette. For the optional Mixamo bases, sign in with your Adobe account and download **Idle**, an in-place **Running** clip, and a **Celebration** clip as **FBX for Unity**, **With Skin**. Save them in `Assets/MixamoLocal/` as `Idle.fbx`, `Run.fbx`, and `Celebrate.fbx`. Keep the clips local. Procedural animation is available without them.
4. Open the project in Unity. In **Cricket → Generate Stadium and Bake Lighting**, generate the Unity scene and bake its day lightmap. For an APK, select **Cricket → Build Android APK**, which also performs the scene generation and bake. Use the Android build profile. The debug-signed ARM64 APK is written to `Builds/RealGroundCricket3D.apk`.

   From PowerShell, set `$unity` to the Unity editor executable. Starting from the repository root, the batch build command is:

   ```powershell
   & $unity -batchmode -quit -buildTarget Android -job-worker-count 1 -projectPath $PWD.Path `
     -executeMethod RealGroundCricket.Editor.AndroidBuild.Build -logFile android-build.log
   ```

   Add `-profileDevice` for `Builds/RealGroundCricket3D-profile.apk`, which enables on-device rendering counters. The build log includes `RGC_GEOMETRY` and `RGC_APK` records.

## EditMode tests and delivery reproduction

In Unity, run **Window → General → Test Runner → EditMode → Run All**. For a batch run, close the graphical editor first and run:

```powershell
& $unity -batchmode -nographics -projectPath $PWD.Path -runTests `
  -testPlatform EditMode -testResults EditModeResults.xml -logFile editmode.log
```

`Assets/MatchLogic` is a standalone C# assembly. The delivery CSV keeps batting input, seed, free-hit state, target context, field and the delivery parameters. To reproduce an AI delivery, use `Delivery.FromSeed` with the recorded seed and middle-over spin selection. For player bowling, use `PlayerBowling.Release` with the seed, recorded aim and release error, and the selected bowler. Then pass the flight from `BallPhysics.Bowl`, recorded swipe, field and match context to `Batting.Resolve`. Set `playerBatting: true` for `NETS` and `METRO` records to match the default player contact tuning.

## Physical Android acceptance

Run `./Logs/Retry-DeviceTest.ps1 -TextIsolation` first from Administrator PowerShell to collect the six text comparisons in a separate scratch APK. On each step, compare the same words and record whether their glyphs are clean or doubled. Return the screenshots and observations so the first change that reproduces the symptom can be identified.

Run [Logs/Retry-DeviceTest.ps1](Logs/Retry-DeviceTest.ps1) without arguments after activating Unity and authorizing the Samsung SM-A253C over USB. It runs EditMode, builds the profile APK, and installs it with `adb install -r`. Follow the prompts for the menu, opening, Nets, match batting and bowling captures. In Nets, make one quick flick per delivery across 50 balls. Win the toss in two complete T5 matches, choosing Bat first in one and Bowl first in the other. Use touch only and exercise the full opening and the skip path once each. The script saves swipe counts, both performance records, and opening and batting telemetry in the desktop run folder.

Record the phone model and RAM, APK bytes, frame rate and p99 frame time, plus peak visible triangles and draw calls. Treat a report with invalid rendering counters as insufficient for the rendering budgets. See [DEVICE-TEST-REPORT.md](DEVICE-TEST-REPORT.md) for the recorded desktop results and current retest status.
