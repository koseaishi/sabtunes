<#
.SYNOPSIS
    Downloads the x64 BASS libraries Sabtunes needs into lib\bass.

.DESCRIPTION
    BASS (https://www.un4seen.com) is free for non-commercial use but is not redistributed in this
    repository. Run this once after cloning; the build copies lib\bass\*.dll next to Sabtunes.exe.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$packages = @('bass24', 'bassmix24', 'bassflac24', 'bassopus24', 'basswv24', 'bassape24', 'bassalac24', 'basswasapi24', 'bassasio14')
$target = Join-Path $PSScriptRoot '..\lib\bass'
$work = Join-Path ([System.IO.Path]::GetTempPath()) ("sabtunes-bass-" + [guid]::NewGuid().ToString('N'))

New-Item -ItemType Directory -Force $target | Out-Null
New-Item -ItemType Directory -Force $work | Out-Null

try {
    foreach ($package in $packages) {
        $zip = Join-Path $work "$package.zip"
        $extracted = Join-Path $work $package

        Write-Host "Downloading $package..."
        Invoke-WebRequest "https://www.un4seen.com/files/$package.zip" -OutFile $zip -UseBasicParsing
        Expand-Archive $zip $extracted -Force

        Get-ChildItem (Join-Path $extracted 'x64') -Filter *.dll |
            Copy-Item -Destination $target -Force
    }
}
finally {
    Remove-Item $work -Recurse -Force
}

Get-ChildItem $target -Filter *.dll | ForEach-Object { Write-Host "  $($_.Name)" }
Write-Host "BASS libraries are in $((Resolve-Path $target).Path)"
