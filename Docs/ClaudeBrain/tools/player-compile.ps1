<#
 Player-compile gate. Compiles the runtime assembly (Assembly-CSharp sources: everything under Assets that is not an Editor folder and not inside an
 asmdef folder) OFFLINE with Unity's Roslyn, WITHOUT UNITY_EDITOR, for 4 define sets: Android/iOS x Development/Release.
 Catches editor-only API leaks that the editor compile hides (it already broke every device build once: SaveDataInLocal.EditorSaveOverride).
 Run it before every commit that touches runtime code:   powershell -File Docs/ClaudeBrain/tools/player-compile.ps1
 Prints errors per file, tags files that have uncommitted changes with [DIRTY] (other lanes' work in progress), exit code 1 if any error.
 Needs a Unity-generated rsp: Library/Bee/artifacts/*.dag/Assembly-CSharp.rsp (open the project in Unity once).
#>
param([string]$UnityRoot = "", [string]$Only = "", [switch]$Head)
$ErrorActionPreference = "Stop"
$project = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..")).Path
if ($Head) {   # -Head: compile the committed tree (git HEAD) instead of the working tree
    $real = $project; $exp = Join-Path $env:TEMP "hm-head-tree"
    if (Test-Path $exp) { cmd /c rmdir /s /q "$exp" | Out-Null }
    New-Item -ItemType Directory -Force $exp | Out-Null
    $zip = Join-Path $env:TEMP "hm-head.zip"; git -C $real archive --format=zip -o $zip HEAD ":(glob)Assets/**/*.cs" ":(glob)Assets/**/*.asmdef" ":(glob)Assets/**/*.dll"
    Expand-Archive -Path $zip -DestinationPath $exp -Force
    cmd /c mklink /J "$exp\Library" "$real\Library" | Out-Null
    $project = $exp
}
Set-Location $project

if (-not $UnityRoot) {
    $hub = "C:\Program Files\Unity\Hub\Editor"
    $UnityRoot = (Get-ChildItem $hub -Directory | Sort-Object Name -Descending | Where-Object { Test-Path (Join-Path $_.FullName "Editor\Data\DotNetSdk") } | Select-Object -First 1).FullName
    $UnityRoot = Join-Path $UnityRoot "Editor"
}
$dotnet = Join-Path $UnityRoot "Data\DotNetSdk\dotnet.exe"
$csc = Get-ChildItem (Join-Path $UnityRoot "Data\DotNetSdk\sdk") -Recurse -Filter csc.dll | Where-Object { $_.FullName -like "*Roslyn*bincore*" } | Select-Object -First 1
if (-not (Test-Path $dotnet) -or -not $csc) { throw "Unity DotNetSdk/Roslyn not found under $UnityRoot (pass -UnityRoot)" }

# Prefer a PLAYER rsp (its UnityEngine DLLs come from PlaybackEngines): the editor rsp references the editor UnityEngine, which hides editor-only members such as Light.lightmapBakeType
$rspAll = Get-ChildItem "Library\Bee\artifacts\*\Assembly-CSharp.rsp" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending
$rspSrc = $rspAll | Where-Object { Select-String -Path $_.FullName -Pattern "PlaybackEngines.*UnityEngine\.CoreModule\.dll" -Quiet } | Select-Object -First 1
if (-not $rspSrc) { $rspSrc = $rspAll | Select-Object -First 1; if ($rspSrc) { Write-Host "WARNING: no player rsp found, using the editor one: editor-only UnityEngine members will NOT be caught (make one player build first)" } }
if ($rspSrc) { Write-Host "references from: $($rspSrc.Directory.Name)" }
if (-not $rspSrc) { throw "Assembly-CSharp.rsp not found in Library\Bee\artifacts (open the project in Unity once)" }

