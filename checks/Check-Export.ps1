param([string]$ProjectPath = (Join-Path $PSScriptRoot '..\CeremonialBeast.csproj'))

$ErrorActionPreference = 'Stop'
$projectFile = (Resolve-Path -LiteralPath $ProjectPath).Path
$checkDirectory = Join-Path ([IO.Path]::GetTempPath()) ('CeremonialBeast-export-check-' + [Guid]::NewGuid().ToString('N'))
$checkModsPath = Join-Path $checkDirectory 'mods'
$modDirectory = Join-Path $checkModsPath 'CeremonialBeast'
New-Item -ItemType Directory -Path $modDirectory -Force | Out-Null
$packPath = Join-Path $modDirectory 'CeremonialBeast.pck'
$pendingPath = Join-Path $modDirectory 'CeremonialBeast.pending.pck'
[IO.File]::WriteAllText($packPath, 'existing pack must survive a failed export')
$dllPath = Join-Path $modDirectory 'CeremonialBeast.dll'
[IO.File]::WriteAllText($dllPath, 'existing assembly must survive builds and failed exports')
$originalPackHash = (Get-FileHash -LiteralPath $packPath).Hash
$originalDllHash = (Get-FileHash -LiteralPath $dllPath).Hash

$buildLog = Join-Path $checkDirectory 'build.log'
& dotnet build $projectFile -c Release "-p:ModsPath=$checkModsPath" --nologo *> $buildLog
if ($LASTEXITCODE -ne 0) { throw "Build failed. See $buildLog" }
if ((Get-FileHash -LiteralPath $dllPath).Hash -ne $originalDllHash) { throw 'Build replaced the installed DLL.' }
Write-Output 'PASS ordinary build preserves the installed assembly'

foreach ($exitCode in @(17, 0)) {
    $exporterPath = Join-Path $checkDirectory ('export-' + $exitCode + '.cmd')
    [IO.File]::WriteAllText($exporterPath, "@exit /b $exitCode`r`n", [Text.Encoding]::ASCII)
    [IO.File]::WriteAllText($pendingPath, 'stale pending output must not count as success')
    $logPath = Join-Path $checkDirectory ('export-' + $exitCode + '.log')
    & dotnet publish $projectFile -c Release --no-build "-p:GodotPath=$exporterPath" "-p:ModsPath=$checkModsPath" --nologo *> $logPath
    if ($LASTEXITCODE -eq 0) { throw "Invalid exporter was accepted (exit $exitCode). See $logPath" }
    if ((Get-FileHash -LiteralPath $packPath).Hash -ne $originalPackHash -or
        (Get-FileHash -LiteralPath $dllPath).Hash -ne $originalDllHash) { throw 'Failed export replaced installed files.' }
    if (Test-Path -LiteralPath $pendingPath) { throw 'Stale pending pack was not removed before export.' }
    Write-Output "PASS export exit=$exitCode without fresh PCK fails and preserves the existing pack"
}
$discoveryPath = Join-Path (Split-Path -Parent $projectFile) 'Sts2PathDiscovery.props'
$fixturePath = Join-Path $checkDirectory 'paths.proj'
$customModsPath = Join-Path $checkDirectory 'custom mods'
$customDataPath = Join-Path $checkDirectory 'custom data'
$fixture = [xml]'<Project><PropertyGroup><ModsPath /><Sts2DataDir /></PropertyGroup><Import /></Project>'
$fixture.SelectSingleNode('/Project/PropertyGroup/ModsPath').InnerText = [string]$customModsPath
$fixture.SelectSingleNode('/Project/PropertyGroup/Sts2DataDir').InnerText = [string]$customDataPath
$fixture.SelectSingleNode('/Project/Import').SetAttribute('Project', $discoveryPath)
$fixture.Save($fixturePath)
$properties = & dotnet msbuild $fixturePath -getProperty:ModsPath,Sts2DataDir -nologo | ConvertFrom-Json
if ($LASTEXITCODE -ne 0 -or $properties.Properties.ModsPath -ne $customModsPath -or $properties.Properties.Sts2DataDir -ne $customDataPath) {
    throw 'Path discovery overwrote explicitly configured local paths.'
}
Write-Output 'PASS path discovery preserves local ModsPath and Sts2DataDir overrides'
Write-Output "4/4 build checks passed. Logs: $checkDirectory"
