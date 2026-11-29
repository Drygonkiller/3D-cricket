# Real Ground Cricket 3D — Device Test Report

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
