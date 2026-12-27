# Vairas.VehicleManagement — code coverage

**Line coverage 86.09 %** (2742/3185 executable lines), branch coverage 62.57 % — threshold 70 % **met**. Generated 2026-12-27.

| Assembly | Line % | Lines | Branch % |
|---|---:|---:|---:|
| Vairas.VehicleManagement | 70.68 | 1022/1446 | 36.8 |
| Vairas.VehicleManagement.Business | 99.68 | 1228/1232 | 96.88 |
| Vairas.VehicleManagement.Domain | 99.14 | 115/116 | 90.48 |
| Vairas.VehicleManagement.Persistence | 96.42 | 377/391 | 80.0 |

## How it was measured

- Tool: coverlet (`XPlat Code Coverage`) driven by `Backend/local/coverage.py`; settings `Vairas.VehicleManagement/coverage.runsettings` (migrations and test assemblies excluded).
- Test projects: `Vairas.VehicleManagement.Business.Tests`, `Vairas.VehicleManagement.Domain.Tests`, `Vairas.VehicleManagement.Tests`; line hits of all test projects of the service are merged (maximum per line), so shared code is never counted twice.
- Filter: `TestCategory!=Broker`. Broker tests need the Service Bus emulator and are executed (and passed) separately by `local/test_all.py`.
- The numbers are measured line coverage, not a statement about functional completeness; acceptance status is tracked in `Verification/ba-traceability.md` of the project workspace.

## Reproduce

```powershell
cd Backend
py -3 local/coverage.py --services Vairas.VehicleManagement --filter "TestCategory!=Broker" --threshold 70
```

## Files

`coverage-summary.json` (machine-readable, per file) and `index.html` (per-file table, lowest coverage first) are in this folder.

## Least covered files

| File | Line % | Lines |
|---|---:|---:|
| `Security/ConfirmedActions/LessonActions.cs` | 0.0 | 0/61 |
| `Startup/DatabaseMigration.cs` | 0.0 | 0/11 |
| `Startup/DatabaseProvisioning.cs` | 0.0 | 0/58 |
| `Vairas.VehicleManagement.Domain/Entities/Maintenance.cs` | 0.0 | 0/1 |
| `Vairas.VehicleManagement.Persistence/DataAccess/VehicleDbContextFactory.cs` | 0.0 | 0/10 |
| `Workers/ServiceBusEventPublisher.cs` | 0.0 | 0/45 |
| `Security/Delegation/ReadPreviewDelegation.cs` | 8.43 | 7/83 |
| `Workers/WorkQueueWorker.cs` | 18.33 | 11/60 |
