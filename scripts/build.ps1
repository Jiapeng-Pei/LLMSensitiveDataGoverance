param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [switch]$SkipPackaging,
    [string]$OutputPath = "artifacts"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    dotnet build LLMSensitiveDataGoverance.slnx -c $Configuration
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }
    $tests = @(Get-ChildItem (Join-Path $root "tests") -Recurse -Filter "*.Tests.csproj")
    if ($tests.Count -eq 0) { throw "No test projects were found." }
    $results = Join-Path ([System.IO.Path]::GetTempPath()) ("governance-tests-" + [Guid]::NewGuid().ToString("N"))
    dotnet test LLMSensitiveDataGoverance.slnx -c $Configuration --no-build --logger trx --results-directory $results
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
    $count = 0
    foreach ($report in @(Get-ChildItem $results -Filter "*.trx")) {
        [xml]$xml = Get-Content -LiteralPath $report.FullName -Raw
        $count += [int]$xml.TestRun.ResultSummary.Counters.total
    }
    if ($count -eq 0) { throw "No tests executed." }
    Write-Output "Executed $count tests. Reports: $results"
    dotnet format LLMSensitiveDataGoverance.slnx --verify-no-changes --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Formatting check failed." }
    dotnet run --project CLI -c $Configuration --no-build -- validate
    if ($LASTEXITCODE -ne 0) { throw "Configuration validation failed." }
    dotnet run --project CLI -c $Configuration --no-build -- demo
    if ($LASTEXITCODE -ne 0) { throw "Demo validation failed." }
    dotnet run --project CLI -c $Configuration --no-build -- evaluate
    if ($LASTEXITCODE -ne 0) { throw "Evaluation failed." }
    if (-not $SkipPackaging) {
        dotnet publish CLI -c $Configuration --no-build -o (Join-Path $OutputPath "cli")
        if ($LASTEXITCODE -ne 0) { throw "Publish failed." }
    }
}
finally {
    Pop-Location
}
