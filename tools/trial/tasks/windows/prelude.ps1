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
