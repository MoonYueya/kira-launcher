# Re-apply the VI icon to Larp\bin\larp.exe after it is rebuilt.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path (Split-Path -Parent $root) 'Larp\bin\larp.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "larp.exe not found: $exe" }
if (Get-Process -Name larp, larp-diagnostics -ErrorAction SilentlyContinue) {
    throw 'A larp instance is running. Exit the game first.'
}
$ico = Join-Path $root 'assets\vi-original.ico'
& (Join-Path $PSScriptRoot 'IconTool.exe') set $exe $ico
Write-Host ('SHA-256: ' + (Get-FileHash -Algorithm SHA256 -LiteralPath $exe).Hash)
