# Vairas Vehicle Management

School-owned vehicles, supported categories, teacher assignments and operational eligibility (ASP.NET Core 10,
PostgreSQL, EF Core/Npgsql). Scheduling owns bookings; Vehicle only answers eligibility and keeps vehicle state
changes consistent with Scheduling's vehicle gate through a recoverable saga and an outbox.

## Projects

| Project | Responsibility |
|---|---|
| `Vairas.VehicleManagement` | HTTP API: `Controllers/<Feature>/` with its `Requests/` and `Responses/`, `Mappings/`, `Constants/`, `Configuration/*Configuration`, `Middleware/`, `Security/`, `Integrations/` (typed clients of the neighbour services), `Workers/` |
| `Vairas.VehicleManagement.Business` | `Services/` (`VehicleService`, `VehicleStateChangeService`, `VehicleEligibilityService`, `VehicleAuthorizationService`, the saga step `StateChangeProcessor`, `OutboxDispatcher`), `Commands/`, `Dtos/`, `Events/`, interfaces of repositories and dependencies |
| `Vairas.VehicleManagement.Domain` | Vehicles, state change operations and outbox messages with their behaviour, `Exceptions/`, `Metadata/` (limits and database names shared by validation and mapping) |
| `Vairas.VehicleManagement.Persistence` | `Repositories/`, `UnitOfWork` (transactions scoped to a school for row-level security, school lock), `EntityTypeConfigurations/` (EF Core mappings), migrations |
| `Vairas.VehicleManagement.Domain.Tests` | Unit tests of the entities |
| `Vairas.VehicleManagement.Business.Tests` | Unit tests of the services, validation, mappings and stored formats; repositories and outgoing clients are Moq mocks, no connections |
| `Vairas.VehicleManagement.Tests` | Tests of the API project: integration tests over HTTP against PostgreSQL in a Testcontainers container (`Api/`, `Database/`) with the neighbour services replaced at the HTTP level, plus unit tests of its own classes |

Each layer registers its own services in `DependencyInjection.cs` (`AddBusiness`, `AddPersistence`, `AddApi`). Data
crosses layers as `Request` → command → entity and back as entity → `Dto` → `Response`. The rules are described in
`../../Documentation/Backend/CONVENTIONS.md`.

## Dependencies

PostgreSQL 17, Authentication, User Management, School Management and Scheduling (vehicle gate); optionally Service
Bus for the status-event outbox. Local origin `https://localhost:7400`.

## Essential configuration

Options are bound and validated at startup (`Configuration/OptionsConfiguration.cs`). Use `__` in environment variables.

| Section | Notes |
|---|---|
| `ConnectionStrings:VehicleManagement` | required, restricted runtime role |
| `Authentication` | HTTPS `Authority`/`Issuer`; distinct `UserAudience` and `WorkloadAudience`; `WorkloadClients` |
| `Dependencies` | HTTPS origins; `ClientId` and `ClientSecret` required |
| `Catalogue:Path` | versioned category catalogue file (`catalogue/demo-categories.json` locally) |
| `Scheduling:Enabled` | `false` returns `503 DEPENDENCY_UNAVAILABLE` for state changes |
| `Workers` | `Enabled`, `OutboxEnabled`, Service Bus namespace or local `ConnectionString`, `Topic` |

## Run locally

```powershell
dotnet run --project Vairas.VehicleManagement --launch-profile https
```

The complete local stack is started from `../local/Start.ps1`. Database roles/grants: `database/`; apply
migrations with `dotnet run --project Vairas.VehicleManagement -- --migrate` (migration role) after `--provision`.

## Tests

```powershell
dotnet test Vairas.VehicleManagement.slnx                 # everything; Docker required for the integration tests
dotnet test Vairas.VehicleManagement.Domain.Tests         # unit tests, no Docker
dotnet test Vairas.VehicleManagement.Business.Tests       # unit tests, no Docker
./scripts/verify.ps1 -SkipIntegration                     # all unit tests with the Business coverage gate (70%)
./scripts/verify.ps1                                      # the same plus the integration tests
```

Warnings are errors in this repository, so a NuGet advisory on a package stops the restore; `-SkipAudit` runs
`verify.ps1` without the audit while the advisory is known.

API exports: `api/`. Extended notes, validation reports and evidence: `../../Documentation/Communication/Api/vehicle-management.openapi.yaml` (published contract) and `../../Documentation/Database/vehicle-management/` (database).

## Tests and coverage

Requirements: .NET SDK 10 and Docker (PostgreSQL integration tests start a throw-away container via Testcontainers).

```powershell
dotnet test Vairas.VehicleManagement.slnx                  # unit + integration tests
dotnet test Vairas.VehicleManagement.slnx --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults   # measure coverage
```

**Coverage report:** [docs/coverage/README.md](docs/coverage/README.md), a snapshot of 2026-11-25 that names the files as they were then (summary, per-assembly table, least covered files); machine-readable `docs/coverage/coverage-summary.json` and `docs/coverage/index.html` (per-file table). The raw cobertura XML of a local run is written to `TestResults/`.