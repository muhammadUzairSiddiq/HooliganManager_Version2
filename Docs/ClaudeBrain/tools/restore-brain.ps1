# On a new machine / fresh clone: puts Docs/ClaudeBrain/memory into Claude's memory folder for this repo path.
$repo  = (Resolve-Path "$PSScriptRoot/../../..").Path
$key   = ($repo -replace '[^A-Za-z0-9]', '-')
$mem   = Join-Path $env:USERPROFILE ".claude/projects/$key/memory"
New-Item -ItemType Directory -Force $mem | Out-Null
Copy-Item (Join-Path $repo 'Docs/ClaudeBrain/memory/*.md') $mem -Force
Write-Output "Claude memory restored to $mem ($((Get-ChildItem $mem -Filter *.md).Count) files)"
