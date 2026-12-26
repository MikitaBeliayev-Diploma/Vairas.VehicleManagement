param([string]$Configuration = 'Release', [switch]$SkipIntegration, [switch]$SkipAudit)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    # This repository treats warnings as errors, so a NuGet advisory on any package stops the restore.
    # -SkipAudit turns the audit off for a run when the advisory is known and the package decision is still open.
    $audit = @()
    if ($SkipAudit) { $audit += '-p:NuGetAudit=false' }
    dotnet restore Vairas.VehicleManagement.slnx @audit
    if ($LASTEXITCODE -ne 0) { throw 'Restore or NuGet security audit failed.' }
    dotnet build Vairas.VehicleManagement.slnx --no-restore -c $Configuration --nologo @audit
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    # Unit tests need no Docker: Domain and Business have their own projects, the API project has a few of its own.
    $results = Join-Path 'Vairas.VehicleManagement.Business.Tests/TestResults' ([Guid]::NewGuid().ToString('N'))
    dotnet test Vairas.VehicleManagement.Domain.Tests --no-build --no-restore -c $Configuration --logger 'trx;LogFileName=unit.trx'
    if ($LASTEXITCODE -ne 0) { throw 'Domain unit tests failed.' }
    dotnet test Vairas.VehicleManagement.Business.Tests --no-build --no-restore -c $Configuration --settings coverage.runsettings --collect:'XPlat Code Coverage' --results-directory $results --logger 'trx;LogFileName=unit.trx'
    if ($LASTEXITCODE -ne 0) { throw 'Business unit tests failed.' }
    dotnet test Vairas.VehicleManagement.Tests --no-build --no-restore -c $Configuration --filter 'TestCategory=Unit' --logger 'trx;LogFileName=unit.trx'
    if ($LASTEXITCODE -ne 0) { throw 'API unit tests failed.' }
    # TRX also copies attachments under <machine>/In; read the collector output, once.
    $reports = @(Get-ChildItem -LiteralPath $results -Directory | ForEach-Object {
        Get-ChildItem -LiteralPath $_.FullName -File -Filter coverage.cobertura.xml
    })
    if ($reports.Count -ne 1) { throw 'Expected exactly one fresh unit coverage report.' }
    [xml]$coverage = Get-Content -Raw -LiteralPath $reports[0].FullName
    $business = @($coverage.coverage.packages.package | Where-Object name -eq 'Vairas.VehicleManagement.Business')
    if ($business.Count -ne 1) { throw 'The whole Business assembly must be present in coverage.' }
    $rate = [double]::Parse($business[0].'line-rate', [Globalization.CultureInfo]::InvariantCulture)
    if ($rate -lt 0.70) { throw "Business unit-test line coverage below 70%: $rate" }
    Write-Output ('Business unit-test line coverage: {0:P2}' -f $rate)
    Write-Output $reports[0].FullName
    if ($SkipIntegration) {
        Write-Output 'Integration tests NOT RUN: unit-only verification requested.'
    } else {
        dotnet test Vairas.VehicleManagement.Tests --no-build --no-restore -c $Configuration --filter 'TestCategory!=Unit' --logger 'trx;LogFileName=integration.trx'
        if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL/HTTP integration tests failed.' }
    }
} finally { Pop-Location }
