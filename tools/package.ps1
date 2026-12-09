$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$manifestPath = Join-Path $project 'manifest.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$buildDirectory = Join-Path $project 'build'
$iconPath = Join-Path $project 'icon.png'
$files = @(
    $manifestPath
    (Join-Path $project 'README.md')
    (Join-Path $project 'CHANGELOG.md')
    $iconPath
    (Join-Path $buildDirectory 'CursorReconnectFix.dll')
)

foreach ($path in $files) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required file not found: $path"
    }
}

Add-Type -AssemblyName System.Drawing
$icon = [Drawing.Image]::FromFile($iconPath)
try {
    if ($icon.Width -ne 256 -or $icon.Height -ne 256) {
        $staging = Join-Path $buildDirectory 'package'
        $null = New-Item -ItemType Directory -Path $staging -Force
        $packageIcon = Join-Path $staging 'icon.png'
        $thumbnail = [Drawing.Bitmap]::new(256, 256)
        $canvas = [Drawing.Graphics]::FromImage($thumbnail)
        try {
            $canvas.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
            $canvas.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::Half
            $canvas.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
            $canvas.DrawImage($icon, 0, 0, 256, 256)
            $thumbnail.Save($packageIcon, [Drawing.Imaging.ImageFormat]::Png)
        } finally {
            $canvas.Dispose()
            $thumbnail.Dispose()
        }
        $files = $files | ForEach-Object { if ($_ -eq $iconPath) { $packageIcon } else { $_ } }
    }
} finally {
    $icon.Dispose()
}

$archive = Join-Path $buildDirectory ('{0}-{1}.zip' -f $manifest.name, $manifest.version_number)
Compress-Archive -LiteralPath $files -DestinationPath $archive -Force
Get-Item -LiteralPath $archive
