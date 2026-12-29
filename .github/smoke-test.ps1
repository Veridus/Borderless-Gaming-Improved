# Starts the published app with settings from version 9.6.0 and checks that it applies a favorite to a real window.
param([Parameter(Mandatory)][string]$App, [Parameter(Mandatory)][string]$Config, [Parameter(Mandatory)][string]$Screenshot)
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Win {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetStyle(IntPtr h, int index);
}
'@

$data = "$env:APPDATA\Andrew Sampson\Borderless Gaming"
New-Item -ItemType Directory -Force $data | Out-Null
Copy-Item $Config "$data\config.bin" -Force

$notepad = Start-Process notepad -PassThru
$bg = Start-Process $App -PassThru
try {
  $want = '112,60 800x450'
  $got = ''
  foreach ($i in 1..30) {
    Start-Sleep 1
    if ($bg.HasExited) { throw "The app exited with code $($bg.ExitCode)" }
    $notepad.Refresh(); $bg.Refresh()
    $r = New-Object Win+RECT
    [void][Win]::GetWindowRect($notepad.MainWindowHandle, [ref]$r)
    $got = "$($r.L),$($r.T) $($r.R - $r.L)x$($r.B - $r.T)"
    if ($got -eq $want) { break }
  }
  Start-Sleep 2

  $bounds = [System.Windows.Forms.SystemInformation]::VirtualScreen
  $bmp = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
  [System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
  $bmp.Save($Screenshot)

  "App window: '$($bg.MainWindowTitle)'"
  "Notepad window: $got"
  if ($bg.MainWindowTitle -notlike 'Borderless Gaming 9.*') { throw "Unexpected window title '$($bg.MainWindowTitle)'" }
  if ($got -ne $want) { throw "Notepad is at $got, expected $want" }
  $style = [Win]::GetStyle($notepad.MainWindowHandle, -16).ToInt64()
  if (($style -band 0xC00000) -eq 0xC00000) { throw 'Notepad still has its title bar' }
  if (Test-Path "$data\config.bin.bak") { throw 'The old settings could not be read' }
}
finally {
  Stop-Process -Id $bg.Id, $notepad.Id -Force -ErrorAction SilentlyContinue
}
