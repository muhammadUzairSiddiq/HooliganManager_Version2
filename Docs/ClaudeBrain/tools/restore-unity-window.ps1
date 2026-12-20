Add-Type @"
using System; using System.Runtime.InteropServices;
public static class W { [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c); [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h); }
"@
$p = Get-Process Unity | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
"iconic before: " + [W]::IsIconic($p.MainWindowHandle)
[W]::ShowWindow($p.MainWindowHandle, 3) | Out-Null
Start-Sleep -Milliseconds 500
"iconic after: " + [W]::IsIconic($p.MainWindowHandle)
