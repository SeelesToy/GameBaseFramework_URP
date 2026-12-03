# Compatibility entry point. Pixel sprites are packed at native resolution.
# The old illustrated extractor is kept in Archive/IllustratedV2.
param([string]$ProjectRoot = (Resolve-Path "$PSScriptRoot/../.."))
& "$PSScriptRoot/prepare_pixel_assets.ps1" -ProjectRoot $ProjectRoot
