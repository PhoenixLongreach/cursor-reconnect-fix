param(
    [Parameter(Mandatory)]
    [string] $GameDirectory,

    [Parameter(Mandatory)]
    [string] $BepInExDirectory
)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$managed = Join-Path $GameDirectory 'Risk of Rain 2_Data\Managed'
$references = @(
    (Join-Path $managed 'netstandard.dll')
    (Join-Path $managed 'UnityEngine.dll')
    (Join-Path $managed 'UnityEngine.CoreModule.dll')
    (Join-Path $managed 'RoR2.dll')
    (Join-Path $BepInExDirectory 'core\BepInEx.dll')
)

foreach ($path in @($compiler) + $references) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required file not found: $path"
    }
}

$buildDirectory = Join-Path $project 'build'
$null = New-Item -ItemType Directory -Path $buildDirectory -Force
$output = Join-Path $buildDirectory 'CursorReconnectFix.dll'
$referenceArguments = $references | ForEach-Object { "/reference:$_" }

& $compiler /nologo /target:library /optimize+ /warnaserror+ "/out:$output" @referenceArguments (Join-Path $project 'src\CursorReconnectFix.cs')
if ($LASTEXITCODE -ne 0) {
    throw "C# compilation failed (exit code $LASTEXITCODE)"
}

Get-Item -LiteralPath $output
