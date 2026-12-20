# Builds one PlainPaste.exe in the artifacts folder.
#   .\Publish.ps1                  Small exe; the computer needs the .NET 10 Desktop Runtime.
#   .\Publish.ps1 -SelfContained   Large exe with .NET inside; runs on any 64-bit Windows 10 or 11.
param([switch] $SelfContained)

$ErrorActionPreference = 'Stop'
$name = if ($SelfContained) { 'PlainPaste-win-x64-self-contained' } else { 'PlainPaste-win-x64' }
$out = Join-Path $PSScriptRoot "artifacts\$name"
$options = @(
    '-c', 'Release', '-r', 'win-x64', '-o', $out
    '-p:PublishSingleFile=true', '-p:DebugType=None'
    if ($SelfContained) {
        '--self-contained', 'true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true'
    } else {
        '--self-contained', 'false'
    }
)
dotnet publish (Join-Path $PSScriptRoot 'src\PlainPaste\PlainPaste.csproj') @options
if ($LASTEXITCODE -ne 0) { throw 'Publishing failed. If PlainPaste is running, close it first.' }
Get-ChildItem $out
