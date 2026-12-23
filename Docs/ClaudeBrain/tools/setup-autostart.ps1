# Starts the Claude desktop app and the Unity project automatically when Windows signs in,
# so the scheduled auto-resume task keeps running after a restart. Run once per PC from a normal PowerShell.
$startup = [Environment]::GetFolderPath('Startup')
$shell = New-Object -ComObject WScript.Shell

$app = Get-StartApps | Where-Object { $_.Name -eq 'Claude' } | Select-Object -First 1
if ($null -eq $app) { Write-Host 'Claude app not found in Start menu apps'; exit 1 }
$lnk = $shell.CreateShortcut((Join-Path $startup 'Claude.lnk'))
$lnk.TargetPath = "$env:WINDIR\explorer.exe"
$lnk.Arguments = "shell:AppsFolder\$($app.AppID)"
$lnk.Save()
Write-Host "Claude autostart: $($app.AppID)"

# Unity needs a signed-in Unity Hub for its licence; without it the editor hangs on "Opening project...".
$hubApp = Get-StartApps | Where-Object { $_.Name -eq 'Unity Hub' } | Select-Object -First 1
if ($null -ne $hubApp) {
    $h = $shell.CreateShortcut((Join-Path $startup 'Unity Hub.lnk'))
    $h.TargetPath = "$env:WINDIR\explorer.exe"
    $h.Arguments = "shell:AppsFolder\$($hubApp.AppID)"
    $h.Save()
    Write-Host "Unity Hub autostart: $($hubApp.AppID)"
}

$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe'
$project = Resolve-Path (Join-Path $PSScriptRoot '..\..\..')
if (Test-Path $unity) {
    $u = $shell.CreateShortcut((Join-Path $startup 'HooliganManager Unity.lnk'))
    $u.TargetPath = $unity
    $u.Arguments = "-projectPath `"$project`""
    $u.Save()
    Write-Host "Unity autostart: $project"
}
Get-ChildItem $startup | Select-Object Name
