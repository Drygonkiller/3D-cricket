param([switch]$TextIsolation)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Unity.exe'
$adb = Join-Path (Split-Path -Parent $unity) 'Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
$prefix = if ($TextIsolation) { 'desktop-text-' } else { 'desktop-device-' }
$runDir = Join-Path $PSScriptRoot ($prefix + (Get-Date -Format 'yyyyMMdd-HHmmss'))
$package = 'com.drygonkiller.realgroundcricket3d'

function Invoke-UnityBatch {
    param(
        [string]$Stage,
        [string[]]$Arguments,
        [string]$LogPath,
        [TimeSpan]$Timeout
    )

    $crashPattern = '^[ \t]*(?:Crash!!!|A crash has been intercepted by the crash handler\b|========== OUTPUTTING STACK TRACE)'
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    $progressAt = 30
    $process = Start-Process -FilePath $unity -ArgumentList $Arguments -WorkingDirectory $project -PassThru
    Write-Host "$Stage started (Unity PID $($process.Id)). Log $LogPath"
    try {
        $crash = $null
        $timedOut = $false
        # Wait on the editor only. A crash handler or import child may outlive it.
        while (-not $process.WaitForExit(2000)) {
            if (Test-Path -LiteralPath $LogPath -PathType Leaf) {
                $crash = Get-Content -LiteralPath $LogPath -Tail 300 -ErrorAction SilentlyContinue |
                    Where-Object { $_ -match $crashPattern } | Select-Object -First 1
                if ($crash) {
                    Write-Warning "$Stage detected a Unity crash. Giving the crash reporter up to 25 seconds to write its dump."
                    $null = $process.WaitForExit(25000)
                    break
                }
            }
            if ($elapsed.Elapsed -ge $Timeout) { $timedOut = $true; break }
            if ($elapsed.Elapsed.TotalSeconds -ge $progressAt) {
                Write-Host "$Stage still running ($([int]$elapsed.Elapsed.TotalSeconds)s). Log $LogPath"
                $progressAt += 30
            }
        }

        if ($process.HasExited) {
            $hexExit = [Convert]::ToString([int]$process.ExitCode, 16).ToUpperInvariant().PadLeft(8, '0')
            $exitMessage = "Unity exit code $($process.ExitCode) (0x$hexExit)"
        } else {
            $exitMessage = 'Unity had not exited when the wait ended'
        }
        if (Test-Path -LiteralPath $LogPath -PathType Leaf) {
            $loggedCrash = Select-String -LiteralPath $LogPath -Pattern $crashPattern -ErrorAction SilentlyContinue |
                Select-Object -First 1 -ExpandProperty Line
            if ($loggedCrash) { $crash = $loggedCrash }
        }
        if ($crash -or $timedOut -or -not $process.HasExited -or $process.ExitCode -ne 0) {
            if ($crash) {
                Write-Host "Crash marker: $crash"
                Select-String -LiteralPath $LogPath -Pattern 'Start importing .* \(FBXImporter\)|Failed to get socket connection|UnwrapImpl::GenerateSecondaryUVSetInternal|GenerateSecondaryUVSetImportMesh' -ErrorAction SilentlyContinue |
                    Select-Object -Last 6 -ExpandProperty Line | Write-Host
                throw "$Stage stopped after a Unity crash ($exitMessage). See $LogPath"
            }
            if ($timedOut) { throw "$Stage timed out after $($Timeout.TotalMinutes) minutes ($exitMessage). See $LogPath" }
            throw "$Stage failed ($exitMessage). See $LogPath"
        }
        Write-Host "$Stage finished ($exitMessage)."
    } finally {
        if (-not $process.HasExited) {
            try { $process.Kill() } catch {
                if (-not $process.HasExited) { Write-Warning "Could not stop the Unity editor process $($process.Id)." }
            }
        }
        $process.Dispose()
    }
}

