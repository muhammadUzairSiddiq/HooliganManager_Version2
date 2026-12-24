<#
 Editor-compile gate (24 Dec, areas-lane). Compiles Assembly-CSharp (editor flavour) and Assembly-CSharp-Editor OFFLINE with Unity's Roslyn,
 from the WORKING TREE (not the stale source list in the Bee rsp), so builder / bridge code under Editor folders is checked
 without touching the running editor. player-compile.ps1 covers the device define sets; run both before a commit.
   powershell -File Docs/ClaudeBrain/tools/editor-compile.ps1
#>
$ErrorActionPreference = "Stop"
$project = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..")).Path; Set-Location $project
$unity = (Get-ChildItem "C:\Program Files\Unity\Hub\Editor" -Directory | Sort-Object Name -Descending | Select-Object -First 1).FullName + "\Editor"
$dotnet = Join-Path $unity "Data\DotNetSdk\dotnet.exe"
$csc = (Get-ChildItem (Join-Path $unity "Data\DotNetSdk\sdk") -Recurse -Filter csc.dll | Where-Object { $_.FullName -like "*Roslyn*bincore*" } | Select-Object -First 1).FullName
$dag = (Get-ChildItem "Library\Bee\artifacts" -Recurse -Filter "Assembly-CSharp-Editor.rsp" | Sort-Object LastWriteTime -Descending | Select-Object -First 1).DirectoryName
$tmp = Join-Path $env:TEMP "hm-editor-compile"; New-Item -ItemType Directory -Force $tmp | Out-Null
$rtOut = (Join-Path $tmp "rt.dll").Replace("\", "/"); $rtRef = (Join-Path $tmp "rt.ref.dll").Replace("\", "/")
function Run-Csc($name, $lines) {
    $rsp = Join-Path $tmp "$name.rsp"; Set-Content -Path $rsp -Value $lines -Encoding UTF8
    $of = Join-Path $tmp "$name.out.txt"
    $p = Start-Process -FilePath $dotnet -ArgumentList @("`"$csc`"", "@`"$rsp`"", "-nologo") -NoNewWindow -PassThru -RedirectStandardOutput $of
    if (-not $p.WaitForExit(400000)) { Stop-Process -Id $p.Id -Force; Write-Host "TIMEOUT $name"; return 1 }
    $errs = (Get-Content $of) | Where-Object { $_ -match ": error CS" } | Sort-Object -Unique
    Write-Host ("== $name : " + @($errs).Count + " error(s)"); $errs | Select-Object -First 30 | ForEach-Object { Write-Host "   $_" }
    return @($errs).Count
}
# sources from the tree
$asmdefDirs = Get-ChildItem Assets -Recurse -Filter *.asmdef | ForEach-Object { $_.DirectoryName + "\" }
function Tree-Sources([bool]$editor) {
    Get-ChildItem Assets -Recurse -Filter *.cs | Where-Object {
        $p = $_.FullName; $isEd = $p -match "\\Editor\\"
        if ($isEd -ne $editor) { return $false }
        foreach ($d in $asmdefDirs) { if ($p.StartsWith($d, [StringComparison]::OrdinalIgnoreCase)) { return $false } }
        return $true
    } | ForEach-Object {
        $rel = $_.FullName.Substring($project.Length + 1).Replace("\", "/")
        if ($overrides.ContainsKey($rel)) { "`"" + $overrides[$rel] + "`"" } else { "`"" + $rel + "`"" }
    }
}
# Drafts: $env:HM_COMPILE_OVERRIDE = "Assets/rel/File.cs=C:/abs/draft.cs;..." compiles the draft in place of the tree file,
# so a change is checked before it is copied into Assets/ (manager rule 24 Dec: never a non-compiling Assets/).
$overrides = @{}
if ($env:HM_COMPILE_OVERRIDE) { foreach ($pair in $env:HM_COMPILE_OVERRIDE.Split(";")) { if ($pair -match "^(.+?)=(.+)$") { $overrides[$Matches[1]] = $Matches[2].Replace("\", "/"); Write-Host "override $($Matches[1])" } } }
$rt = Get-Content "$dag\Assembly-CSharp.rsp" | Where-Object { $_ -notmatch "^-out:" -and $_ -notmatch "^-refout:" -and $_ -notmatch "^.Assets" }
$rt = @($rt) + @(Tree-Sources $false)
$rt = @($rt) + @("-out:`"$rtOut`"", "-refout:`"$rtRef`"")
$n = Run-Csc "runtime-editor" $rt
if (-not (Test-Path $rtRef)) { Write-Host "no runtime ref dll"; exit 1 }
$ed = Get-Content "$dag\Assembly-CSharp-Editor.rsp" | Where-Object { $_ -notmatch "^-out:" -and $_ -notmatch "^-refout:" -and $_ -notmatch "^.Assets" } |
    ForEach-Object { if ($_ -match 'Assembly-CSharp\.ref\.dll') { "-r:`"$rtRef`"" } else { $_ } }
$ed = @($ed) + @(Tree-Sources $true) + @("-out:`"" + (Join-Path $tmp "ed.dll").Replace("\", "/") + "`"")
$n += Run-Csc "editor" $ed
if ($n -gt 0) { Write-Host "EDITOR COMPILE FAILED: $n"; exit 1 } else { Write-Host "EDITOR COMPILE OK" }
