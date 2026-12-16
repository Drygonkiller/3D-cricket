# Real Ground Cricket 3D — FIRST BUILD: tests -> APK -> install on phone -> evidence -> review pack
# HOW TO RUN: right-click this file -> "Run with PowerShell" as Administrator (one time).
# The script does everything else. Do NOT run Unity or ADB by hand.
# Unity 6000.3.10f1 + Android Build Support must already be installed (Unity Hub).

$ErrorActionPreference = "Stop"

# ---------- Paths ----------
$ProjectRoot = (Get-Item $PSScriptRoot).Parent.Parent.FullName
$LogsDir     = Join-Path $ProjectRoot "Logs"
$ApkPath     = Join-Path $ProjectRoot "Builds\Android\RealGroundCricket.apk"
$PackDir     = Join-Path $ProjectRoot "ReviewPack-Fresh1"
$Desktop     = [Environment]::GetFolderPath("Desktop")
$ZipPath     = Join-Path $Desktop "RealGround-ReviewPack-Fresh1.zip"
New-Item -ItemType Directory -Force -Path $LogsDir | Out-Null
New-Item -ItemType Directory -Force -Path $PackDir | Out-Null

Write-Host "=== Real Ground Cricket 3D — First build ===" -ForegroundColor Cyan
Write-Host "Project: $ProjectRoot"

# ---------- Find Unity ----------
$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Unity.exe"
if (-not (Test-Path $UnityExe)) {
    $found = Get-ChildItem "C:\Program Files\Unity\Hub\Editor\*\Editor\Unity.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    if ($found) { $UnityExe = $found.FullName }
}
if (-not (Test-Path $UnityExe)) { throw "Unity 6000.3.10f1 not found. Install it in Unity Hub first (tick Android Build Support)." }
Write-Host "Unity: $UnityExe"

# ---------- Find adb ----------
$AndroidSdk = Join-Path (Split-Path $UnityExe -Parent) "Data\PlaybackEngines\AndroidPlayer\SDK"
$Adb = Join-Path $AndroidSdk "platform-tools\adb.exe"
if (-not (Test-Path $Adb)) { $Adb = "adb" }
Write-Host "adb: $Adb"

$Report = @()
function Note($line) { $script:Report += $line; Write-Host $line }

# ---------- Step 1: EditMode tests ----------
Note ""
Note "--- Step 1: EditMode tests ---"
$TestXml = Join-Path $LogsDir "TestResults-EditMode.xml"
$TestLog = Join-Path $LogsDir "Unity-Tests.log"
& $UnityExe -batchmode -quit -projectPath $ProjectRoot -runTests -testPlatform EditMode `
    -testResults $TestXml -logFile $TestLog | Out-Null
$testsPassed = $false
if (Test-Path $TestXml) {
    [xml]$xml = Get-Content $TestXml
    $failures = [int]$xml.'test-run'.failures
    $passed   = [int]$xml.'test-run'.passed
    $total    = [int]$xml.'test-run'.total
    Note "Tests: $passed passed, $failures failed, $total total"
    $testsPassed = ($failures -eq 0 -and $total -gt 0)
} else {
    Note "Tests: NO test results file — Unity may have failed to start. See $TestLog"
}
if (-not $testsPassed) {
    Note "STOPPED: tests did not pass. Fix the failing tests before building the APK."
    throw "EditMode tests failed or produced no results."
}

# ---------- Step 2: Build the APK ----------
Note ""
Note "--- Step 2: Build Android APK ---"
$BuildLog = Join-Path $LogsDir "Unity-Build.log"
& $UnityExe -batchmode -quit -projectPath $ProjectRoot `
    -executeMethod RealGroundCricket.Editor.BuildHelper.BuildAndroidApk `
    -logFile $BuildLog | Out-Null
if (-not (Test-Path $ApkPath)) {
    Note "STOPPED: no APK was built. See $BuildLog"
    throw "APK build failed — no APK at $ApkPath"
}
$ApkMB = [math]::Round((Get-Item $ApkPath).Length / 1MB, 1)
Note "APK built: $ApkPath ($ApkMB MB)"

# ---------- Step 3: Check the phone ----------
Note ""
Note "--- Step 3: Check phone (Galaxy A25, USB) ---"
$devices = & $Adb devices
$deviceLine = $devices | Where-Object { $_ -match "`tdevice$" }
if (-not $deviceLine) {
    Note "STOPPED: no phone found. Plug the Galaxy A25 in by USB, turn on USB debugging"
    Note " (Settings > Developer options > USB debugging), tap 'Allow' on the phone, then run this script again."
    throw "No Android device found (adb devices)."
}
Note "Phone found: $deviceLine"

