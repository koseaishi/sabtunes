<#
.SYNOPSIS
    Builds the Sabtunes installer.

.DESCRIPTION
    Publishes the app with its own copy of .NET, packs it together with the uninstaller, and builds the setup program
    around that. Run tools\Get-BassLibraries.ps1 first. The result contains the BASS libraries and, if they were
    downloaded, the tagging models: mind their licenses before passing it on.

.PARAMETER Destination
    The folder that gets "Sabtunes Setup.exe". The desktop by default.
#>
[CmdletBinding()]
param([string]$Destination = [Environment]::GetFolderPath('Desktop'))

$ErrorActionPreference = 'Stop'

$source = Join-Path $PSScriptRoot '..\src'
$setupProject = Join-Path $source 'Sabtunes.Setup\Sabtunes.Setup.csproj'
$work = Join-Path ([System.IO.Path]::GetTempPath()) ("sabtunes-setup-" + [guid]::NewGuid().ToString('N'))
$app = Join-Path $work 'app'
$payload = Join-Path $work 'payload.zip'

function Invoke-DotNet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($args[0]) failed." }
}

New-Item -ItemType Directory $work | Out-Null
try {
    # Setup.exe is the same program as the uninstaller, only with a payload. A build does not notice that the payload
    # changed, hence --no-incremental.
    Invoke-DotNet build $setupProject -c Release --no-incremental -v q -o (Join-Path $work 'uninstaller')
    if ((Get-Item (Join-Path $work 'uninstaller\Sabtunes Setup.exe')).Length -gt 5MB) { throw 'The uninstaller contains a payload.' }
    Invoke-DotNet publish (Join-Path $source 'Sabtunes.App\Sabtunes.App.csproj') -c Release -v q -o $app --self-contained true `
        -p:SatelliteResourceLanguages=en -p:DebugType=none
    Copy-Item (Join-Path $work 'uninstaller\Sabtunes Setup.exe') (Join-Path $app 'Uninstall Sabtunes.exe')

    # Compress-Archive of Windows PowerShell writes backslashes into the archive.
    & "$env:SystemRoot\System32\tar.exe" -a -c -f $payload -C $app .
    if ($LASTEXITCODE -ne 0) { throw 'Packing the app failed.' }

    Invoke-DotNet build $setupProject -c Release --no-incremental -v q -o (Join-Path $work 'setup') "-p:PayloadPath=$payload"
    Copy-Item (Join-Path $work 'setup\Sabtunes Setup.exe') $Destination -Force
}
finally {
    Remove-Item $work -Recurse -Force
}

$result = Get-Item (Join-Path $Destination 'Sabtunes Setup.exe')
Write-Host ("{0} ({1:N0} MB)" -f $result.FullName, ($result.Length / 1MB))
