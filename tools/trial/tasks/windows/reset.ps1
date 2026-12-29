# Every task finds an empty desktop, three files in Documents and Windows in its light colours, and File Explorer shows no folder of
# an earlier task among those used lately. The recycle bin is empty and has its room. A browser that is killed asks about it when it starts again, so it is closed first.
$browser = Get-Process msedge -ErrorAction SilentlyContinue
$browser | Where-Object { $_.MainWindowHandle -ne 0 } | ForEach-Object { [void]$_.CloseMainWindow() }
if ($browser) { Start-Sleep -Milliseconds 1200 }
Get-Process msedge, notepad, wordpad, mspaint, SystemSettings, Calculator, CalculatorApp, ApplicationFrameHost -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
(New-Object -ComObject Shell.Application).Windows() | ForEach-Object { $_.Quit() }
# Windows' questions about a file it cannot recycle or paste outlive the window they were asked in.
if ((Seen 'Delete F') -or (Seen '*Interrupted Action')) { Stop-Process -Name explorer -Force; Until { Get-Process explorer -ErrorAction SilentlyContinue } }
$explorer = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer'
Set-ItemProperty $explorer ShowFrequent 0 -Type DWord
Set-ItemProperty $explorer ShowRecent 0 -Type DWord
Get-ChildItem -LiteralPath $docs, $desk | Where-Object Name -ne 'desktop.ini' | Remove-Item -Recurse -Force
Put "$docs\budget-2026.txt" "Rent 640`r`nFood 310`r`n"
Put "$docs\letter to Ana.txt" "Dear Ana,`r`nThe keys are under the mat."
Put "$docs\boiler warranty.txt" "Valid until March 2031."
Get-ChildItem $bin | ForEach-Object { Set-ItemProperty $_.PSPath MaxCapacity 5324 -Type DWord; Set-ItemProperty $_.PSPath NukeOnDelete 0 -Type DWord }
Clear-RecycleBin -Force -ErrorAction SilentlyContinue
Set-ItemProperty $theme AppsUseLightTheme 1
Set-ItemProperty $theme SystemUsesLightTheme 1
Tell 'reset'
@(Captures).Count | Set-Content "$env:TEMP\captures-before"
$pictures, $videos = [Environment]::GetFolderPath('MyPictures'), [Environment]::GetFolderPath('MyVideos')
Get-ChildItem -LiteralPath $pictures, $videos -File | Where-Object Name -ne 'desktop.ini' | Remove-Item -Force
