param(
    [Parameter(Mandatory = $true)]
    [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
if (Test-Path -LiteralPath $output) {
    throw "Choose a new output directory: $output"
}

foreach ($app in @('MiniAV.Cli', 'MiniAV.Wpf')) {
    $appOutput = Join-Path $output $app
    $appProject = Join-Path $root "src/$app/$app.csproj"
    dotnet publish $appProject --configuration Release --runtime win-x64 --self-contained false --output $appOutput
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $app" }
    $workerProject = Join-Path $root 'src/MiniAV.ClamAV.Worker/MiniAV.ClamAV.Worker.csproj'
    dotnet publish $workerProject --configuration Release --runtime win-x64 --self-contained false --output (Join-Path $appOutput 'ClamAV.Worker')
    if ($LASTEXITCODE -ne 0) { throw "Worker publish failed for $app" }

    $signatureDirectory = Join-Path $appOutput 'signatures'
    New-Item -ItemType Directory -Path $signatureDirectory | Out-Null
    Copy-Item -LiteralPath (Join-Path $root 'signatures/demo-hashes.json') -Destination $signatureDirectory
}
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $output
