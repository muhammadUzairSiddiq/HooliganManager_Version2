# Copies Claude's live memory and session notes for this repo into Docs/ClaudeBrain (run from anywhere).
$repo  = (Resolve-Path "$PSScriptRoot/../../..").Path
$brain = Join-Path $repo 'Docs/ClaudeBrain'
$key   = ($repo -replace '[^A-Za-z0-9]', '-')
$mem   = Join-Path $env:USERPROFILE ".claude/projects/$key/memory"
if (Test-Path $mem) {
  New-Item -ItemType Directory -Force (Join-Path $brain 'memory') | Out-Null
  Copy-Item "$mem/*.md" (Join-Path $brain 'memory') -Force
  Write-Output "memory synced from $mem"
} else { Write-Output "no live memory at $mem" }
# Session-note groups: session-notes/map.txt lines "<folder-id>=<name>"
$notesRoot = Get-ChildItem "$env:LOCALAPPDATA/Claude-Data/*/side-session-notes" -Directory -ErrorAction SilentlyContinue | Select-Object -First 1
$map = Join-Path $brain 'session-notes/map.txt'
if ($notesRoot -and (Test-Path $map)) {
  foreach ($line in Get-Content $map) {
    if ($line -match '^\s*([^=#\s]+)\s*=\s*(\S+)') {
      $src = Join-Path $notesRoot.FullName $Matches[1]
      $dst = Join-Path $brain ("session-notes/" + $Matches[2])
      if (Test-Path $src) { New-Item -ItemType Directory -Force $dst | Out-Null; Copy-Item "$src/*" $dst -Recurse -Force; Write-Output "notes synced: $($Matches[2])" }
    }
  }
}
