param([switch]$NoRefresh)
# Brings the Unity editor to the foreground and sends Ctrl+R (refresh + recompile), which also
# makes the editor tick so .utmp bridge commands are read. Restores the window only if minimised.
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class WakeUnity {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
}
"@
$p = Get-Process Unity -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 -and ($_.MainWindowTitle -like "HooliganManager_Version2*" -or $_.MainWindowTitle -like "*Unity 6*") } | Select-Object -First 1
if (-not $p) { Write-Output "Unity editor window not found (busy?)"; exit 0 }
if ([WakeUnity]::IsIconic($p.MainWindowHandle)) { [WakeUnity]::ShowWindow($p.MainWindowHandle, 3) | Out-Null }
[WakeUnity]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
Start-Sleep -Milliseconds 400
if (-not $NoRefresh) {
  [WakeUnity]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero)   # Ctrl down
  [WakeUnity]::keybd_event(0x52, 0, 0, [UIntPtr]::Zero)   # R down
  [WakeUnity]::keybd_event(0x52, 0, 2, [UIntPtr]::Zero)   # R up
  [WakeUnity]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)   # Ctrl up
}
Write-Output ("Woke " + $p.MainWindowTitle)
