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
