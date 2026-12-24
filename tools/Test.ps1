param([string]$DotnetPath = 'dotnet', [Parameter(ValueFromRemainingArguments=$true)][string[]]$TestArgs)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$localSdk = Join-Path $root '.build/sdk10/sdk/dotnet.exe'
if ($DotnetPath -eq 'dotnet' -and (Test-Path $localSdk)) { $DotnetPath = $localSdk }
$DotnetPath = (Get-Command $DotnetPath).Source
$env:DOTNET_ROOT = Split-Path $DotnetPath
$env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
$env:DOTNET_CLI_HOME = Join-Path $root '.build/dotnet'
$env:NUGET_PACKAGES = Join-Path $root '.build/nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
& $DotnetPath build (Join-Path $root 'ComicCut.Tests') -c Release -p:UseSharedCompilation=false --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$test = Join-Path $root 'ComicCut.Tests/bin/Release/net10.0-windows/ComicCut.Tests.exe'
& $test @TestArgs
exit $LASTEXITCODE
