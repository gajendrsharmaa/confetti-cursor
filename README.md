# Confetti Cursor

![Confetti Cursor](demo.gif)

White arrow cursor for Windows 10/11 with 8 bright dots that burst out on every left click.

## Install

Open PowerShell in this folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

The cursor switches immediately, the dots start right away, and both come back after reboot. Everything installs per-user into `%LOCALAPPDATA%\ConfettiCursor` — no admin rights needed.

Requirements: Windows 10/11 (64-bit), nothing else to install.

If Windows shows a SmartScreen prompt for `ClickDots.exe`, click **More info → Run anyway**.