function Initialize-IsolationTextResources([string]$ScratchProject, [string]$Editor, [string]$RunDirectory) {
    # The Assets copy already includes the main project's TMP files and .meta files, when present.
    $resources = Join-Path $ScratchProject 'Assets\TextMesh Pro\Resources'
    $required = 'TMP Settings.asset', 'Fonts & Materials\LiberationSans SDF.asset'
    $missing = @($required | Where-Object {
        $asset = Join-Path $resources $_
        -not (Test-Path -LiteralPath $asset -PathType Leaf) -or -not (Test-Path -LiteralPath "$asset.meta" -PathType Leaf)
    })
    if ($missing.Count -eq 0) {
        Write-Host 'Scratch TMP resources copied from the main project.'
        return
    }

    # Stage the editor's bundled unitypackage before startup so the initial asset import sees the full package.
    $archive = Join-Path (Split-Path -Parent $Editor) 'Data\Resources\PackageManager\BuiltInPackages\com.unity.ugui\Package Resources\TMP Essential Resources.unitypackage'
    if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) { throw "The Unity editor's TMP Essential Resources package is missing at $archive" }
    $unpacked = (New-Item -ItemType Directory -Path (Join-Path $RunDirectory 'TmpEssentialResources')).FullName
    & tar.exe -xzf $archive -C $unpacked
    if ($LASTEXITCODE -ne 0) { throw "Could not extract TMP Essential Resources from $archive" }

    $tmpRoot = [IO.Path]::GetFullPath((Join-Path $ScratchProject 'Assets\TextMesh Pro'))
    foreach ($record in (Get-ChildItem -LiteralPath $unpacked -Recurse -File -Filter 'pathname')) {
        $relative = [IO.File]::ReadAllText($record.FullName).Trim()
        if ($relative -notmatch '^Assets/TextMesh Pro(?:/|$)') { continue }
        $target = [IO.Path]::GetFullPath((Join-Path $ScratchProject $relative))
        if ($target -ne $tmpRoot -and -not $target.StartsWith($tmpRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Invalid TMP package path $relative"
        }
        $payload = Join-Path $record.DirectoryName 'asset'
        if (Test-Path -LiteralPath $payload -PathType Leaf) {
            $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $target))
            Copy-Item -LiteralPath $payload -Destination $target -Force
        } else {
            $null = [IO.Directory]::CreateDirectory($target)
        }
        Copy-Item -LiteralPath (Join-Path $record.DirectoryName 'asset.meta') -Destination "$target.meta" -Force
    }
    foreach ($relative in $required) {
        if (-not (Test-Path -LiteralPath (Join-Path $resources $relative) -PathType Leaf)) { throw "TMP Essential Resources did not contain $relative" }
    }
    Write-Host 'Scratch TMP resources staged from the Unity editor package.'
}

if (-not (Test-Path -LiteralPath $unity -PathType Leaf)) { throw "Unity 6000.3.10f1 is missing at $unity" }
if ((Get-Item -LiteralPath $unity).VersionInfo.ProductVersion -notlike '6000.3.10f1*') { throw 'The editor version does not match 6000.3.10f1.' }
if (-not (Test-Path -LiteralPath (Join-Path $project 'Assets\Ground\RealGround.fbx') -PathType Leaf)) { throw 'RealGround.fbx is missing.' }
if (Get-Process Unity -ErrorAction SilentlyContinue) { throw 'Close the Unity Editor, then run this script again.' }

New-Item -ItemType Directory -Path $runDir | Out-Null
Write-Host "Results folder $runDir"

