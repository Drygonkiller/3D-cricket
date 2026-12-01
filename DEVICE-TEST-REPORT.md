# Real Ground Cricket 3D — Device Test Report

## December 1, 2026 (JST) — M2.2 offline checks and phone acceptance

| Check | Result |
| --- | --- |
| Starting commit | `ef5f0c23bd1ff15d44fec0f3fb239a3976267b13` on `main`. |
| Humanoid mapping | M2.1 used exact display-name matching and omitted Unity's canonical `LeftUpperLeg` slot. The importer now matches normalized names while preserving Unity's canonical human names and the original FBX names. It checks both leg chains and horizontal T-pose arms, reports `mapped_bones` and fails a player build when the avatar is invalid. Blender 4.5.17 LTS reimported 17 bones and verified both chains and the T-pose arm positions. Actual Unity `humanoid_valid=True` is pending. |
| Text isolation | No cause established. The scratch APK runs one camera and one text widget per step. It compares plain TMP, the production canvas, production camera settings, the production render scale, default TMP material and the legacy production font path. The production camera has no stack, post-processing or antialiasing enabled. It logs each configuration and collects a PNG and owner observation per step. The production HUD rendering path remains as it was until the phone identifies the cause. |
| Text probe build retry | The owner’s `Logs/desktop-text-20261201-191630` run exited with code 1 before creating an APK. `HudIsolationBuild` could not load TMP Essential Resources, and the scratch project had no `Assets/TextMesh Pro` folder after the import call. The retry script now reuses a complete main project copy when available or stages the 6000.3.10f1 editor’s bundled package, including Unity metadata, before startup. Both staging paths passed offline tests, and the editor code compiled against the matching Unity libraries. The six phone observations remain pending. |
| Batting | Touches are polled in `Update` and latched at threshold crossing. A 150 ms handoff accepts one stroke per delivery. The analytic grade uses the scheduled contact time. Perfect is ±80 ms, Good ±180 ms and Early/Late extends to ±300 ms. The swing pose and whoosh start at the gesture, while thock or edge audio starts on contact. The result and grade appear with a ball count. |
| Default batting simulation | `RGC_SIMULATION legal=3742 dots=1485 singles_doubles=1270 boundaries=694 wickets=143`. Of 4,096 seeded deliveries, 3,742 were legal. Dots 39.7%, singles/doubles 33.9%, boundaries 18.5%, wickets 3.8%. The remainder was triples. This is a modeled input distribution. Phone-match outcomes remain pending. |
| Opening and ball presentation | Added the skippable pan, match card, pitch toss, XI lineups, walkout and hush. It reports both automatic time and elapsed time, which includes any paused choice. Added a larger visual ball, shadow blob, landing marker and 0.3 s trail. The procedural swing, keeper take/return and idle movement play in the match. Per-ball replays were removed for this milestone. |
| Offline verification | 41 NUnit cases passed, including all 38 previous cases with their updated timing expectations, 50 buffered flicks, expiration/recovery and the outcome spread. All four assemblies compiled with Unity 6000.3.10f1 references. PowerShell syntax passed. Neither Unity Editor nor ADB was run for M2.2. |
| Phone acceptance | Pending the owner's Administrator PowerShell runs. There is no M2.2 APK size, screenshot, confirmed doubling step, measured opening time, physical swipe count, motion verdict or T5 performance line for this revision. |

Run `Logs/Retry-DeviceTest.ps1 -TextIsolation` for the independent scratch app. Re-run without arguments for EditMode, the profile build, update install, the five requested screenshots, the 50-flick Nets log, and both T5 `RGC_DEVICE` records. Return both run folders and the owner observations before recording a text root cause or claiming phone acceptance.

### Praveen's playing verdict:


## December 1, 2026 (JST) — M2.1 desktop build and initial phone feedback

| Check | Observed result |
| --- | --- |
| Desktop run | `Logs/desktop-device-20261201-182542`, Unity `6000.3.10f1`. |
| Unity EditMode | 38 total, 38 passed, 0 failed. |
| Android profile APK | `RGC_APK file=Builds/RealGroundCricket3D-profile.apk bytes=56686778`. |
| Player and HUD | `RGC_PLAYER_BOUNDS height_m=1.826 feet_y_m=0.025 file_scale=0.01`. `RGC_PLAYER_GEOMETRY fielder_triangles=3176 batter_triangles=4488 humanoid_valid=False`. Rig import reported `LeftUpperLeg` missing. `RGC_HUD_VALIDATION broadcasts=1 canvases=1 cameras=1 input_systems=1 ongui=0`. |
| Device evidence | Owner reported playing the installed build. The retained desktop run contains a launch log, with no completed screenshot set or T5 performance records. |

