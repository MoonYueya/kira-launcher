# Builds Kira-Launcher.exe with the .NET Framework 4.8 WPF compiler.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$out = Join-Path $root 'Kira-Launcher.exe'
$ico = Join-Path $root 'assets\vi-original.ico'
$manifest = Join-Path $root 'app.manifest'
$xaml = Join-Path $root 'src\Ui.xaml'

$refs = @(
    (Join-Path $fw 'WPF\PresentationFramework.dll'),
    (Join-Path $fw 'WPF\PresentationCore.dll'),
    (Join-Path $fw 'WPF\WindowsBase.dll'),
    (Join-Path $fw 'System.Xaml.dll'),
    (Join-Path $fw 'System.dll'),
    (Join-Path $fw 'System.Core.dll'),
    (Join-Path $fw 'System.Xml.dll'),
    (Join-Path $fw 'System.Drawing.dll'),
    (Join-Path $fw 'System.Windows.Forms.dll'),
    (Join-Path $fw 'System.Web.Extensions.dll'),
    (Join-Path $fw 'System.IO.Compression.dll'),
    (Join-Path $fw 'System.IO.Compression.FileSystem.dll'),
    (Join-Path $fw 'System.Management.dll')
)

$refArgs = @()
foreach ($r in $refs) { $refArgs += ('/reference:' + $r) }
$srcs = Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName }

$cscArgs = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001',
    ('/out:' + $out),
    ('/win32manifest:' + $manifest),
    ('/resource:' + $xaml + ',Ui.xaml')
)
if (Test-Path $ico) { $cscArgs += ('/win32icon:' + $ico) }
$cscArgs += $refArgs + $srcs

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    Write-Host "BUILD FAILED ($LASTEXITCODE)"
    exit $LASTEXITCODE
}
$f = Get-Item $out
Write-Host ("BUILD OK  {0}  {1:N0} bytes" -f $f.Name, $f.Length)
