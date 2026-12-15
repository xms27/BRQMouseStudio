$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $projectRoot 'src\BRQMouseStudio\BRQMouseStudio.csproj'
$iss = Join-Path $projectRoot 'installer\BRQMouseStudio.iss'
$publish = Join-Path $projectRoot 'src\BRQMouseStudio\bin\Release\net8.0-windows\win-x64\publish'
$artifacts = Join-Path $projectRoot 'artifacts\installer'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Install the .NET 8 SDK for Windows x64 first: https://dotnet.microsoft.com/download/dotnet/8.0'
}
$compiler = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $compiler) { throw 'Install Inno Setup 7 or 6 from https://jrsoftware.org/isdl.php first.' }

Write-Host 'Publishing self-contained Windows x64 application...'
dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
$exe = Join-Path $publish 'BRQMouseStudio.exe'
if (-not (Test-Path $exe)) { throw "Expected app was not produced: $exe" }
Write-Host "Standalone app: $exe"
Write-Host 'Compiling the installer...'
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
& $compiler $iss
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed with exit code $LASTEXITCODE" }
Write-Host "Installer ready in $artifacts"
