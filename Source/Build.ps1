param([switch]$TestBuild)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$ErrorActionPreference='Stop'
if(!(Test-Path ..\dist)){New-Item -ItemType Directory -Path ..\dist | Out-Null}
$lib='C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7\Facades'
$fx="C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$meta="$env:windir\System32\WinMetadata"
$refs=@("System.Runtime","System.Runtime.InteropServices.WindowsRuntime","System.Runtime.InteropServices","System.Collections","System.Threading.Tasks","System.ObjectModel","System.Runtime.Extensions","System.IO") | ForEach-Object { if (Test-Path "$lib\$_.dll"){"/r:$lib\$_.dll"} }
$refs+=@('Windows.Devices','Windows.Foundation','Windows.Storage','Windows.Networking','Windows.System','Windows.ApplicationModel','Windows.Security')|ForEach-Object {"/r:$meta\$_.winmd"}
$refs+="/r:$fx\System.Runtime.WindowsRuntime.dll"


$refs+=@('WindowsBase','PresentationFramework','PresentationCore') | ForEach-Object {"/r:$fx\WPF\$_.dll"}
$refs+="/r:$fx\System.Xaml.dll"
$files=@("/resource:Mark.xaml,Mark.xaml","/resource:Art.xaml,Art.xaml","/resource:Closed.xaml,Closed.xaml","/resource:Studio.xaml,Studio.xaml")
if($TestBuild){
 $files+=@("/define:TEST","/main:Check","/target:exe","/out:..\QA\Check.exe","..\QA\Check.cs")
}else{
 $files+=@("/win32icon:App.ico","/target:winexe","/out:..\dist\BudsStudio-v1.0.exe")
}
& "$fx\csc.exe" /nologo /optimize+ /codepage:65001 /platform:x64 /win32manifest:app.manifest /reference:System.Web.Extensions.dll /reference:System.Drawing.dll @refs @files Core.cs Studio.cs Flow.cs
if($LASTEXITCODE -ne 0){throw "Compiler failed."}