if ($TextIsolation) {
    $original = $project
    $project = (New-Item -ItemType Directory -Path (Join-Path $runDir 'ScratchProject')).FullName
    foreach ($folder in 'Assets','Packages','ProjectSettings') {
        Copy-Item -LiteralPath (Join-Path $original $folder) -Destination $project -Recurse -Force
    }
    Initialize-IsolationTextResources -ScratchProject $project -Editor $unity -RunDirectory $runDir
    $buildLog = Join-Path $runDir 'text-build.log'
    $apk = Join-Path $project 'Builds\CricketTextIsolation.apk'
    $package += '.textprobe'
    $isolationArgs = @('-batchmode','-quit','-buildTarget','Android','-projectPath',('"'+$project+'"'),
        '-executeMethod','RealGroundCricket.Editor.HudIsolationBuild.Build','-rgcScratchProject',
        '-logFile',('"'+$buildLog+'"'))
    Invoke-UnityBatch -Stage 'Scratch text isolation' -Arguments $isolationArgs -LogPath $buildLog -Timeout ([TimeSpan]::FromMinutes(60))
    if (-not (Test-Path -LiteralPath $apk -PathType Leaf)) { throw "Missing scratch APK. See $buildLog" }
} else {
    $testXml = Join-Path $runDir 'EditModeResults.xml'
    $testLog = Join-Path $runDir 'editmode.log'
    $unityArgs = @(
        '-batchmode', '-nographics', '-projectPath', ('"' + $project + '"'),
        '-runTests', '-testPlatform', 'EditMode', '-testResults', ('"' + $testXml + '"'),
        '-logFile', ('"' + $testLog + '"')
    )
    $testError = $null
    try {
        Invoke-UnityBatch -Stage 'EditMode' -Arguments $unityArgs -LogPath $testLog -Timeout ([TimeSpan]::FromMinutes(30))
    } catch {
        $testError = $_
    }
    if (-not (Test-Path -LiteralPath $testXml -PathType Leaf)) {
        if ($testError) { throw $testError }
        throw "EditMode produced no XML. See $testLog"
    }
    [xml]$xml = Get-Content -LiteralPath $testXml -Raw
    $result = $xml.SelectSingleNode('/test-run')
    if (-not $result) { throw "No test-run node in $testXml" }
    Write-Host "EditMode total=$($result.GetAttribute('total')) passed=$($result.GetAttribute('passed')) failed=$($result.GetAttribute('failed'))"
    foreach ($failure in $result.SelectNodes(".//test-case[@result='Failed']")) {
        Write-Host "$($failure.GetAttribute('fullname')) $($failure.failure.message)"
    }
    if ($testError) { throw $testError }
    if ($result.GetAttribute('result') -ne 'Passed' -or [int]$result.GetAttribute('passed') -lt 1) {
        throw "EditMode did not pass. See $testLog"
    }

    $buildLog = Join-Path $runDir 'android-build.log'
    $apk = Join-Path $project 'Builds\RealGroundCricket3D-profile.apk'
    $buildArgs = @(
        '-batchmode', '-quit', '-buildTarget', 'Android', '-projectPath', ('"' + $project + '"'),
        # Avoid concurrent native mesh unwrap jobs while the stadium FBX imports.
        '-job-worker-count', '1',
        '-executeMethod', 'RealGroundCricket.Editor.AndroidBuild.Build', '-profileDevice',
        '-logFile', ('"' + $buildLog + '"')
    )
    Invoke-UnityBatch -Stage 'Android build' -Arguments $buildArgs -LogPath $buildLog -Timeout ([TimeSpan]::FromMinutes(60))
    if (-not (Test-Path -LiteralPath $buildLog -PathType Leaf)) { throw "Android build produced no log at $buildLog" }
    $geometry = Select-String -LiteralPath $buildLog -Pattern '^RGC_GEOMETRY\s+stadium_imported_triangles=\d+' | Select-Object -Last 1 -ExpandProperty Line
    $apkRecord = Select-String -LiteralPath $buildLog -Pattern '^RGC_APK\s+file=.*\s+bytes=(\d+)\s*$' | Select-Object -Last 1
    if (-not $geometry -or -not $apkRecord) { throw "Expected build records are missing. See $buildLog" }
    $apkFile = Get-Item -LiteralPath $apk
    if ($apkFile.Length -ne [long]$apkRecord.Matches[0].Groups[1].Value) { throw 'APK size differs from the build record.' }
    Write-Host $geometry
    Write-Host $apkRecord.Line
    $playerGeometry = Select-String -LiteralPath $buildLog -Pattern '^RGC_PLAYER_GEOMETRY .+' | Select-Object -Last 1 -ExpandProperty Line
    if ($playerGeometry -notmatch '\bhumanoid_valid=True\b.*\bmapped_bones=(1[5-9]|[2-9][0-9])\b') {
        throw "The batting and bowling humanoid did not pass import. See $buildLog"
    }
    Write-Host $playerGeometry
    $playerBounds = Select-String -LiteralPath $buildLog -Pattern '^RGC_PLAYER_BOUNDS .+' | Select-Object -Last 1 -ExpandProperty Line
    $hudValidation = Select-String -LiteralPath $buildLog -Pattern '^RGC_HUD_VALIDATION broadcasts=1 canvases=1 cameras=1 input_systems=1 ongui=0\s*$' | Select-Object -Last 1 -ExpandProperty Line
    if (-not $playerBounds -or -not $hudValidation) { throw "Missing player bounds or HUD validation. See $buildLog" }
    Write-Host $playerBounds
    Write-Host $hudValidation
    Write-Host "Profile APK $apk"
}

$adbPathList = @(& $adb devices -l)
if ($LASTEXITCODE -ne 0) { throw 'ADB could not list devices.' }
$devices = @($adbPathList | Where-Object { $_ -match '^\S+\s+device(\s|$)' })
if ($devices.Count -ne 1) { throw "APK is ready. Connect exactly one authorized Android phone to install it." }
$serial = ($devices[0] -split '\s+')[0]
$adbTarget = @('-s', $serial)
$phoneModel = & $adb @adbTarget shell getprop ro.product.model
$androidVersion = & $adb @adbTarget shell getprop ro.build.version.release
Write-Host "Phone $phoneModel, Android $androidVersion"

