@echo off
if not defined AMD_HEADERS exit /b 1
if not defined VCToolsInstallDir (
  for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do call "%%i\VC\Auxiliary\Build\vcvars64.bat" >nul
)
cl /nologo /EHsc /std:c++17 /MT /O2 /I"%AMD_HEADERS%" Ryzen.cpp /Fe:Ryzen.exe /link /SUBSYSTEM:WINDOWS
