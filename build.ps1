# Builds TheGreatSchism.exe and prints its SHA-256.
# Needs the .NET SDK 8 or newer (https://dotnet.microsoft.com/download).
# With the same SDK the result is byte-for-byte identical in any folder.
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$out = Join-Path $PSScriptRoot 'dist'
dotnet build (Join-Path $PSScriptRoot 'src\TheGreatSchism.csproj') -c Release --nologo -v q --no-incremental
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'src\bin\Release\net48\TheGreatSchism.exe') $out -Force
Get-FileHash (Join-Path $out 'TheGreatSchism.exe') -Algorithm SHA256 | Format-List Hash, Path
