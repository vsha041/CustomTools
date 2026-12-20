$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $out = Join-Path $PSScriptRoot 'artifacts\TextSearchV2-win-x64'
    dotnet publish Desktop/TextSearchV2.csproj -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o $out
    if ($LASTEXITCODE -ne 0) { throw 'Publishing failed.' }
    & (Join-Path $PSScriptRoot 'Package.ps1')
} finally {
    Pop-Location
}
