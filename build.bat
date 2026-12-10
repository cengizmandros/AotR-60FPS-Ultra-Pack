@echo off
setlocal
cd /d "%~dp0"
if not exist "bin" mkdir "bin"

set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] .NET Framework 4 csc.exe not found at %CSC%
    exit /b 1
)

echo Building AotR_60FPS.exe from source...
"%CSC%" /nologo /optimize+ /target:winexe /platform:x86 /win32manifest:"src\app.manifest" /out:"bin\AotR_60FPS.exe" "src\AotR_60FPS.cs"
if errorlevel 1 (
    echo [ERROR] Build failed!
    exit /b 1
)
echo [OK] Built bin\AotR_60FPS.exe successfully!
