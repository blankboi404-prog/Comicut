param([string]$DotnetPath = 'dotnet', [switch]$KeepWork)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$localSdk = Join-Path $root '.build/sdk10/sdk/dotnet.exe'
if ($DotnetPath -eq 'dotnet' -and (Test-Path $localSdk)) { $DotnetPath = $localSdk }
$dotnetExe = (Get-Command $DotnetPath).Source
$artifacts = Join-Path $root 'artifacts'
$work = Join-Path $artifacts ('package-' + [Guid]::NewGuid().ToString('N'))
$payload = Join-Path $work 'payload'
$publish = Join-Path $work 'publish'
[System.IO.Directory]::CreateDirectory($payload) | Out-Null
$env:DOTNET_CLI_HOME = Join-Path $root '.build/dotnet'
$env:NUGET_PACKAGES = Join-Path $root '.build/nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
& $dotnetExe publish (Join-Path $root 'ComicCut.App/ComicCut.App.csproj') -c Release -r win-x64 --self-contained false -o $publish -p:UseSharedCompilation=false --nologo
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
Copy-Item (Join-Path $publish '*') $payload -Recurse

# Bundle the installed .NET 10 desktop runtime for a private, per-user install.
$dotnetRoot = Split-Path $dotnetExe
$version = Get-ChildItem (Join-Path $dotnetRoot 'shared/Microsoft.WindowsDesktop.App') -Directory |
    Where-Object { $_.Name -match '^10\.0\.\d+$' } |
    Sort-Object { [Version]$_.Name } -Descending | Select-Object -First 1 -ExpandProperty Name
if (!$version) { throw '.NET 10 Windows Desktop runtime is required to package the installer.' }
foreach ($relative in @("shared/Microsoft.NETCore.App/$version", "shared/Microsoft.WindowsDesktop.App/$version", "host/fxr/$version")) {
    $target = Join-Path (Join-Path $payload 'runtime') $relative
    [System.IO.Directory]::CreateDirectory((Split-Path $target)) | Out-Null
    Copy-Item (Join-Path $dotnetRoot $relative) $target -Recurse
}
foreach ($file in @('dotnet.exe', 'LICENSE.txt', 'ThirdPartyNotices.txt')) {
    Copy-Item (Join-Path $dotnetRoot $file) (Join-Path $payload 'runtime')
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$icon = Join-Path $root 'ComicCut.App/Assets/ComicCut.ico'
$references = @('/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.IO.Compression.dll', '/r:Microsoft.CSharp.dll')
$common = @('/nologo', '/target:winexe', '/optimize+', '/codepage:65001', "/win32icon:$icon") + $references
& $compiler @common "/out:$(Join-Path $payload 'ComicCutLauncher.exe')" (Join-Path $root 'installer/Launcher.cs')
if ($LASTEXITCODE -ne 0) { throw 'Launcher compilation failed.' }
& $compiler @common '/define:UNINSTALLER' "/out:$(Join-Path $payload 'Uninstall.exe')" (Join-Path $root 'installer/Bootstrap.cs')
if ($LASTEXITCODE -ne 0) { throw 'Uninstaller compilation failed.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $work 'Payload.zip'
[System.IO.Compression.ZipFile]::CreateFromDirectory($payload, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
$setup = Join-Path $artifacts 'ComicCutSetup.exe'
& $compiler @common "/resource:$zip,ComicCut.Payload.zip" "/out:$setup" (Join-Path $root 'installer/Bootstrap.cs')
if ($LASTEXITCODE -ne 0) { throw 'Setup compilation failed.' }
Write-Host "Installer created at $setup"
if (!$KeepWork) {
    $resolvedWork = (Resolve-Path $work).Path
    $artifactRoot = (Resolve-Path $artifacts).Path + [System.IO.Path]::DirectorySeparatorChar
    if (!$resolvedWork.StartsWith($artifactRoot + 'package-', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Unexpected package working directory.'
    }
    Remove-Item -LiteralPath $resolvedWork -Recurse -Force
}
