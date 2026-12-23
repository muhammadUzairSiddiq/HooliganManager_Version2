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
    $zip = Join-Path $env:TEMP "hm-head.zip"; git -C $real archive --format=zip -o $zip HEAD ":(glob)Assets/**/*.cs" ":(glob)Assets/**/*.asmdef"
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

$rspSrc = Get-ChildItem "Library\Bee\artifacts" -Recurse -Filter "Assembly-CSharp.rsp" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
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
    $_ -notmatch '^"?Assets[/\\]' -and $_ -notmatch '^-out:' -and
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
foreach ($set in $sets) {
    $rsp = Join-Path $tmp ($set.Name + ".rsp")
    $lines = @($base) + ($set.Defs | ForEach-Object { "-define:$_" }) + @("-out:`"" + (Join-Path $tmp ($set.Name + ".dll")).Replace("\", "/") + "`"") + ($sources | ForEach-Object { "`"$_`"" })
    Set-Content -Path $rsp -Value $lines -Encoding UTF8
    $out = & $dotnet $csc.FullName "@$rsp" -nologo 2>&1 | Out-String
    $errs = $out -split "`r?`n" | Where-Object { $_ -match ": error CS" } | Sort-Object -Unique
    Write-Host ("== " + $set.Name + ": " + @($errs).Count + " error(s)")
    $byFile = $errs | Group-Object { ($_ -split "\(")[0].Replace("\", "/") }
    foreach ($g in $byFile) {
        $tag = if ($dirty.ContainsKey($g.Name)) { " [DIRTY: uncommitted changes, another lane?]" } else { "" }
        Write-Host ("  " + $g.Name + $tag)
        $g.Group | Select-Object -First 4 | ForEach-Object { Write-Host ("      " + ($_ -replace '^[^:]*:\s*', '')) }
    }
    $total += @($errs).Count
}
if ($total -gt 0) { Write-Host "PLAYER COMPILE FAILED: $total error(s). Device builds would break."; exit 1 }
Write-Host "PLAYER COMPILE OK: 0 errors in android/ios x dev/release."
