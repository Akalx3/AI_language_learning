$ErrorActionPreference='Stop'
$framework='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$target=Join-Path $PSScriptRoot '..\outputs\Chirp'
$src=Join-Path $PSScriptRoot src
$exe=Join-Path $target TestChirp.exe
$refs=@("System.Net.Http.dll","System.Web.Extensions.dll","$framework\WPF\WindowsBase.dll","$framework\WPF\PresentationCore.dll","$framework\WPF\PresentationFramework.dll","System.Xaml.dll","$target\sherpa-onnx.dll")
$files=@('Engine','Speech','Data','App','Panels','Repeat','Integration') | ForEach-Object {Join-Path $src "$_.cs"}
. (Join-Path $PSScriptRoot 'references.ps1')
$inc=$refs | ForEach-Object {"/r:$_"}
& "$framework\csc.exe" /nologo /platform:x64 /target:winexe /main:Chirp.Probe /optimize+ /codepage:65001 "/out:$exe" "/resource:$src\Main.xaml,Main.xaml" @inc @files
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
$screen=Join-Path $PSScriptRoot 'check'
New-Item -ItemType Directory -Force -Path $screen | Out-Null
$p=Start-Process -FilePath $exe -ArgumentList "`"$screen`"" -WindowStyle Hidden -PassThru -Wait
Get-Content "$screen\integration.log"
Move-Item -LiteralPath $exe -Destination "$PSScriptRoot\TestChirp.exe" -Force
exit $p.ExitCode