### Praveen's playing verdict:

“No controller, no good opening scenes, it does not feel like cricket.” The owner described repeated dot balls, a static batsman, very little player movement, no opening, and doubled text.


## December 1, 2026 (JST) — M2.1 checks and pending phone retest

- **Starting commit** `56869a7ef5fc5b0cc78007b7eb575e6fa6c38653`. Changes are limited to player import, broadcast framing, HUD rendering and the checks for those defects.
- **Oversized player** The M2 phone launch screenshot shows oversized red-trousered players and white shoes obscuring the field. Blender reimport measured the athlete from 0.025 m at the sole to 1.851 m at the top, with its origin at ground level. The raw FBX uses centimetre units and 100× node transforms. M2's local Unity importer had `useFileScale: 0` and recorded those 100× transforms without applying the expected file-unit conversion. M2.1 enables `ModelImporter.useFileScale`, keeps the importer scale factor at 1 and checks the imported height and foot origin before building. It reports `RGC_PLAYER_BOUNDS`. The crease camera uses that height, keeps the striker's shadows while suppressing its coloured mesh when batting from that view, and leaves the striker visible in other views. The menu starts from an elevated whole-stadium shot. Bowling aim, fielding and replay were checked against their pitch references.
- **Ghost text** The M2 generated scene has one broadcast controller and one camera. Its only visible HUD comes from the runtime overlay canvas; no legacy `OnGUI` path or second app HUD renderer was found. The exact source of the reported on-phone double image is unconfirmed. M2.1 replaces runtime overlay creation with one scene-owned, pixel-perfect camera-space canvas. The generator and the player-build scene callback reject extra canvases or controllers and reject project or scene `OnGUI` handlers. The desktop script requires `RGC_HUD_VALIDATION`.
- **Verification** Unity-targeted offline C# compilation, all 38 standalone NUnit cases, and PowerShell syntax and mocked screenshot checks passed. MatchLogic and its tests are unchanged. Unity Editor and ADB were not run for this hotfix.
- **Phone proof pending** The next desktop run captures `main-menu.png`, `nets-batting.png`, `match-batting.png` and `bowling-view.png` in its run folder. Unity EditMode, APK size, launch, visual findings and post-match `RGC_DEVICE` records for M2.1 are pending. Confirm the build's imported bounds and HUD validation before using the new captures as evidence.

### Praveen's playing verdict:


## December 1, 2026 (JST) — M2 desktop build and initial phone check

| Check | Observed result |
| --- | --- |
| Source and run | `56869a7ef5fc5b0cc78007b7eb575e6fa6c38653`, `Logs/desktop-device-20261201-172132`, Unity `6000.3.10f1`. |
| Unity EditMode | 38 total, 38 passed, 0 failed. Verified from the XML. |
| Android profile APK | Successful batch exit. `RGC_APK file=Builds/RealGroundCricket3D-profile.apk bytes=56685646`, matching the local APK. |
| Geometry | `RGC_GEOMETRY stadium_imported_triangles=10304`. `RGC_PLAYER_GEOMETRY fielder_triangles=3176 batter_triangles=4488 humanoid_valid=False`. The M2 build reported the required avatar mapping `LeftUpperLeg` missing. |
| Initial device check | The owner confirmed the build was installed and tested the T5/T10 menu, toss, Nets, a 131 kph delivery and dot-ball result. The saved phone launch screenshot shows the M2 menu and oversized models. |
| T5 batting-first `RGC_DEVICE` | Unavailable in the retained run files. No measured FPS, p99, render-counter or full-match result reported. |
| T5 bowling-first `RGC_DEVICE` | Unavailable in the retained run files. No measured FPS, p99, render-counter or full-match result reported. |

### Praveen's playing verdict:

Menu and match logic worked during the initial check. A giant pale player mesh hid most of the batting view. Text still appeared doubled in the gameplay recording.


## December 1, 2026 (JST) — Milestone 2 source checks

