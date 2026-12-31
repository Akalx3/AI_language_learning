$ErrorActionPreference='Stop'
$framework='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$target=Join-Path $PSScriptRoot '..\outputs\Chirp'
$src=Join-Path $PSScriptRoot src
$exe=Join-Path $target Chirp.exe
$refs=@("System.Net.Http.dll","System.Web.Extensions.dll","$framework\WPF\WindowsBase.dll","$framework\WPF\PresentationCore.dll","$framework\WPF\PresentationFramework.dll","System.Xaml.dll","$target\sherpa-onnx.dll")
$files=@('Engine','Speech','Data','App','Panels','Repeat') | ForEach-Object {Join-Path $src "$_.cs"}
. (Join-Path $PSScriptRoot 'references.ps1')
$inc=$refs | ForEach-Object {"/r:$_"}
if(Test-Path -LiteralPath "$src\Chirp.ico"){$inc+="/win32icon:$src\Chirp.ico"}
& "$framework\csc.exe" /nologo /platform:x64 /target:winexe /optimize+ /codepage:65001 "/out:$exe" "/resource:$src\Main.xaml,Main.xaml" @inc @files
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
$screen=Join-Path $PSScriptRoot 'check'
New-Item -ItemType Directory -Force -Path $screen | Out-Null
$p=Start-Process -FilePath $exe -ArgumentList "--preview `"$screen`"" -WindowStyle Hidden -PassThru -Wait
if($p.ExitCode -ne 0){Get-Content "$screen\ui-error.txt"; exit 1}
"UI preview and local journal roundtrip passed"
