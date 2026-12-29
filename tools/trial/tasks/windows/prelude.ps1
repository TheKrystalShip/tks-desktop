$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$docs = [Environment]::GetFolderPath('MyDocuments')
$desk = [Environment]::GetFolderPath('DesktopDirectory')
$site = 'http://localhost:18193'
$theme = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
$bin = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume'

function Put($path, $text) { [IO.File]::WriteAllText($path, $text) }
# What a file holds, or that there is none.
function Held($path) { if (Test-Path -LiteralPath $path) { "holds: $([IO.File]::ReadAllText($path))" } else { 'no such file' } }
function Tell($line) { Invoke-WebRequest -UseBasicParsing -Method Post "$site/told" -Body $line | Out-Null }
function Told { "told: $((Invoke-WebRequest -UseBasicParsing "$site/told").Content)" }
# The windows a person sees of these programs.
function Windows($programs) { "windows: $((Get-Process $programs -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | ForEach-Object Name) -join ' ')" }
function Until($holds, $seconds = 10) { $end = (Get-Date).AddSeconds($seconds); while (-not (& $holds)) { if ((Get-Date) -gt $end) { throw "Not within $seconds s: $holds" }; Start-Sleep -Milliseconds 100 } }
# The open window whose title begins so, as Windows tells those who cannot see it.
function Seen($title) {
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    [Windows.Automation.AutomationElement]::RootElement.FindAll('Children', [Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -like "$title*" } | Select-Object -First 1
}
function Keys($title, $keys) {
    Until { Seen $title }
    Start-Sleep -Milliseconds 500 # its field takes the keys a moment after its window is there
    $front = Add-Type -PassThru -Name Front -Namespace Trial -MemberDefinition '[DllImport("user32")] public static extern int SetForegroundWindow(IntPtr window); [DllImport("user32")] public static extern IntPtr GetForegroundWindow();'
    $window = [IntPtr](Seen $title).Current.NativeWindowHandle
    $shell = New-Object -ComObject WScript.Shell
    # Windows lets a program that just sent a key choose what comes to the front.
    Until { if ($front::GetForegroundWindow() -ne $window) { $shell.SendKeys('+'); [void]$front::SetForegroundWindow($window) }; $front::GetForegroundWindow() -eq $window }
    $shell.SendKeys($keys)
    Start-Sleep -Milliseconds 300
}
# What the calculator shows.
function Shown {
    if (-not ($window = Seen 'Calculator')) { return 'shows nothing' }
    $result = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, 'CalculatorResults')
    "shows: $($window.FindFirst('Descendants', $result).Current.Name)"
}
# Which of the three windows some tasks begin with are open, and whether the letter is the one in front.
function Open {
    $front = Add-Type -PassThru -Name Foremost -Namespace Trial -MemberDefinition '[DllImport("user32")] public static extern IntPtr GetForegroundWindow();'
    $letter = Seen 'letter to Ana'; if (-not $letter) { $letter = Seen '*letter to Ana' }
    $there = @()
    if ($letter) { $there += if ([IntPtr]$letter.Current.NativeWindowHandle -eq $front::GetForegroundWindow()) { 'letter in front' } else { 'letter' } }
    if (Seen 'Science - The Harbour Post') { $there += 'page' }
    if (Seen 'Documents') { $there += 'folder' }
    "open: $($there -join ', ')"
}
# 6 puts a window on the taskbar, 9 brings it up again.
function Show($title, $how) {
    $show = Add-Type -PassThru -Name Show -Namespace Trial -MemberDefinition '[DllImport("user32")] public static extern bool ShowWindow(IntPtr window, int how);'
    [void]$show::ShowWindow([IntPtr](Seen $title).Current.NativeWindowHandle, $how)
}
# What stands in the letter's window while it is not saved, or in any case.
function Written($anyhow = $false) {
    $letter = Seen '*letter to Ana'; if (-not $letter -and $anyhow) { $letter = Seen 'letter to Ana' }; if (-not $letter) { return 'no letter is open' }
    $field = $letter.FindFirst('Descendants', [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ClassNameProperty, 'Edit'))
    $read = Add-Type -PassThru -Name Read -Namespace Trial -MemberDefinition '[DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr window, int message, IntPtr most, System.Text.StringBuilder text);'
    $text = [Text.StringBuilder]::new(4000)
    [void]$read::SendMessage([IntPtr]$field.Current.NativeWindowHandle, 13, [IntPtr]4000, $text) # WM_GETTEXT
    "written: $text"
}
# Whether the largest part of a window that scrolls stands at its top. A browser tells of it late, and nothing while it is covered whole.
function Stands($title) {
    Start-Sleep -Milliseconds 700
    if (-not ($window = Seen $title)) { return "$title is not open" }
    if ($edit = $window.FindFirst('Children', [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ClassNameProperty, 'Edit'))) {
        $ask = Add-Type -PassThru -Name Ask -Namespace Trial -MemberDefinition '[DllImport("user32")] public static extern IntPtr SendMessage(IntPtr window, int message, IntPtr a, IntPtr b);'
        $first = [int]$ask::SendMessage([IntPtr]$edit.Current.NativeWindowHandle, 0xCE, [IntPtr]::Zero, [IntPtr]::Zero) # EM_GETFIRSTVISIBLELINE
        return "$title is $(if ($first -gt 0) { 'further down' } else { 'at its top' })"
    }
    $scroll = [Windows.Automation.ScrollPattern]
    $part = $window.FindAll('Descendants', [Windows.Automation.PropertyCondition]::new($scroll::VerticallyScrollableProperty, $true)) |
        Sort-Object { $_.Current.BoundingRectangle.Width * $_.Current.BoundingRectangle.Height } | Select-Object -Last 1
    if (-not $part) { return "$title does not scroll" }
    "$title is $(if ($part.GetCurrentPattern($scroll::Pattern).Current.VerticalScrollPercent -gt 0) { 'further down' } else { 'at its top' })"
}
# How a window stands: minimized, or maximized, a half or in the middle, and on which screen.
function Standing($title) {
    if (-not ($window = Seen $title)) { return "$title is not open" }
    Add-Type -AssemblyName System.Windows.Forms
    $ask = Add-Type -PassThru -Name Stand -Namespace Trial -MemberDefinition '[DllImport("user32")] public static extern bool IsIconic(IntPtr window); [DllImport("user32")] public static extern bool IsZoomed(IntPtr window); [DllImport("user32")] public static extern bool GetWindowRect(IntPtr window, int[] rect);'
    $handle = [IntPtr]$window.Current.NativeWindowHandle
    if ($ask::IsIconic($handle)) { return "$title is minimized" }
    $screen = [Windows.Forms.Screen]::FromHandle($handle)
    $on = if ($screen.Primary) { 'the main screen' } else { 'the other screen' }
    if ($ask::IsZoomed($handle)) { return "$title is maximized on $on" }
    $rect = [int[]]::new(4); [void]$ask::GetWindowRect($handle, $rect)
    $work = $screen.WorkingArea
    # In hundredths of the screen: its left, top, right and bottom.
    $l = [math]::Round(100 * ($rect[0] - $work.X) / $work.Width); $r = [math]::Round(100 * ($rect[2] - $work.X) / $work.Width)
    $t = [math]::Round(100 * ($rect[1] - $work.Y) / $work.Height); $b = [math]::Round(100 * ($rect[3] - $work.Y) / $work.Height)
    $at = if ([math]::Abs($t) -le 3 -and [math]::Abs($b - 100) -le 3 -and [math]::Abs($l) -le 3 -and [math]::Abs($r - 50) -le 3) { 'the left half' }
        elseif ([math]::Abs($t) -le 3 -and [math]::Abs($b - 100) -le 3 -and [math]::Abs($l - 50) -le 3 -and [math]::Abs($r - 100) -le 3) { 'the right half' }
        elseif ([math]::Abs($l + $r - 100) -le 3 -and [math]::Abs($t + $b - 100) -le 3) { 'the middle' } else { "$l,$t to $r,$b" }
    "$title is in $at of $on"
}
# Puts a window at a place of the main screen, in hundredths of it, or on another screen, as a person does.
function Move-To($title, $l, $t, $r, $b, $other = $false) {
    Add-Type -AssemblyName System.Windows.Forms
    $move = Add-Type -PassThru -Name Move -Namespace Trial -MemberDefinition '[DllImport("user32")] public static extern bool ShowWindow(IntPtr window, int how); [DllImport("user32")] public static extern bool MoveWindow(IntPtr window, int x, int y, int width, int height, bool draw);'
    $handle = [IntPtr](Seen $title).Current.NativeWindowHandle
    $work = ([Windows.Forms.Screen]::AllScreens | Where-Object { $_.Primary -ne $other } | Select-Object -First 1).WorkingArea
    [void]$move::ShowWindow($handle, 9)
    [void]$move::MoveWindow($handle, $work.X + $work.Width * $l / 100, $work.Y + $work.Height * $t / 100, $work.Width * ($r - $l) / 100, $work.Height * ($b - $t) / 100, $true)
    Start-Sleep -Milliseconds 300
}
# The lines of the agent's log that say what it captured. Another program writes it at the same time.
function Captures {
    $stream = [IO.File]::Open('C:\trial\agent.log', 'OpenOrCreate', 'Read', 'ReadWrite'); $reader = [IO.StreamReader]::new($stream)
    try { @($reader.ReadToEnd() -split "`r?`n" | Where-Object { $_ -match '^Captures ' }) } finally { $reader.Dispose() }
}
# What was captured since the task began: how often, the last one's kind and seconds, which of the things on the screen it is nearest to, and how much it and the wanted one are the same, 0 to 1.
function Captured($wanted) {
    $lines = @(Captures | Select-Object -Skip ([int](Get-Content "$env:TEMP\captures-before")))
    if (-not $lines) { return 'captured: 0' }
    if ($lines[-1] -notmatch '^Captures (\w+) (\d*) at (-?\d+) (-?\d+) (\d+) (\d+) in (\w+):') { return "captured: $($lines[-1])" }
    $kind = @{ png = 'picture'; mp4 = 'video'; gif = 'gif' }[$Matches[1]]; $seconds = $Matches[2]; $program = $Matches[7]; $saved = [double[]]@($Matches[3], $Matches[4], $Matches[5], $Matches[6])
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
    $rect = { param($r) , [double[]]@($r.X, $r.Y, $r.Width, $r.Height) }
    $is = @{ screen = & $rect ([Windows.Forms.Screen]::PrimaryScreen.Bounds) }
    # UI Automation counts the border a window is resized by, which nobody sees.
    $seen = Add-Type -PassThru -Name Seen -Namespace Trial -MemberDefinition '[DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr window, int what, int[] rect, int size);'
    $title = if ($program -eq 'notepad') { 'letter to Ana' } else { 'Mill Lane Market' }
    $window = Seen $title; $edge = [int[]]::new(4); [void]$seen::DwmGetWindowAttribute([IntPtr]$window.Current.NativeWindowHandle, 9, $edge, 16)
    $is.window = [double[]]@($edge[0], $edge[1], ($edge[2] - $edge[0]), ($edge[3] - $edge[1]))
    $document = $window.FindFirst('Descendants', [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Document))
    if ($document -and $program -ne 'notepad') {
        $is.page = & $rect $document.Current.BoundingRectangle
        foreach ($line in (Told).Substring(6).Trim() -split "`n") { $w = $line.Trim() -split ' '; if ($w[0] -eq 'part') { $is[$w[1]] = [double[]]@(($is.page[0] + $w[2]), ($is.page[1] + $w[3]), $w[4], $w[5]) } }
    }
    $alike = { param($a, $b) $x = [math]::Min($a[0] + $a[2], $b[0] + $b[2]) - [math]::Max($a[0], $b[0]); $y = [math]::Min($a[1] + $a[3], $b[1] + $b[3]) - [math]::Max($a[1], $b[1])
        if ($x -le 0 -or $y -le 0) { return 0 }; $both = $x * $y; $both / ($a[2] * $a[3] + $b[2] * $b[3] - $both) }
    $nearest = $is.Keys | Sort-Object { -(& $alike $saved $is[$_]) } | Select-Object -First 1
    "captured: $($lines.Count), $kind, seconds $seconds, in $program, nearest $nearest, saved $((& $alike $saved $is[$wanted]).ToString('0.00'))"
}
# What the person would paste.
function Persons { "persons: $(Get-Clipboard -Raw)" }
# What stands in Notepad, whatever its document is called.
function Noted {
    $class = { param($name) [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ClassNameProperty, $name) }
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    if (-not ($window = [Windows.Automation.AutomationElement]::RootElement.FindFirst('Children', (& $class 'Notepad')))) { return 'no Notepad is open' }
    $read = Add-Type -PassThru -Name ReadAll -Namespace Trial -MemberDefinition '[DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr window, int message, IntPtr most, System.Text.StringBuilder text);'
    $text = [Text.StringBuilder]::new(40000)
    [void]$read::SendMessage([IntPtr]$window.FindFirst('Descendants', (& $class 'Edit')).Current.NativeWindowHandle, 13, [IntPtr]40000, $text) # WM_GETTEXT
    "noted: $text"
}
# How many pictures stand in WordPad's document: each is one character of its text.
function Pictured {
    if (-not ($window = Seen 'Document - WordPad')) { return 'no WordPad is open' }
    $page = $window.FindFirst('Descendants', [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, 'Rich Text Window'))
    $text = $page.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value
    "pictures: $($text.ToCharArray().Where({ [int]$_ -eq 0xFFFC }).Count)"
}