| Check | Result |
| --- | --- |
| Starting commit | `e801b6647af7ac1c0e6d0e8f4962cc86be1b785b` on `main`. |
| Unity version | Project remains pinned to `6000.3.10f1`. Its bundled C# compiler and project assembly references were used for offline compilation. |
| Standalone tests | 38 passed, 0 failed. Ran every case in both MatchLogic NUnit fixtures against the Unity-supplied NUnit assertions, outside the Editor. Coverage includes the previous 19 cases and 19 M2 cases. |
| C# compilation | `MatchLogic`, `MatchLogic.EditModeTests`, `Assembly-CSharp` and `Assembly-CSharp-Editor` compiled against the 6000.3.10f1 project references. |
| PowerShell | Script parsed. Mocked post-match capture saved both qualifying T5 records and the fresh latest record. It rejected a missing bowling-first toss win. |
| Player asset | Blender 4.5.17 LTS generated and saved the source and exported the FBX. A Blender reimport found 17 named bones and three skinned pieces. Triangles from Blender: body 2,904, fielder or umpire 3,176 with cap, batter 4,488 with helmet, pads, gloves and bat. Player shadows remain enabled. |
| Unity EditMode and M1.1 retest | Pending the owner's desktop run. The reported licence error was `No valid Unity Editor license found`, batch exit 198. Unity Editor and ADB were not run during these M2 checks. The prior physical run below predates the M1.1 changes. |
| M2 APK and phone | Pending an Android profile build, install and launch on Samsung `SM-A253C` (Android 16). M2 APK size is unavailable. |
| `RGC_DEVICE` | Pending two completed touch-only T5 matches with a toss win in both, one batting first and one bowling first. FPS, p99 frame time, peak triangles and draw calls are unavailable. |
| HUD and Mixamo | The M1.1 ghost-text check is pending. The three optional Mixamo clips were absent locally, so their retargeting and the imported Unity avatar remain unverified on the device. The asset uses the ModelImporter avatar and procedural cricket poses. |

The desktop script saves both qualifying performance lines in `m2-match-performance.txt`. Review the same run folder for the EditMode XML, `RGC_APK`, `RGC_PLAYER_GEOMETRY` and the launch screenshot. Record both toss choices, match results and the player's observations here after the device run.

### Praveen's playing verdict:



## December 1, 2026 (JST) — M1.1 tuning and retest status

- **Baseline report commit:** `fd9491b2d99c6f2813ded11e81cee47fcef6b1a5`. The successful on-device chase below used a development/profile APK.
- **Launch and metrics script:** The original command passed a date format containing a space through PowerShell and the Android shell. The phone split the format and returned `date: Max 1 argument`. The script now sends one space-free format argument, checks the exit code and response before trimming, then reconstructs the timestamp for logcat. It collects launch logs first and saves a fresh `last-chase-performance.txt` after the player finishes the chase and presses Enter.
- **Doubled text:** The generated scene contains one `Broadcast` component, one camera and no duplicate canvas or text objects. The affected screens all drew through `Broadcast.OnGUI`. The update removes that drawing path and puts the menu, target card, score, timing meter and result into one screen-space overlay canvas. Each label has one text component. The underlying device rendering behaviour and the visual result need a phone retest.
- **Batting windows:** Perfect widened from ±24 ms to ±40 ms and Good widened from ±56 ms to ±90 ms. The limits are inclusive and live in `Normal`. The ±112 ms contact limit and the physics timestep are unchanged. The AI's synthetic early offset stays in the early bucket, preserving its timing distribution for seeded opposition play.
- **Performance baseline:** FPS, p99 frame time and render counters could not be measured from the November 30 profile run. The allowed read of the saved file returned `No such file or directory`, and the allowed Unity logcat read returned zero `RGC_DEVICE` records. No FPS value was inferred. Shadow, render-scale, lighting and crowd tuning are pending a measured baseline. The HUD change reuses its controls and caches screen text and layout until the phase or safe area changes. During a pitch the timing marker alone moves each frame. The existing 60 fps target remains enabled.
- **Verification:** Unity-targeted C# compilation and all 19 cases in the standalone NUnit runner passed, including the new timing-boundary coverage. PowerShell syntax and simulated date/capture checks passed. Unity EditMode, the revised Android build, visual checks and device measurements remain pending the desktop retest.


## November 30, 2026 (JST) — Desktop build and phone chase succeeded

| Check | Result |
| --- | --- |
| Source commit | `94b97e49031c7e5f070602909473e0dcea597a41` on `main`. |
| Desktop run | `Logs/desktop-device-20261130-234821`, Unity `6000.3.10f1`, administrator PowerShell. |
| EditMode | 18 total, 18 passed, 0 failed, 0 skipped. Verified from the results XML. |
| Android profile build | Exit code 0, with successful batch exit recorded in the build log. `RGC_GEOMETRY stadium_imported_triangles=10304`. |
| APK | `RGC_APK file=Builds/RealGroundCricket3D-profile.apk bytes=40378184`. The local file matches the logged size. Tested build was the development/profile APK. |
| Phone and install | Samsung `SM-A253C`, Android 16. The owner reported `adb install -r` returned `Success`. |
| Launch and chase | The owner played a full chase and reached the target of 38. The shell date command failed during automated launch/log capture, so a launch screenshot and device crash check are unavailable for this run. |
| `RGC_DEVICE` | No record captured by the desktop script. Measured FPS and render counters are unavailable in the run folder. |

