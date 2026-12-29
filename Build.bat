@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo ERROR: .NET SDK 10 or newer is required.
    exit /b 1
)

for /f "tokens=1 delims=." %%V in ('dotnet --version') do set "SDK_MAJOR=%%V"
if not defined SDK_MAJOR (
    echo ERROR: Could not determine the installed .NET SDK version.
    exit /b 1
)
if %SDK_MAJOR% LSS 10 (
    echo ERROR: .NET SDK 10 or newer is required to target net10.0.
    exit /b 1
)

rem Resolve paths to absolute paths before passing them to MSBuild.
for %%I in ("%~dp0..\..") do set "GAME_ROOT=%%~fI"
for %%I in ("%~dp0..\Lilly-Framework\Assemblies\Lilly.Framework.dll") do set "FRAMEWORK_DLL=%%~fI"
for %%I in ("%GAME_ROOT%\..\..\workshop\content\294100\2009463077\1.7\Assemblies\0Harmony.dll") do set "HARMONY_DLL=%%~fI"
for %%I in ("%~dp0Assemblies") do set "OUTPUT_DIR=%%~fI"

if not exist "%GAME_ROOT%\Assembly-CSharp.dll" (
    echo ERROR: Could not find "%GAME_ROOT%\Assembly-CSharp.dll".
    exit /b 1
)
if not exist "%GAME_ROOT%\UnityStubs.dll" (
    echo ERROR: Could not find "%GAME_ROOT%\UnityStubs.dll".
    exit /b 1
)
if not exist "%HARMONY_DLL%" (
    echo ERROR: Could not find "%HARMONY_DLL%".
    exit /b 1
)
if not exist "%FRAMEWORK_DLL%" (
    echo ERROR: Could not find "%FRAMEWORK_DLL%".
    echo Build Lilly-Framework first.
    exit /b 1
)

dotnet build "%~dp0Source\Lilly.ModOptionsOrganizer.csproj" --configuration Release --nologo ^
  "-p:GameRoot=%GAME_ROOT%" ^
  "-p:HarmonyPath=%HARMONY_DLL%" ^
  "-p:FrameworkPath=%FRAMEWORK_DLL%" ^
  "-p:OutputPath=%OUTPUT_DIR%\"
if errorlevel 1 exit /b %errorlevel%

if not exist "%OUTPUT_DIR%\Lilly.ModOptionsOrganizer.dll" (
    echo ERROR: Build succeeded but the expected DLL was not created.
    exit /b 1
)

echo.
echo Build succeeded: "%OUTPUT_DIR%\Lilly.ModOptionsOrganizer.dll"
exit /b 0
