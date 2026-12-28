<#
.SYNOPSIS
    Downloads the models that tell Sabtunes the styles, moods and instruments of songs into lib\tagging.

.DESCRIPTION
    The models are made by the Music Technology Group of Universitat Pompeu Fabra (https://essentia.upf.edu/models.html)
    under CC BY-NC-SA 4.0, so they are not part of this repository. They are optional: without them Sabtunes only goes by
    genres and by what it measures itself. The build copies them next to Sabtunes.exe.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$source = 'https://essentia.upf.edu/models'
$target = Join-Path $PSScriptRoot '..\lib\tagging'

# Each model, and the description that names what it knows.
$models = @(
    @{ Name = 'styles'; Path = 'feature-extractors/discogs-effnet/discogs-effnet-bsdynamic-1';
       ModelHash = 'A280825B334797CF677939DB8CD5762C0392AEDD0CA6415DBC1CD083F045E43C'
       DescriptionHash = 'A2E85B2E7372D5F8E0F35BDD6AEAE1139F101087D183D0B2FB60B0EA0F01A0FF' }
    @{ Name = 'moods'; Path = 'classification-heads/mtg_jamendo_moodtheme/mtg_jamendo_moodtheme-discogs-effnet-1';
       ModelHash = '7D6270ACAA5F4BBA4B115A0D6849ACA05ED6BD153DCB6D9DA4F6AB9F99EF10FF'
       DescriptionHash = 'D62CD90263E4D613FA7FCCE7A831E339450394794AF63685F96E065C1A896AB0' }
    @{ Name = 'instruments'; Path = 'classification-heads/mtg_jamendo_instrument/mtg_jamendo_instrument-discogs-effnet-1';
       ModelHash = '9AE2D9E763D66BD8EED654D1AC3AA171E6539CB8A0E11F3DCD53DF1428980802'
       DescriptionHash = '7D02204C6451B5615E2968EC6364BBAE3B915C886E608F05F00D3A38DC5177C4' }
)

New-Item -ItemType Directory -Force $target | Out-Null

foreach ($model in $models) {
    Write-Host "Downloading $($model.Name)..."
    foreach ($part in @(@('onnx', $model.ModelHash), @('json', $model.DescriptionHash))) {
        $extension, $expected = $part
        $file = Join-Path $target "$($model.Name).$extension"
        $download = "$file.download"
        Invoke-WebRequest "$source/$($model.Path).$extension" -OutFile $download -UseBasicParsing
        $hash = (Get-FileHash $download -Algorithm SHA256).Hash
        if ($hash -ne $expected) {
            Remove-Item $download
            throw "$($model.Name).$extension is not the expected file (SHA-256 $hash)."
        }

        Move-Item $download $file -Force
    }
}

Write-Host "The models are in $((Resolve-Path $target).Path)"
