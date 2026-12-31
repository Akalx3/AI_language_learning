$kits=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\UnionMetadata'
$meta=Get-ChildItem -LiteralPath $kits -Directory | Where-Object {$_.Name -match '^10\.'} | Sort-Object {[version]$_.Name} -Descending | ForEach-Object {Join-Path $_.FullName 'Windows.winmd'} | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
if(!$meta){throw '需要 Windows 10 或 11 SDK 的 UnionMetadata\Windows.winmd 才能编译日语语音模块。'}
$refs+=@("System.Runtime.dll","System.Runtime.WindowsRuntime.dll","System.Runtime.InteropServices.WindowsRuntime.dll",$meta)
$files+=Join-Path $src 'Japanese.cs'
