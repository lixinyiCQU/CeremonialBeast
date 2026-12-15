param(
    [string]$GodotPath,
    [string]$ReferencePath,
    [ValidateSet('Right', 'Left')][string]$Facing = 'Right',
    [string]$Animation = 'plow',
    [ValidateRange(0.05, 15)][double]$Time = 1,
    [switch]$ShieldOnly,
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$repositoryPath = Split-Path -Parent $PSScriptRoot
$moddingPath = Split-Path -Parent $repositoryPath
if (!$GodotPath) {
    $GodotPath = Join-Path $moddingPath '2-STS2 Mod Tools\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
}
if (!$ReferencePath) {
    $ReferencePath = Join-Path $moddingPath '3-STS2 Resource&SRC'
}
if (!$OutputDirectory) {
    $OutputDirectory = Join-Path ([IO.Path]::GetTempPath()) ('CeremonialBeast-ChargePreview-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
}
$GodotPath = (Resolve-Path -LiteralPath $GodotPath).Path
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $OutputDirectory) {
    throw 'OutputDirectory must be a new directory; existing files are never overwritten.'
}
$utf8NoBom = New-Object Text.UTF8Encoding($false)
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
foreach ($relativePath in @('CeremonialBeast\scenes\vfx\charge_shield.tscn', 'CeremonialBeast\shaders\charge_shield.gdshader', 'checks\preview_charge.gd')) {
    $destinationPath = Join-Path $OutputDirectory $relativePath
    New-Item -ItemType Directory -Path (Split-Path -Parent $destinationPath) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $repositoryPath $relativePath) -Destination $destinationPath
}
if (!$ShieldOnly) {
    New-Item -ItemType Directory -Path (Join-Path $OutputDirectory 'addons'), (Join-Path $OutputDirectory 'animations\monsters\ceremonial_beast') -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $ReferencePath 'addons\spine') -Destination (Join-Path $OutputDirectory 'addons\spine') -Recurse
    foreach ($name in @('ceremonial_beast.skel', 'ceremonial_beast.atlas', 'ceremonial_beast.png', 'ceremonial_beast_skel_data.tres')) {
        Copy-Item -LiteralPath (Join-Path $ReferencePath ('animations\monsters\ceremonial_beast\' + $name)) -Destination (Join-Path $OutputDirectory 'animations\monsters\ceremonial_beast')
    }
    New-Item -ItemType Directory -Path (Join-Path $OutputDirectory '.godot') -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $OutputDirectory '.godot\extension_list.cfg'), "res://addons/spine/spine_godot_extension.gdextension`n", $utf8NoBom)
}
$projectText = @'
config_version=5
[application]
config/name="Ceremonial Beast Charge Preview"
[display]
window/size/viewport_width=1280
window/size/viewport_height=720
[rendering]
renderer/rendering_method="gl_compatibility"
environment/defaults/default_clear_color=Color(0.055,0.065,0.09,1)
'@
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'project.godot'), $projectText, $utf8NoBom)

function Invoke-PreviewGodot([string[]]$Arguments, [string]$LogName) {
    $logPath = Join-Path $OutputDirectory $LogName
    $processArguments = @('--path', ('"' + $OutputDirectory + '"'), '--log-file', ('"' + $logPath + '"')) + $Arguments
    $previewProcess = Start-Process -FilePath $GodotPath -ArgumentList $processArguments -WindowStyle Hidden -PassThru
    if (!$previewProcess.WaitForExit(60000)) {
        Stop-Process -Id $previewProcess.Id
        throw "Godot exceeded 60 seconds. See $logPath"
    }
    if ($previewProcess.ExitCode -ne 0) {
        throw "Godot exited with $($previewProcess.ExitCode). See $logPath"
    }
}

# The GDScript loads the source PNG into the runtime cache; no editor import or game is run.
$invariantTime = $Time.ToString([Globalization.CultureInfo]::InvariantCulture)
$renderArguments = @('--rendering-method', 'gl_compatibility', '--rendering-driver', 'opengl3', '--script', 'res://checks/preview_charge.gd', '--', ('--animation=' + $Animation), ('--time=' + $invariantTime), ('--facing=' + $Facing))
if ($ShieldOnly) { $renderArguments += '--shield-only' }
Invoke-PreviewGodot $renderArguments 'render.log'
$imagePath = Join-Path $OutputDirectory 'charge-preview.png'
if (!(Test-Path -LiteralPath $imagePath)) { throw "Godot produced no image. See $OutputDirectory\render.log" }
Write-Output $imagePath
