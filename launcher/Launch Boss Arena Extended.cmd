@echo off
setlocal DisableDelayedExpansion
rem NIGHTREIGN Boss Arena Extended launcher.
rem Runs Launch.ps1 with the Windows PowerShell 5.1 that is part of Windows.
%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Launch.ps1"
if errorlevel 1 pause
