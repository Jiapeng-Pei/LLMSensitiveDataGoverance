param([Parameter(Mandatory)][string]$DeploymentPath)

$ErrorActionPreference = "Stop"
$project = Join-Path (Split-Path -Parent $PSScriptRoot) "CLI\LLMSensitiveDataGoverance.CLI.csproj"
dotnet publish $project -c Release -o $DeploymentPath
if ($LASTEXITCODE -ne 0) { throw "Local CLI publish failed." }
Write-Output "Published the local reference CLI. Production identity and Purview protection are not configured."
