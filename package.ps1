$ErrorActionPreference = 'Stop'
$manifestPath = Join-Path $PSScriptRoot 'manifest.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$buildDirectory = Join-Path $PSScriptRoot 'build'
$files = @(
    $manifestPath
    (Join-Path $PSScriptRoot 'README.md')
    (Join-Path $PSScriptRoot 'icon.png')
    (Join-Path $buildDirectory 'CursorReconnectFix.dll')
)

foreach ($path in $files) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required file not found: $path"
    }
}

$archive = Join-Path $buildDirectory ('{0}-{1}.zip' -f $manifest.name, $manifest.version_number)
Compress-Archive -LiteralPath $files -DestinationPath $archive -Force
Get-Item -LiteralPath $archive
