@echo off
chcp 65001 >nul
title Age of the Ring - 60+ FPS ^& Ultra Optimizer Setup
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\install.ps1"
pause
