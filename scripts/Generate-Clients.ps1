#!/usr/bin/env pwsh
<#
.SYNOPSIS
  Downloads Pipedrive OpenAPI specs and regenerates Kiota C# clients for v1 and v2.
#>
[CmdletBinding()]
param(
    [switch]$SkipDownload
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$OpenApiDir = Join-Path $Root "PipedriveNet\openapi"
$GeneratedRoot = Join-Path $Root "PipedriveNet\Generated"

New-Item -ItemType Directory -Force -Path $OpenApiDir | Out-Null

if (-not $SkipDownload) {
    Write-Host "Downloading OpenAPI specs..."
    Invoke-WebRequest -Uri "https://developers.pipedrive.com/docs/api/v1/openapi.yaml" `
        -OutFile (Join-Path $OpenApiDir "openapi-v1.yaml") -UseBasicParsing
    Invoke-WebRequest -Uri "https://developers.pipedrive.com/docs/api/v1/openapi-v2.yaml" `
        -OutFile (Join-Path $OpenApiDir "openapi-v2.yaml") -UseBasicParsing
}

$kiota = Get-Command kiota -ErrorAction SilentlyContinue
if (-not $kiota) {
    Write-Host "Installing Kiota global tool..."
    dotnet tool install --global Microsoft.OpenApi.Kiota
}

Write-Host "Generating v1 client..."
kiota generate `
    -l CSharp `
    -d (Join-Path $OpenApiDir "openapi-v1.yaml") `
    -c PipedriveApiClient `
    -n PipedriveNet.Generated.V1 `
    -o (Join-Path $GeneratedRoot "V1") `
    --clean-output

Write-Host "Generating v2 client..."
kiota generate `
    -l CSharp `
    -d (Join-Path $OpenApiDir "openapi-v2.yaml") `
    -c PipedriveApiClient `
    -n PipedriveNet.Generated.V2 `
    -o (Join-Path $GeneratedRoot "V2") `
    --clean-output

Write-Host "Done. Rebuild the solution to verify."