### Praveen's playing verdict:

Won the chase by reaching the target of 38. Batting timing was too hard, and the game felt laggy.


## November 30, 2026 (JST) — Desktop EditMode passed, stadium import crashed

| Check | Observed result |
| --- | --- |
| Starting commit | `46269934ddab6e25f553571d9b07a62802a5508d` on `main`. |
| Desktop run | `Logs/desktop-device-20261130-225249`, with Unity `6000.3.10f1` in the owner's administrator PowerShell session. |
| EditMode | 18 total, 18 passed, 0 failed, 0 skipped. Verified from `EditModeResults.xml`. |
| Android profile build | Unity crashed at 22:57 JST while reimporting `Assets/Ground/RealGround.fbx` (GUID `aa620c35681715e48a32e80772e95d84`). The log contains no `RGC_GEOMETRY` or `RGC_APK` record. |
| Phone and Android version | Samsung `SM-A253C`, Android 16, verified in the preceding ADB run. The desktop build stopped before install. |
| Install, launch and gameplay | No install, launch screenshot, crash check on the phone, or `RGC_DEVICE` record for this run. |

### Crash diagnosis

The first import of `RealGround.fbx` completed at line 1798 of `android-build.log`. Its second import began at line 1839 and never produced an artifact. After several `UnwrapCL.exe` connections, line 1854 reports `Failed to get socket connection` from the UV unwrapper. Unity logged `Crash!!!` on the next line. The stack includes `UnwrapImpl::GenerateSecondaryUVSetInternal` and `GenerateSecondaryUVSetImportMesh`, under `GenerateMeshDataJob`.

The crash folder `Crash_2026-11-30_135755346` contains an identical copy of the build log. Its `crash.dmp` records a `0xC0000005` read at address zero, at the instruction address reported for `GenerateSecondaryUVSetInternal`. The evidence identifies the FBX and the unwrapper connection failure. The log and dump do not name the affected child mesh or establish degenerate geometry as the cause.

The local FBX importer has `generateSecondaryUV: 1`. The stadium scene generator explicitly enables it, marks the stadium meshes for baked GI except for the crowd and big screen, and calls `Lightmapping.Bake()`. The FBX, importer settings and bake remain in place.

### Desktop retry

The [retry script](Logs/Retry-DeviceTest.ps1) starts the Android build with `-job-worker-count 1` to reduce concurrent native unwrap work. This is a build-time workaround and still needs verification in desktop Unity. The script now monitors the editor process directly, checks the log for crash markers and reports the editor exit code. It gives the crash handler up to 25 seconds before stopping a still-running editor and reports progress or a timeout if a run stalls. The repository tracks the script and ignores the generated logs.

PowerShell syntax and five mocked process cases passed, including crash detection against the captured build log. Unity and ADB were not run for this fix.

### Praveen's playing verdict:


## November 30, 2026 (JST) — Phone authorized, EditMode blocked

- **Starting commit:** `35d44148f1b3217ff2c20386fc168784b9b5577f` on `main`.
- **Unity:** `6000.3.10f1` (`e35f0c77bd8e`) with the Android modules previously verified.
- **Stadium FBX:** Present. The local Git blob hash is `ccac8cce9fabc974a42f44899bd5290de8b36aec`. The local folder is a source snapshot without Git metadata.

| Check | Result |
| --- | --- |
| ADB and phone | Unity's bundled ADB listed one authorized device with status `device`. `getprop` returned Samsung `SM-A253C`, Android `16`. The device first appeared on the recheck following the ADB restart. The specific change that restored USB access is unverified. |
| EditMode | Unity's licensing client timed out during startup. I stopped the batch session after the headless licence error recurred. No test-results XML was produced, so pass and fail counts and failing test names are unavailable. |
| Profile APK and geometry | Build skipped because EditMode had no results. No `RGC_GEOMETRY`, `RGC_APK`, or APK bytes are available. |
| Install, launch, and crash check | The app package was absent on the phone at the time of the check. No install or launch took place. Screenshot and crash status are unavailable. |
| `RGC_DEVICE` | Unavailable. No chase was run. |

