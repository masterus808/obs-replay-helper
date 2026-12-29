@echo off
setlocal
set "REPLAY_SETUP_DIR=%~dp0"
powershell.exe -NoLogo -NoProfile -STA -Command "$ErrorActionPreference='Stop'; Add-Type -LiteralPath (Join-Path $env:REPLAY_SETUP_DIR 'ReplaySetup.cs') -ReferencedAssemblies System.Windows.Forms,System.Drawing; [ReplaySetup]::Launch($env:REPLAY_SETUP_DIR)"
if errorlevel 1 (
  echo Setup could not start. Follow the manual steps in README.txt.
  pause
)
