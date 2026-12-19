# Installs the cursor and the click-dot helper for the current user.
$ErrorActionPreference = 'Stop'

# stop a previous run so its exe isn't locked while copying
Get-Process ClickDots -ErrorAction SilentlyContinue | Stop-Process -Force

$dest = Join-Path $env:LOCALAPPDATA 'ConfettiCursor'
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'cursor.cur') $dest -Force
Copy-Item (Join-Path $PSScriptRoot 'ClickDots.exe') $dest -Force

# set the Windows arrow cursor to ours and apply it
$key = 'HKCU:\Control Panel\Cursors'
Set-ItemProperty -Path $key -Name '(default)' -Value 'Confetti'
Set-ItemProperty -Path $key -Name 'Arrow' -Value (Join-Path $dest 'cursor.cur')
if (-not ('Native.User32' -as [type])) {
  Add-Type -Namespace Native -Name User32 -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfoW(uint action, uint param, IntPtr vparam, uint winini);'
}
[Native.User32]::SystemParametersInfoW(0x57, 0, [IntPtr]::Zero, 0) | Out-Null

# start the click-dot helper with Windows
$link = Join-Path ([Environment]::GetFolderPath('Startup')) 'ConfettiCursor.lnk'
$ws = New-Object -ComObject WScript.Shell
$sc = $ws.CreateShortcut($link)
$sc.TargetPath = Join-Path $dest 'ClickDots.exe'
$sc.WorkingDirectory = $dest
$sc.WindowStyle = 7
$sc.Save()

# start it now
Start-Process (Join-Path $dest 'ClickDots.exe')