$install = @(& $adb @adbTarget install -r $apk)
$install | Write-Host
if ($LASTEXITCODE -ne 0 -or -not ($install -match '^Success\s*$')) { throw 'Update install failed. App data has been preserved.' }

$activity = & $adb @adbTarget shell cmd package resolve-activity --brief $package |
    ForEach-Object { $_.Trim() } | Where-Object { $_ -like "$package/*" } | Select-Object -Last 1
if (-not $activity) { throw 'Could not resolve the cricket launcher activity.' }
# Keep the format argument free of spaces through PowerShell, ADB and the phone shell.
$phoneTime = @(& $adb @adbTarget shell date '+%m-%dT%H:%M:%S.000')
$dateExit = $LASTEXITCODE
if ($dateExit -ne 0 -or $phoneTime.Count -ne 1) { throw "Could not read the phone clock for launch log filtering (exit $dateExit)." }
$timestamp = ([string]$phoneTime[0]).Trim()
if ($timestamp -notmatch '^\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}$') { throw 'The phone returned an invalid clock value for launch log filtering.' }
$launchTime = $timestamp.Replace('T', ' ')
$start = @(& $adb @adbTarget shell am start -W -n $activity)
$start | Write-Host
if ($LASTEXITCODE -ne 0 -or -not ($start -match '^\s*Status:\s*ok\s*$')) { throw 'The cricket activity failed to launch.' }
Start-Sleep -Seconds 5

$logcat = Join-Path $runDir 'device-launch-logcat.txt'
& $adb @adbTarget logcat -d -v threadtime -T $launchTime -s Unity AndroidRuntime | Set-Content -LiteralPath $logcat
$adbLogExit = $LASTEXITCODE
$gamePid = & $adb @adbTarget shell pidof $package
if ($adbLogExit -ne 0 -or -not $gamePid) { throw "The game process or launch log could not be confirmed. See $logcat" }

