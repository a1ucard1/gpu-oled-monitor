$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$meta=Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1
if(!$meta){throw 'Windows SDK required'}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /out:ApexOLED.exe "/r:$($meta.FullName)" "/r:${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades\System.Runtime.dll" "/r:$fx\System.Runtime.WindowsRuntime.dll" /r:System.Web.Extensions.dll Oled.cs
if($LASTEXITCODE){throw 'Compile failed'}
