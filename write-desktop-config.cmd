@echo off
powershell -ExecutionPolicy Bypass -File "%~dp0scripts\Write-DesktopLocalConfig.ps1" %*
