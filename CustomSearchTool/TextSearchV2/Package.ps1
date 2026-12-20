$ErrorActionPreference = 'Stop'
$out = Join-Path $PSScriptRoot 'artifacts\TextSearchV2-win-x64'
$config = Get-Content -LiteralPath (Join-Path $out 'TextSearchV2.runtimeconfig.json') -Raw | ConvertFrom-Json
$assets = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Desktop\obj\project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
$licenses = Join-Path $out 'licenses'
New-Item -ItemType Directory -Path $licenses -Force | Out-Null
foreach ($framework in $config.runtimeOptions.includedFrameworks) {
    $package = "$($framework.name).Runtime.win-x64\$($framework.version)"
    $dir = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ $package } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (!$dir) { throw "Missing runtime package $package" }
    $license = Get-ChildItem -LiteralPath $dir -File -Filter 'LICENSE*' | Select-Object -First 1
    Copy-Item -LiteralPath $license.FullName -Destination (Join-Path $licenses "$($framework.name)-LICENSE.txt")
    $notices = Join-Path $dir 'THIRD-PARTY-NOTICES.TXT'
    if (Test-Path -LiteralPath $notices) {
        Copy-Item -LiteralPath $notices -Destination (Join-Path $licenses "$($framework.name)-NOTICES.txt")
    }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'AvalonEdit-LICENSE.txt') -Destination $licenses
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md') -Destination $out
$zip = "$out.zip"
$stream = [IO.File]::Create($zip)
try {
    [IO.Compression.ZipFile]::CreateFromDirectory($out, $stream, [IO.Compression.CompressionLevel]::Optimal, $true)
} finally {
    $stream.Dispose()
}
Get-FileHash -LiteralPath $zip | Format-List
