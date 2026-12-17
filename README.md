# HR & Attendance Management System

A production-quality HR & Attendance Management System backend built with **ASP.NET Core (.NET 8, C# 12)** using Clean Architecture.

## Architecture

```mermaid
flowchart LR
    Client[REST / SignalR Client] --> Api[HrManagement.Api<br/>Controllers, Filters, JWT, Swagger, SignalR]
    Api --> App[HrManagement.Application<br/>Services, DTOs, FluentValidation, Interfaces]
    Api --> Infra[HrManagement.Infrastructure<br/>EF Core, Audit Interceptor, QuestPDF, ClosedXML, Jobs]
    Infra --> App
    App --> Domain[HrManagement.Domain<br/>Entities, Enums, IClock, Pure Calculators]
    Infra --> Domain
    Infra --> DB[(SQLite / PostgreSQL)]
```

### Projects
- `src/HrManagement.Domain` — Entities, enums, `IClock`, and pure business logic calculators (`AttendanceCalculator`, `MonthlyFactsCalculator`, `PayrollCalculator`, `LeaveEntitlementCalculator`, `GeoMath`, `WorkingDayHelper`).
- `src/HrManagement.Application` — Service layer, DTOs, FluentValidation validators, `IAppDbContext` and infrastructure abstractions.
- `src/HrManagement.Infrastructure` — EF Core 8 (`AppDbContext` supporting SQLite & PostgreSQL), `AuditSaveChangesInterceptor`, `DemoDataSeeder`, `DailyCloseBackgroundService`, `SignalRNotificationDispatcher`, `QuestPdfPayslipGenerator`, `ClosedXmlAttendanceExporter`.
- `src/HrManagement.Api` — ASP.NET Core Web API controllers, JWT Bearer authentication, policy-based authorization, rate limiting, `GlobalExceptionHandler` (`ProblemDetails`), Serilog, Swagger, and SignalR hub (`/hubs/notifications`).
- `tests/HrManagement.Tests` — xUnit unit tests, service-level tests, and `WebApplicationFactory` integration tests.

## Quick Start

### Local Development (SQLite)
```bash
dotnet restore
dotnet run --project src/HrManagement.Api
```
- Swagger UI: `http://localhost:5000/swagger` (or the port printed by Kestrel)
- Health check: `GET /health`
- SignalR Hub: `/hubs/notifications` (pass JWT via `?access_token=...`)

### Docker Compose (API + PostgreSQL)
```bash
docker compose up --build
```
The API will be available at `http://localhost:8080` with PostgreSQL 16 on port `5432`.

## Demo Accounts
When `Seed:Enabled` is `true`, the system seeds 12 employees across 3 departments (`Engineering`, `Human Resources`, `Operations`), Bangladesh fixed-date holidays, leave types & balances, 75 days of attendance history, leave requests, and a pending attendance correction.

| Role | Email | Password |
| :--- | :--- | :--- |
| Admin | `admin@demo.local` | `Demo@12345` |
| HR | `hr@demo.local` | `Demo@12345` |
| Manager | `manager@demo.local` | `Demo@12345` |
| Employee | `employee@demo.local` | `Demo@12345` |

## Key Design Decisions
- **Database Provider Switching**: `Database:Provider` (`Sqlite` or `Postgres`) switches EF Core providers cleanly. All enums are stored as strings, all `DateTime` values are normalized to UTC on read/write, and decimal aggregations are performed in memory for SQLite compatibility.
- **Time Zone & Testability**: All date/time logic uses `IClock` with a configurable company time zone (default `Asia/Dhaka`), enabling deterministic testing with `FakeClock`.
- **Token Security**: Short-lived JWT access tokens (15 min) paired with rotating refresh tokens stored only as SHA-256 hashes. Reuse of a revoked refresh token immediately revokes all active tokens for that user. Accounts lock for 15 minutes after 5 failed logins. Non-Development environments fail fast if `Jwt:Secret` is still the default.
- **Role Scoping & Privacy**: Employees see only their own records; Managers see themselves and direct reports; HR/Admin see all. Salary fields (`BaseSalary`, `Allowances`) are redacted unless the caller is HR/Admin or the employee themselves. Only Admin can create or assign Admin/HR roles.
- **Auditing**: `AuditSaveChangesInterceptor` records old/new JSON values for entity changes (excluding password and token hashes) and can be disabled via `DisableAudit` during bulk seeding and the `DailyCloseBackgroundService`.
