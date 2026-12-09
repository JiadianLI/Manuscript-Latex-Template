# Rebuild the Windows desktop executable from this source folder.
param([string]$Output = (Join-Path $PSScriptRoot '..\..\Manuscript Desk.exe'))
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$refs = @('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object {
    '/reference:' + (Join-Path $framework ('WPF\' + $_ + '.dll'))
}
# Windows SDK metadata binds the built-in Windows.Data.Pdf API at build time.
# The published app loads that API from Windows itself.
$kits = [Microsoft.Win32.Registry]::GetValue('HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows Kits\Installed Roots','KitsRoot10',$null)
if (-not $kits) { $kits = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10' }
$metadata = Get-ChildItem -LiteralPath (Join-Path $kits 'UnionMetadata') -Filter 'Windows.winmd' -File -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.Directory.Name -match '^\d+\.\d+\.\d+\.\d+$' } |
    Sort-Object { [version]$_.Directory.Name } -Descending | Select-Object -First 1
if (-not $metadata) { throw 'Install the Windows 10 or 11 SDK to rebuild the desktop app.' }
$pdfRefs = @('/reference:' + $metadata.FullName)
foreach ($name in 'System.Runtime','System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime') {
    $pdfRefs += '/reference:' + (Join-Path $framework ($name + '.dll'))
}
$appFolder = Join-Path (Split-Path ([IO.Path]::GetFullPath($Output))) 'App'
[IO.Directory]::CreateDirectory($appFolder) | Out-Null
& $compiler /nologo /optimize+ /platform:x64 /target:exe /codepage:65001 @pdfRefs ("/out:" + (Join-Path $appFolder 'PdfRenderer.exe')) (Join-Path $PSScriptRoot 'renderer\PdfRenderer.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$sourceFiles = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object FullName
& $compiler /nologo /optimize+ /target:winexe /platform:x64 /codepage:65001 "/out:$Output" @refs /reference:System.Xaml.dll /reference:System.Xml.Linq.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll ("/resource:" + (Join-Path $PSScriptRoot 'Shell.xaml') + ",Shell.xaml") ("/win32icon:" + (Join-Path $PSScriptRoot 'desk.ico')) ("/win32manifest:" + (Join-Path $PSScriptRoot 'desk.manifest')) @sourceFiles
exit $LASTEXITCODE
