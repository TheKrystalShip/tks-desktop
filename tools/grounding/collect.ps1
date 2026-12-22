# Photographs real windows and writes down where Windows says each named control stands, for grounding.py to ask a model about.
# Runs in the signed-in session of the test machine: collect.ps1 <folder>. One <scene>.png of the whole screen and one
# <scene>.json (the window, and its controls with their names, kinds and places in pixels) for each scene.
param([string] $out)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class W {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
  [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
  [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32")] public static extern bool ShowWindow(IntPtr h, int how);
  [DllImport("user32")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int t, bool r);
  [DllImport("user32")] public static extern int GetSystemMetrics(int i);
  [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out R r, int s);
  [DllImport("user32")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
}
'@
[void][W]::SetThreadDpiAwarenessContext([IntPtr](-4))
New-Item -ItemType Directory -Force $out | Out-Null
$A = [System.Windows.Automation.AutomationElement]
$kinds = 'Button', 'ListItem', 'TreeItem', 'Hyperlink', 'MenuItem', 'TabItem', 'CheckBox', 'ComboBox', 'Edit', 'RadioButton', 'DataItem'

# name, what starts it, its place (x, y, width, height; none is maximized), seconds until it stands
$scenes = @(
  @('settings-home', 'ms-settings:', $null, 5), @('settings-display', 'ms-settings:display', @(500, 300, 1500, 1150), 5),
  @('settings-apps', 'ms-settings:appsfeatures', @(300, 200, 1800, 1300), 6), @('settings-privacy', 'ms-settings:privacy', $null, 5),
  @('explorer-windows', 'C:\Windows', @(600, 300, 1700, 1050), 5), @('explorer-system32', 'C:\Windows\System32', $null, 7),
  @('explorer-home', 'C:\Users\tester', @(900, 500, 1400, 900), 4), @('control-panel', 'shell:::{21EC2020-3AEA-1069-A2DD-08002B30309D}', @(400, 250, 1600, 1100), 4),
  @('calculator', 'calculator:', @(1500, 600, 520, 820), 5), @('msinfo', 'msinfo32.exe', @(500, 300, 1700, 1100), 6),
  @('edge-wikipedia', 'microsoft-edge:https://en.wikipedia.org/wiki/Barcelona', $null, 14), @('edge-hn', 'microsoft-edge:https://news.ycombinator.com', @(200, 150, 2200, 1500), 9)
)
foreach ($scene in $scenes) {
  $name, $start, $place, $wait = $scene
  try {
    [W]::keybd_event(0, 0, 2, [IntPtr]::Zero)
    Start-Process $start; Start-Sleep $wait
    $h = [W]::GetForegroundWindow()
    if ($place) { [void][W]::ShowWindow($h, 9); [void][W]::MoveWindow($h, $place[0], $place[1], $place[2], $place[3], $true) } else { [void][W]::ShowWindow($h, 3) }
    Start-Sleep 2
    $w = [W]::GetSystemMetrics(0); $t = [W]::GetSystemMetrics(1)
    $r = New-Object W+R; [void][W]::DwmGetWindowAttribute($h, 9, [ref]$r, 16)
    $L = [Math]::Max(0, $r.L); $Tp = [Math]::Max(0, $r.T); $Rt = [Math]::Min($w, $r.Rt); $Low = [Math]::Min($t, $r.B)
    $bitmap = New-Object System.Drawing.Bitmap $w, $t; $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.CopyFromScreen(0, 0, 0, 0, $bitmap.Size); $bitmap.Save("$out\$name.png"); $g.Dispose(); $bitmap.Dispose()
    $cache = New-Object System.Windows.Automation.CacheRequest
    foreach ($p in $A::NameProperty, $A::ControlTypeProperty, $A::BoundingRectangleProperty, $A::IsOffscreenProperty) { $cache.Add($p) }
    $scope = $cache.Activate()
    $root = $A::FromHandle($h)
    $all = $root.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition)
    $scope.Dispose()
    $controls = foreach ($e in $all) {
      $c = $e.Cached; $b = $c.BoundingRectangle; $kind = $c.ControlType.ProgrammaticName -replace '^ControlType\.', ''
      if ($kinds -contains $kind -and $c.Name -and -not $c.IsOffscreen -and -not $b.IsEmpty -and $b.Width -ge 8 -and $b.Height -ge 8 `
          -and $b.Left -ge $L -and $b.Top -ge $Tp -and $b.Right -le $Rt -and $b.Bottom -le $Low) {
        [pscustomobject]@{ name = $c.Name; kind = $kind; x = [int]$b.Left; y = [int]$b.Top; width = [int]$b.Width; height = [int]$b.Height }
      }
    }
    $title = $root.Current.Name
    [pscustomobject]@{ scene = $name; title = $title; window = @{ x = $L; y = $Tp; width = $Rt - $L; height = $Low - $Tp }; controls = @($controls) } |
      ConvertTo-Json -Depth 5 | Out-File "$out\$name.json" -Encoding utf8
    "$name '$title' $($Rt - $L)x$($Low - $Tp) controls $(@($controls).Count)" | Out-File "$out\log.txt" -Append -Encoding utf8
  } catch { "$name FAILED $_" | Out-File "$out\log.txt" -Append -Encoding utf8 }
}
'done' | Out-File "$out\done.txt"
