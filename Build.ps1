$ErrorActionPreference = 'Stop'

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The 64-bit .NET Framework C# compiler was not found.'
}

$sourceDirectory = Join-Path $PSScriptRoot 'src'
$assetDirectory = Join-Path $PSScriptRoot 'assets'
$binaryDirectory = Join-Path $PSScriptRoot 'bin'
$null = New-Item -ItemType Directory -Path $binaryDirectory -Force

$targets = @(
    @{
        File = 'Idle Outpost - Daily.exe'
        Entry = 'IdleOutpostDailyApp'
        Assets = 'daily'
        Sources = @(
            'IdleOutpostWindow.cs', 'IdleOutpostVisual.cs', 'IdleOutpostInteraction.cs', 'IdleOutpostAnchors.cs',
            'IdleOutpostDaily.cs', 'IdleOutpostDailyApp.cs', 'IdleOutpostDailyKeys.cs', 'IdleOutpostDailyPets.cs',
            'IdleOutpostPetCards.cs', 'IdleOutpostFarm.cs', 'IdleOutpostFarmApp.cs', 'IdleOutpostBeds.cs',
            'IdleOutpostFarmCycle.cs', 'IdleOutpostFarmRoutine.cs'
        )
    },
    @{
        File = 'Idle Outpost - Farm Skip.exe'
        Entry = 'IdleOutpostFarmApp'
        Assets = 'farm'
        Sources = @(
            'IdleOutpostWindow.cs', 'IdleOutpostVisual.cs', 'IdleOutpostFarm.cs', 'IdleOutpostFarmRoutine.cs',
            'IdleOutpostFarmCycle.cs', 'IdleOutpostBeds.cs', 'IdleOutpostAnchors.cs', 'IdleOutpostInteraction.cs',
            'IdleOutpostFarmApp.cs'
        )
    },
    @{
        File = 'Idle Outpost - Pet Cards.exe'
        Entry = 'IdleOutpostPetCardsApp'
        Assets = 'pet-cards'
        Sources = @(
            'IdleOutpostPetCards.cs', 'IdleOutpostAnchors.cs', 'IdleOutpostVisual.cs', 'IdleOutpostWindow.cs',
            'IdleOutpostPetCardsApp.cs'
        )
    }
)

foreach ($target in $targets) {
    $resourceFolder = Join-Path $assetDirectory $target.Assets
    $resources = @(Get-ChildItem -LiteralPath $resourceFolder -File -Filter '*.png' | Sort-Object Name |
        ForEach-Object { '/resource:{0},{1}.jpg' -f $_.FullName, $_.BaseName })
    if ($resources.Count -eq 0) {
        throw ('No screen references found in ' + $resourceFolder)
    }
    $sources = $target.Sources | ForEach-Object { Join-Path $sourceDirectory $_ }
    $binary = Join-Path $binaryDirectory $target.File

    & $compiler '/nologo' '/codepage:65001' '/langversion:5' '/optimize+' '/platform:x64' '/target:winexe' `
        '/reference:System.Drawing.dll' '/reference:System.Windows.Forms.dll' ('/main:' + $target.Entry) `
        ('/out:' + $binary) @resources @sources
    if ($LASTEXITCODE -ne 0) {
        throw ('Build failed for ' + $target.File)
    }
    Write-Output $binary
}
