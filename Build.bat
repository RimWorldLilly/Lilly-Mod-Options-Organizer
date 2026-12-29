@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
    echo .NET SDK 10 is required.
    exit /b 1
)
dotnet --list-sdks | findstr /r "^10\." >nul
if errorlevel 1 (
    echo .NET SDK 10 is required. Install the SDK, not only the runtime.
    exit /b 1
)
set "GAME_ROOT=%~dp0..\.."
set "FRAMEWORK_DLL=%~dp0..\Lilly-Framework\Assemblies\Lilly.Framework.dll"
set "HARMONY_DLL=%GAME_ROOT%\..\..\workshop\content\294100\2009463077\1.7\Assemblies\0Harmony.dll"
if not exist "%GAME_ROOT%\Assembly-CSharp.dll" (
    echo Missing RimWorld Assembly-CSharp.dll: "%GAME_ROOT%\Assembly-CSharp.dll"
    exit /b 1
)
if not exist "%GAME_ROOT%\UnityStubs.dll" (
    echo Missing RimWorld UnityStubs.dll: "%GAME_ROOT%\UnityStubs.dll"
    exit /b 1
)
if not exist "%HARMONY_DLL%" (
    echo Missing Harmony reference: "%HARMONY_DLL%"
    exit /b 1
)
if not exist "%FRAMEWORK_DLL%" (
    echo Missing Lilly.Framework.dll: "%FRAMEWORK_DLL%"
    exit /b 1
)
dotnet build "%~dp0Source\Lilly.ModOptionsOrganizer.csproj" --configuration Release --nologo ^
  "-p:GameRoot=%GAME_ROOT%" "-p:HarmonyPath=%HARMONY_DLL%" ^
  "-p:FrameworkPath=%FRAMEWORK_DLL%" "-p:OutputPath=%~dp0Assemblies\"
if errorlevel 1 exit /b %errorlevel%
if not exist "%~dp0Assemblies\Lilly.ModOptionsOrganizer.dll" exit /b 1
echo Build completed: Assemblies\Lilly.ModOptionsOrganizer.dll
exit /b 0