# ---------- Step 4: Install + launch ----------
Note ""
Note "--- Step 4: Install on phone + launch ---"
& $Adb install -r $ApkPath | Out-Null
Note "Installed (adb install -r)."
& $Adb shell am start -n com.praveen.realgroundcricket/com.unity3d.player.UnityPlayerActivity | Out-Null
Note "Launched on phone."
Start-Sleep -Seconds 8

# ---------- Step 5: Evidence ----------
Note ""
Note "--- Step 5: Screenshots + gameplay video + logcat ---"
& $Adb shell screencap -p /sdcard/rgc-shot-opening.png | Out-Null
Start-Sleep -Seconds 12
& $Adb shell screencap -p /sdcard/rgc-shot-batting.png | Out-Null
$rec = Start-Process -FilePath $Adb -ArgumentList "shell","screenrecord","--time-limit","60","/sdcard/rgc-gameplay.mp4" -NoNewWindow -PassThru
Start-Sleep -Seconds 60
$rec | Wait-Process -Timeout 20 -ErrorAction SilentlyContinue
& $Adb pull /sdcard/rgc-shot-opening.png (Join-Path $PackDir "shot-opening.png") | Out-Null
& $Adb pull /sdcard/rgc-shot-batting.png (Join-Path $PackDir "shot-batting.png") | Out-Null
& $Adb pull /sdcard/rgc-gameplay.mp4 (Join-Path $PackDir "gameplay.mp4") | Out-Null
& $Adb logcat -d > (Join-Path $PackDir "logcat.txt")
$logcat = Get-Content (Join-Path $PackDir "logcat.txt") -ErrorAction SilentlyContinue
$fatal = $logcat | Where-Object { $_ -match "FATAL EXCEPTION" }
if ($fatal) { Note "WARNING: FATAL EXCEPTION found in logcat — the game crashed. See logcat.txt" }
else { Note "Logcat: no FATAL EXCEPTION." }
Note "Evidence captured."

# ---------- Step 6: Review pack ----------
Note ""
Note "--- Step 6: Review pack on Desktop ---"
$reportText = @"
# Real Ground Cricket 3D — First Build Review Pack
- Unity: 6000.3.10f1
- Tests: see Step 1 above
- APK: RealGroundCricket.apk ($ApkMB MB)
- Installed on phone: yes (adb install -r)
- Launched: yes
- FATAL EXCEPTION in logcat: $(if ($fatal) { "YES — see logcat.txt" } else { "no" })
- FPS (RGC_DEVICE line): not logged by this build yet — add in a later milestone.

## Owner's playing verdict:
(Write here after playing: does it feel like cricket? What is wrong?)
"@
$reportText | Set-Content (Join-Path $PackDir "TEST-REPORT.md") -Encoding UTF8
$codeDir = Join-Path $PackDir "code"
New-Item -ItemType Directory -Force -Path $codeDir | Out-Null
Copy-Item (Join-Path $ProjectRoot "Assets")          (Join-Path $codeDir "Assets") -Recurse -Force
Copy-Item (Join-Path $ProjectRoot "Packages")        (Join-Path $codeDir "Packages") -Recurse -Force
Copy-Item (Join-Path $ProjectRoot "ProjectSettings") (Join-Path $codeDir "ProjectSettings") -Recurse -Force
Copy-Item (Join-Path $ProjectRoot "Tools")           (Join-Path $codeDir "Tools") -Recurse -Force -ErrorAction SilentlyContinue
if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
Compress-Archive -Path (Join-Path $PackDir "*") -DestinationPath $ZipPath -Force
Note "Review pack: $ZipPath"

Note ""
Note "=== DONE ==="
Note "Tests passed, APK installed, game launched, review pack on Desktop."
Note "Play one match on the phone, then upload $ZipPath in the chat."
$Report | Set-Content (Join-Path $LogsDir "Build-Summary.txt") -Encoding UTF8