function Save-DeviceScreenshot([string]$Name) {
    $path = Join-Path $runDir ($Name + '.png')
    $capture = Start-Process -FilePath $adb -ArgumentList @('-s', $serial, 'exec-out', 'screencap', '-p') -RedirectStandardOutput $path -WindowStyle Hidden -Wait -PassThru
    if ($capture.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Screenshot failed for $Name." }
    $png = [IO.File]::ReadAllBytes($path)
    if ($png.Length -lt 8 -or [BitConverter]::ToString($png, 0, 8) -ne '89-50-4E-47-0D-0A-1A-0A') { throw "Invalid PNG for $Name at $path." }
    Write-Host "Screenshot $path"
}

$pidPattern = (($gamePid -split '\s+' | Where-Object { $_ -match '^\d+$' }) -join '|')
if (-not $pidPattern) { throw "Unable to identify the game process. See $logcat" }
$packagePattern = [regex]::Escape($package)
$crashes = Get-Content -LiteralPath $logcat | Where-Object { $_ -match "\s(?:$pidPattern)\s+\d+\s+[EF]\s+AndroidRuntime\s*:\s*(?:FATAL EXCEPTION|Process:)" -or $_ -match "AndroidRuntime\s*:\s*Process:\s*$packagePattern(?:,|\s|$)" }
if ($crashes) { $crashes | Write-Host; throw "Logcat contains a crash record for the app. See $logcat" }
Write-Host "Launch verified at the five-second check. Crash review log $logcat"
if ($TextIsolation) {
    $observations = @()
    $checks = 'baseline TMP','production canvas','production camera setup','production render scale','default TMP material','production legacy label'
    for ($i=0; $i -lt $checks.Count; $i++) {
        $step = $i+1
        if ($i -gt 0) { [void](Read-Host "Tap the phone once to advance to step $step, then press Enter here") }
        Save-DeviceScreenshot ("text-step-{0:D2}" -f $step)
        $state = Read-Host "Step $step $($checks[$i]) - enter clean, doubled, or unreadable"
        while ($state -notin 'clean','doubled','unreadable') { $state = Read-Host 'Enter clean, doubled, or unreadable' }
        $observations += "$step $($checks[$i]) $state"
    }
    $isolationLog = Join-Path $runDir 'text-isolation-logcat.txt'
    & $adb @adbTarget logcat -d -v threadtime -T $launchTime -s Unity | Set-Content -LiteralPath $isolationLog
    if ($LASTEXITCODE -ne 0) { throw "Could not read HUD isolation logs. See $isolationLog" }
    $observations | Set-Content -LiteralPath (Join-Path $runDir 'text-isolation-observations.txt')
    $steps = @(Select-String -LiteralPath $isolationLog -Pattern 'RGC_TEXT_ISOLATION step=[1-6] ')
    if ($steps.Count -ne 6) { throw "Expected six isolation steps. Compare the actual logs and captures in $runDir" }
    $observations | Write-Host
    return
}
[void](Read-Host 'Leave the main menu visible on the phone, then press Enter for its screenshot')
Save-DeviceScreenshot 'main-menu'
[void](Read-Host 'Open Nets. When the Nets batting HUD and pitch are visible, press Enter for the screenshot')
Save-DeviceScreenshot 'nets-batting'
[void](Read-Host 'In Nets, perform exactly 50 rapid single flicks, one per released ball. Wait for ball 50 to finish, stay in Nets and press Enter here')
$swipeLog = Join-Path $runDir 'nets-swipe-logcat.txt'
& $adb @adbTarget logcat -d -v threadtime -T $launchTime -s Unity | Set-Content -LiteralPath $swipeLog
if ($LASTEXITCODE -ne 0) { throw "Could not read Nets swipe logcat. See $swipeLog" }
$latched = @(Select-String -LiteralPath $swipeLog -Pattern 'RGC_SWIPE session=')
$consumed = @(Select-String -LiteralPath $swipeLog -Pattern 'RGC_SWIPE_CONSUMED session=')
$unmatched = @($latched | Where-Object {
    $key = [regex]::Match($_.Line,'session=\d+ delivery=\d+').Value
    -not $key -or -not ($consumed.Line -match ([regex]::Escape($key) + '\b'))
})
$swipeSummary = "owner_attempts=50 latch_events=$($latched.Count) consumed_events=$($consumed.Count) unmatched=$($unmatched.Count)"
$swipeSummary | Set-Content -LiteralPath (Join-Path $runDir 'nets-swipe-count.txt')
Write-Host $swipeSummary
if ($latched.Count -ne 50 -or $consumed.Count -ne 50 -or $unmatched.Count) {
    Write-Warning 'The Nets sample needs review. Both match results will still be captured.'
}
Write-Host 'Exit Nets. Use touch only and win the toss in two T5 matches. Choose Bat first once and Bowl first once. Leave the first opening unskipped and skip the second.'
[void](Read-Host 'Start the first match. Press Enter while the stadium camera is panning for the screenshot')
Save-DeviceScreenshot 'opening-mid-pan'
[void](Read-Host 'During match batting, with the batting HUD and pitch visible, press Enter for the screenshot')
Save-DeviceScreenshot 'match-batting'
[void](Read-Host 'While bowling, select an over and leave the pitch aiming view open. Press Enter for the screenshot')
Save-DeviceScreenshot 'bowling-view'
[void](Read-Host 'Finish both matches, then press Enter to collect their performance reports')
$chaseLog = Join-Path $runDir 'device-chase-logcat.txt'
& $adb @adbTarget logcat -d -v threadtime -T $launchTime -s Unity | Set-Content -LiteralPath $chaseLog
if ($LASTEXITCODE -ne 0) { throw "Could not read device performance logcat. See $chaseLog" }
$performance = @(Select-String -LiteralPath $chaseLog -Pattern 'RGC_DEVICE model=.+' |
    ForEach-Object { $_.Matches[0].Value })
if (-not $performance.Count) { throw "No RGC_DEVICE record for this launch. See $chaseLog" }
$performance[-1] | Set-Content -LiteralPath (Join-Path $runDir 'last-chase-performance.txt')
$t5 = @($performance | Where-Object { $_ -match 'model=SM-A253C\b.*\bovers=5\b.*\btoss_won=True\b' })
$batFirst = $t5 | Where-Object { $_ -match '\bbats_first=True\b' } | Select-Object -Last 1
$bowlFirst = $t5 | Where-Object { $_ -match '\bbats_first=False\b' } | Select-Object -Last 1
if (-not $batFirst -or -not $bowlFirst) {
    $performance | Write-Host
    throw "Missing a T5 record for one of the two toss choices on the SM-A253C. See $chaseLog"
}
@($batFirst,$bowlFirst) | Set-Content -LiteralPath (Join-Path $runDir 'm2-match-performance.txt')
Select-String -LiteralPath $chaseLog -Pattern 'RGC_(OPENING|BATTING)\b.+' |
    ForEach-Object { $_.Matches[0].Value } | Set-Content -LiteralPath (Join-Path $runDir 'opening-and-batting.txt')
$batFirst
$bowlFirst
