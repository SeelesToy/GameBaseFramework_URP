#requires -Version 7.0
[CmdletBinding()]
param(
    [string] $AssetStem,
    [string[]] $RequiredAnimations = @('idle','walk','attack_01','attack_02','attack_03','attack_combo','defend','defend_loop','dodge','skill_cast','knockdown','down_loop','getup','knockback','pickup','use_item'),
    [string] $ReportPath
)
$ErrorActionPreference = 'Stop'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
if (-not $AssetStem) {
    $AssetStem = Join-Path $repositoryRoot 'Client\Assets\GameMain\Res\Character\LittleRedHood\LittleRedHood'
}
if (-not $ReportPath) { $ReportPath = Join-Path $PSScriptRoot 'Validation\runtime-report.json' }
$runtimeRoot = Join-Path $repositoryRoot 'Client\Assets\Spine\Runtime\spine-csharp'
# Spine ships separate color adapters. The standalone C# build uses ColorOther.
$runtimeSources = @(Get-ChildItem -LiteralPath $runtimeRoot -Filter '*.cs' -Recurse |
    Where-Object Name -NotIn @('ColorMono.cs', 'ColorUnity.cs') | ForEach-Object FullName)
if (-not ('LittleRedHoodValidation.Validator' -as [type])) {
    Add-Type -Path ($runtimeSources + (Join-Path $PSScriptRoot 'ValidateSpine.cs')) -IgnoreWarnings -WarningAction SilentlyContinue
}
$report = [LittleRedHoodValidation.Validator]::Run([IO.Path]::GetFullPath($AssetStem), $RequiredAnimations)
$reportDirectory = [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($ReportPath))
[IO.Directory]::CreateDirectory($reportDirectory) | Out-Null
$report | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $ReportPath -Encoding utf8
$posePath = Join-Path $reportDirectory 'sampled-poses.json'
[LittleRedHoodValidation.Validator]::LastPoseExport | ConvertTo-Json -Depth 14 -Compress | Set-Content -LiteralPath $posePath -Encoding utf8
$report | Select-Object passed, skeletonVersion, boneCount, slotCount, regionCount, sampledFrames
if (-not $report.passed) { throw ($report.errors -join [Environment]::NewLine) }
Write-Output ('Report: ' + [IO.Path]::GetFullPath($ReportPath))