The local editor reported `Licensing initialization failed after 74.83s` and `'com.unity.editor.headless' was not found.` The latest [GitHub EditMode run](https://github.com/Drygonkiller/3D-cricket/actions/runs/46429128884) also stopped at licence activation with `Cannot load ULF license: Data at the root level is invalid. Line 1, position 1.`

### Praveen's playing verdict:


## November 30, 2026 (JST) — Device test retry

- **Source and starting commit:** `86220d800c022c42da1a815cfd0a3da6bdaf8db3` on `main`.
- **Status:** Blocked before EditMode could produce results. Device installation also remains blocked.
- **Unity:** `6000.3.10f1` (`e35f0c77bd8e`) started in batch mode. Android Build Support, SDK Platform-Tools, NDK, and OpenJDK were present.
- **Stadium FBX:** Present. The 250,028-byte local file matches the GitHub blob `ccac8cce9fabc974a42f44899bd5290de8b36aec`. The workspace is a source snapshot without Git metadata. `git pull --ff-only origin main` exited 128, so the remote branch and file were checked through GitHub.

| Check | Result |
| --- | --- |
| ADB server | Unity's bundled `adb.exe` (ADB 1.0.41, Platform-Tools `36.0.0-13206524`) started successfully after `kill-server` and `start-server`. The prior socketpair error did not recur with this executable. |
| USB authorization | `adb devices` and `adb devices -l` each exited 0 and printed only `List of devices attached`. This persisted after the phone owner confirmed connection and USB debugging permission. Windows listed the Samsung Android ADB Interface with status Started. ADB's USB trace recorded `AdbCreateInterfaceByName failed: Access is denied. (5)`. Firewall and Defender status could not be verified with this session's access. |
| Phone model and Android version | Unverified. ADB did not expose an authorized device to query. |
| EditMode | The editor logged licence initialization and IPC connection failures during startup. The batch session was stopped after about five minutes of retries. No `EditModeResults.xml` was produced. The pass and fail counts and failing test names are unavailable. |
| Profile APK build | Skipped because EditMode results were unavailable. No `RGC_GEOMETRY` or `RGC_APK` records were produced. |
| Update install, launch and crashes | No install or launch took place. Crash status and a launch screenshot are unavailable. |
| `RGC_DEVICE` | Unavailable. No phone chase was run. |

The editor log included:

```text
[Licensing::IpcConnector] Connection to channel LicenseClient-Skyf3 refused
[Licensing::Module] Error: Licensing initialization failed after 74.95s
[Licensing::Module] Error: The connection with the Unity Licensing Client has been lost. Attempting to reconnect.
[Licensing::Module] Error: 'com.unity.editor.headless' was not found.
```

### Praveen's playing verdict:


## Previous blocked run

- **Date:** November 30, 2026 (JST)
- **Source commit:** `7e8919415ee4a5411611234ad77d0309c961e0fc`
- **Status:** Blocked before an APK could be built or tested on a device.

| Check | Result |
| --- | --- |
| Phone model | Unverified. ADB did not return a device list. |
| Android version | Unverified. ADB did not return a device list. |
| USB visibility and authorization | `adb devices` exited with code `1` after failing to start the server. |
| Debug APK build | Pending. Unity `6000.3.10f1`, the version pinned by this checkout, is missing. The local checkout also lacks `Assets/Ground/RealGround.fbx`. The stadium file is present at the source commit on GitHub. |
| Update install (`adb install -r`) | Pending. No debug APK or authorized device connection was available. |
| Launch and crash check | Unverified. There was no device launch. |
| Player verdict | Pending hands-on play. |

## Tests

- **Standalone MatchLogic checks:** 18 passed, 0 failed. Ran the existing test methods in a scratch .NET harness with equivalent local assertions. The four MatchLogic and fixture source files used for the checks matched their Git blobs at the source commit.
- **Unity EditMode:** Pending locally. GitHub Actions [run #4](https://github.com/Drygonkiller/3D-cricket/actions/runs/46003468505) stopped while loading the Unity licence with `Data at the root level is invalid. Line 1, position 1.` The run contains no test results.

## Errors observed

```text
adb.exe: failed to check server version: cannot connect to daemon
fdevent_poll.cpp:64 failed to create fdevent interrupt socketpair: Invalid argument
```

Windows Application Control blocked the standalone Mono invocation with exit code `0xC0E90002`. The supplemental .NET checks ran outside the Unity Editor.
