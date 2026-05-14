@echo off
powershell -ExecutionPolicy Bypass -File "%~dp0scripts\Ensure-DockerNetwork.ps1" %*
