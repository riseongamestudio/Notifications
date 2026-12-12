param([switch]$Check, [string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$version = & $Dotnet --version
if ($LASTEXITCODE -ne 0 -or $version -ne '8.0.408') { throw "Generator builds require .NET SDK 8.0.408; selected '$version'." }
& $Dotnet build "$root/Core/Generator~/RiseOn.Notifications.Generator.csproj" -c Release --nologo /p:RestoreLockedMode=true /p:PathMap="$root=/_/Notifications"
if ($LASTEXITCODE -ne 0) { throw 'Generator build failed.' }
$built = "$root/Core/Generator~/bin/Release/netstandard2.0/RiseOnNotificationsGenerator.dll"
$output = "$root/Core/Analyzer/RiseOnNotificationsGenerator.dll"
if ($Check) {
    if (!(Test-Path -LiteralPath $output) -or (Get-FileHash -LiteralPath $built).Hash -ne (Get-FileHash -LiteralPath $output).Hash) { throw 'Committed generator differs from source.' }
} else { Copy-Item -LiteralPath $built -Destination $output }