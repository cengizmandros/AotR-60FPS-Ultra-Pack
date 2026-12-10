@echo off
chcp 65001 >nul
title Age of the Ring - 60+ FPS Optimizer Uninstaller
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\install.ps1" -Uninstall
pause
