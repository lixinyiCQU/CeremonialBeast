$ErrorActionPreference = 'Stop'
& python (Join-Path $PSScriptRoot 'check_assets.py')
if ($LASTEXITCODE -ne 0) { throw 'Localization/asset checks failed.' }

foreach ($project in @('BeastAnimationChecks.csproj', 'CardChecks/CardChecks.csproj', 'HookChecks/HookChecks.csproj', 'PatchChecks/PatchChecks.csproj')) {
    & dotnet run --project (Join-Path $PSScriptRoot $project) -c Release
    if ($LASTEXITCODE -ne 0) { throw "Checks failed: $project" }
}
& (Join-Path $PSScriptRoot 'Check-Export.ps1')
Write-Output 'PASS repository checks'
