$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/BRQFileSentinel/BRQFileSentinel.csproj'
$tests = Join-Path $root 'src/BRQFileSentinel.Tests/BRQFileSentinel.Tests.csproj'
$iss = Join-Path $root 'installer/BRQFileSentinel.iss'

Write-Host 'Running BRQ File Sentinel unit tests...'
dotnet test $tests -c Release
if ($LASTEXITCODE -ne 0) { throw "Tests failed: $LASTEXITCODE" }

Write-Host 'Publishing the least-privilege Windows x64 application...'
dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
if ($LASTEXITCODE -ne 0) { throw "Publish failed: $LASTEXITCODE" }

$candidates = @(
  "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
  "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
  "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
  "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
)
$compiler = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $compiler) { throw 'Inno Setup 6 or 7 is required.' }
& $compiler $iss
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed: $LASTEXITCODE" }
Write-Host 'Installer build completed. Unless code-signing secrets were provided by the release workflow, this installer is unsigned.'