# sources: all non-editor .cs, minus folders that own an asmdef (separate assemblies)
$asmdefDirs = Get-ChildItem Assets -Recurse -Filter *.asmdef | ForEach-Object { $_.DirectoryName + "\" }
$sources = Get-ChildItem Assets -Recurse -Filter *.cs | Where-Object {
    $p = $_.FullName
    if ($p -match "\\Editor\\") { return $false }
    foreach ($d in $asmdefDirs) { if ($p.StartsWith($d, [StringComparison]::OrdinalIgnoreCase)) { return $false } }
    return $true
} | ForEach-Object { $_.FullName.Substring($project.Length + 1).Replace("\", "/") }

if (@($sources).Count -lt 100) { throw "only $(@($sources).Count) source files found, tree export failed" }
$dirty = @{}
if (-not $Head) { git status --porcelain 2>$null | ForEach-Object { $f = $_.Substring(3).Trim('"').Replace("\", "/"); $dirty[$f] = $true } }

$base = Get-Content $rspSrc.FullName | Where-Object {
    $_ -notmatch '^"?Assets[/\\]' -and $_ -notmatch '^-(out|refout|pdb|doc|generatedfilesout):' -and
    $_ -notmatch '^-define:(UNITY_EDITOR|UNITY_STANDALONE|PLATFORM_STANDALONE|PLATFORM_ANDROID|PLATFORM_IOS|UNITY_ANDROID|UNITY_IOS|UNITY_IPHONE|DEVELOPMENT_BUILD|ENABLE_MONO|ENABLE_IL2CPP)'
}
$tmp = Join-Path $env:TEMP "hm-player-compile"; New-Item -ItemType Directory -Force $tmp | Out-Null
$sets = @(
    @{ Name = "android-dev";     Defs = @("UNITY_ANDROID", "PLATFORM_ANDROID", "DEVELOPMENT_BUILD", "ENABLE_IL2CPP") },
    @{ Name = "android-release"; Defs = @("UNITY_ANDROID", "PLATFORM_ANDROID", "ENABLE_IL2CPP") },
    @{ Name = "ios-dev";         Defs = @("UNITY_IOS", "UNITY_IPHONE", "PLATFORM_IOS", "DEVELOPMENT_BUILD", "ENABLE_IL2CPP") },
    @{ Name = "ios-release";     Defs = @("UNITY_IOS", "UNITY_IPHONE", "PLATFORM_IOS", "ENABLE_IL2CPP") }
)
if ($Only) { $sets = $sets | Where-Object { $_.Name -eq $Only } }

$total = 0
try {
foreach ($set in $sets) {
    $rsp = Join-Path $tmp ($set.Name + ".rsp")
    $lines = @($base) + ($set.Defs | ForEach-Object { "-define:$_" }) + @("-out:`"" + (Join-Path $tmp ($set.Name + ".dll")).Replace("\", "/") + "`"") + ($sources | ForEach-Object { "`"$_`"" })
    Set-Content -Path $rsp -Value $lines -Encoding UTF8
    $of = Join-Path $tmp ($set.Name + ".out.txt"); $dll = Join-Path $tmp ($set.Name + ".dll"); Remove-Item $dll -Force -ErrorAction SilentlyContinue
    $p = Start-Process -FilePath $dotnet -ArgumentList @("`"" + $csc.FullName + "`"", "@`"$rsp`"", "-nologo") -NoNewWindow -PassThru -RedirectStandardOutput $of
    if (-not $p.WaitForExit(240000)) { Stop-Process -Id $p.Id -Force; Write-Host "TIMEOUT: csc killed after 240 s ($($set.Name))"; $total += 1; continue }
    $out = Get-Content $of -Raw
    $errs = $out -split "`r?`n" | Where-Object { $_ -match "(^|: )error CS" } | Sort-Object -Unique
    if (-not $errs -and -not (Test-Path $dll)) { $errs = @("error CS0000: the compiler wrote no assembly, see $of") }   # never report OK without a fresh DLL
    Write-Host ("== " + $set.Name + ": " + @($errs).Count + " error(s)")
    $byFile = $errs | Group-Object { ($_ -split "\(")[0].Replace("\", "/") }
    foreach ($g in $byFile) {
        $tag = if ($dirty.ContainsKey($g.Name)) { " [DIRTY: uncommitted changes, another lane?]" } else { "" }
        Write-Host ("  " + $g.Name + $tag)
        $g.Group | Select-Object -First 4 | ForEach-Object { Write-Host ("      " + ($_ -replace '^[^:]*:\s*', '')) }
    }
    $total += @($errs).Count
}
} finally {
    if ($Head -and $exp) { Set-Location $env:TEMP; if (Test-Path "$exp\Library") { cmd /c rmdir "$exp\Library" | Out-Null }; if (Test-Path $exp) { cmd /c rmdir /s /q "$exp" | Out-Null }; Remove-Item $zip -Force -ErrorAction SilentlyContinue }
}
# Scenes and prefabs that embed a script (!u!115): the component's class has no .cs file of its own name. Works in the editor, crashes a device on scene load ("level2 is corrupted", 26 Dec)
if (-not $Head) {
    $bad = @(Get-ChildItem Assets -Recurse -Include *.unity, *.prefab | Select-String -Pattern '^--- !u!115 ' -List)
    foreach ($b in $bad) { Write-Host ("  EMBEDDED SCRIPT in " + $b.Path.Substring($project.Length + 1) + ": give the class its own .cs file and relink it") }
    $total += $bad.Count
}
if ($total -gt 0) { Write-Host "PLAYER COMPILE FAILED: $total error(s). Device builds would break."; exit 1 }
Write-Host "PLAYER COMPILE OK: 0 errors in android/ios x dev/release."
