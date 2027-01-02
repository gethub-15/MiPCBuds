param([switch]$TestBuild,[switch]$Batch,[switch]$Artwork)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$ErrorActionPreference='Stop'
if(!(Test-Path ..\dist-camera)){New-Item -ItemType Directory -Path ..\dist-camera | Out-Null}
$lib='C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7\Facades'
$fx="C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$meta="$env:windir\System32\WinMetadata"
$refs=@("System.Runtime","System.Runtime.InteropServices.WindowsRuntime","System.Runtime.InteropServices","System.Collections","System.Threading.Tasks","System.ObjectModel","System.Runtime.Extensions","System.IO") | ForEach-Object { if (Test-Path "$lib\$_.dll"){"/r:$lib\$_.dll"} }
$refs+=@('Windows.Devices','Windows.Foundation','Windows.Storage','Windows.Networking','Windows.System','Windows.ApplicationModel','Windows.Security')|ForEach-Object {"/r:$meta\$_.winmd"}
$refs+="/r:$fx\System.Runtime.WindowsRuntime.dll"


$refs+=@('WindowsBase','PresentationFramework','PresentationCore','UIAutomationClient','UIAutomationTypes') | ForEach-Object {"/r:$fx\WPF\$_.dll"}
$refs+="/r:$fx\System.Xaml.dll"
if((Get-FileHash -LiteralPath .\Mono.Cecil.dll).Hash -ne "E122AE63817EE1175C0D275BA2B36386D6D3BFA118E0371EFBCA5E65591A05B6"){throw "Unexpected Mono.Cecil build"}
$files=@("/reference:Mono.Cecil.dll","/resource:Mono.Cecil.dll,Mono.Cecil.dll","/resource:Mono.Cecil-LICENSE.txt,Mono.Cecil-LICENSE.txt","/resource:Catalog.json,Catalog.json","/resource:Mark.xaml,Mark.xaml","/resource:Art.xaml,Art.xaml","/resource:Closed.xaml,Closed.xaml","/resource:Studio.xaml,Studio.xaml")
$manifest='app.manifest'
if(!$Artwork){
 foreach($name in "find","reset","linking","linkon"){
  $files+="/resource:Demo\$name.gif,Demo.$name.gif"
 }
}
if($Artwork){
 $manifest='..\QA\test.manifest'
 $files+=@("/define:TEST","/main:ArtMaker","/target:exe","/out:..\QA\ArtMaker.exe","ArtMaker.cs")
}elseif($Batch){
 $manifest='..\QA\test.manifest'
 $files+=@("/define:TEST","/main:Batch","/target:exe","/out:..\QA\Batch.exe","..\QA\Batch.cs")
}elseif($TestBuild){
 & "$fx\csc.exe" /nologo /optimize+ /codepage:65001 /target:library /out:..\QA\PopupModelFixture.dll ..\QA\PopupModelFixture.cs
 if($LASTEXITCODE -ne 0){throw "Fixture compilation failed."}
 $files+="/resource:..\QA\PopupModelFixture.dll,PopupModelFixture.dll"
 $manifest='..\QA\test.manifest'
 $files+=@("/define:TEST","/main:Check","/target:exe","/out:..\QA\Check.exe","..\QA\Check.cs")
}else{
 $files+=@("/win32icon:App.ico","/target:winexe","/out:..\dist-camera\MiBudsStudio-v1.3.exe")
}
& "$fx\csc.exe" /nologo /optimize+ /codepage:65001 /platform:x64 "/win32manifest:$manifest" /reference:System.IO.Compression.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /resource:Octicons-LICENSE.txt,Octicons-LICENSE.txt /reference:System.Drawing.dll @refs @files Core.cs Studio.cs StartupWindow.cs ManagerExit.cs TrayExit.cs ScanChime.cs Flow.cs Profiles.cs Health.cs Camera.cs CameraUI.cs ConnectionSettings.cs Extras.cs Updates.cs Locations.cs Dialogs.cs Snapshots.cs SnapshotUI.cs DeviceViews.cs Animation.cs FrameReader.cs Editor.cs Catalog.cs NativeConfig.cs ReleaseLookup.cs PopupTitle.cs
if($LASTEXITCODE -ne 0){throw "Compiler failed."}




if(!$Artwork -and !$Batch -and !$TestBuild){
 $exe=Get-Item '..\dist-camera\MiBudsStudio-v1.3.exe'
 $digest=(Get-FileHash -LiteralPath $exe.FullName -Algorithm SHA256).Hash
 Set-Content -LiteralPath ($exe.FullName+'.sha256') -Value ($digest+'  '+$exe.Name) -Encoding Ascii
}
