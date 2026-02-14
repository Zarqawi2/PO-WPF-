# PO Manager (WPF + PostgreSQL + EF Core 8)

Production-focused purchasing order desktop app for Windows, built with:

- UI: WPF (.NET 8) + MVVM (`CommunityToolkit.Mvvm`)
- Data: PostgreSQL + EF Core 8 (`Npgsql`)
- Reporting: **QuestPDF** (Option B)
- Logging: Serilog file logs
- Setup: In-app one-click PostgreSQL setup + WiX packaging scripts

## Why QuestPDF was selected

For long-term sell/distribution with low operational risk:

- Strong .NET support and deterministic, code-based templates
- Excellent multi-page table control
- No legacy RDLC runtime dependencies
- No designer runtime coupling for deployed clients

Licensing note: verify QuestPDF commercial/community terms for your business model before distribution.

## Solution Structure

- `POManager.Wpf`: WPF app shell, MVVM views/viewmodels, startup/bootstrap, dialogs
- `POManager.Core`: entities, contracts, validation, config models
- `POManager.Data`: DbContext, EF mappings, migrations, CRUD services, seeding
- `POManager.Reporting`: QuestPDF document + export service
- `POManager.Setup`: PostgreSQL provisioning, one-click installer integration, backup/restore
- `installer/wix`: WiX packaging scripts/templates
- `installer/scripts`: provisioning helper scripts

## Implemented Features

- PO editor with:
  - `To`, `Form No`, `Date`
  - company and address block
  - creator/manager fields
  - item grid (`#`, model, item, qty, unit, plan number)
- Top actions:
  - `New Draft`, `Save`, `Save As New`, `Export PDF`, `New Form`
- Saved PO table:
  - search by form no / to / company
  - `Open`, `Export`, `Delete`
- Company Settings:
  - company defaults, logo path, units list, managers list, default signatories
  - optional Admin PIN protection for settings access
- PDF export:
  - template-style purchasing order layout (logo, header, address block, table, signatures)
  - multi-page support
  - output naming: `PO_<FormNo>_<yyyy-MM-dd>.pdf`
- Backup/Restore:
  - `.backup` via `pg_dump`
  - restore via `pg_restore`
- Versioning:
  - app version shown in UI
  - active schema migration shown in status bar
- Logging:
  - `%AppData%\POManager\logs\pomanager-*.log`

## Demo Screenshots

> Note: runtime/customer data is excluded from this repository.

App icon demo:

![PO Manager App Icon](docs/screenshots/app-icon-demo.png)

Alternate icon preview:

![PO Manager App Icon 256](docs/screenshots/app-icon-256-demo.png)

UI gallery:

![PO Manager UI 1](docs/screenshots/Screenshot%202026-02-15%20010639.png)
![PO Manager UI 2](docs/screenshots/Screenshot%202026-02-15%20010652.png)
![PO Manager UI 3](docs/screenshots/Screenshot%202026-02-15%20010707.png)
![PO Manager UI 4](docs/screenshots/Screenshot%202026-02-15%20010712.png)
![PO Manager UI 5](docs/screenshots/Screenshot%202026-02-15%20010729.png)
![PO Manager UI 6](docs/screenshots/Screenshot%202026-02-15%20011001.png)
![PO Manager UI 7](docs/screenshots/Screenshot%202026-02-15%20011441.png)

## First-run Automation (No manual .env)

On startup:

1. Creates config and runtime folders automatically:
   - `%AppData%\POManager\config`
   - `%AppData%\POManager\logs`
   - `%AppData%\POManager\exports`
   - `%AppData%\POManager\backup`
2. Generates config files if missing:
   - `%AppData%\POManager\config\appsettings.json`
   - `%AppData%\POManager\config\appsettings.Production.json`
3. Tries to connect using app DB credentials (`pomanager` / `pomanager_user`).
4. If unavailable:
   - attempts DB/user provisioning with configured admin credentials.
   - if PostgreSQL service is missing/unreachable, opens **One-click Setup** wizard.
   - wizard allows editing PostgreSQL host/port/database/app/admin credentials, then `Save + Retry`.
5. Applies EF migrations automatically.
6. Seeds defaults and optional sample PO.

## Database Schema

Tables:

- `companies_settings`
- `purchase_orders`
- `purchase_order_items`

Constraints/indexes:

- unique index on `purchase_orders.form_no`
- index on `purchase_orders.form_no`
- cascade delete from `purchase_orders` to `purchase_order_items`
- checks for required/non-empty item fields and `qty >= 1`

## Build and Run

```powershell
# restore + build
dotnet restore
dotnet build POManager.sln

# run app
dotnet run --project .\POManager.Wpf\POManager.Wpf.csproj
```

## EF Migrations

Initial migration is included under:

- `POManager.Data/Migrations`

Create a new migration:

```powershell
dotnet ef migrations add <Name> --project .\POManager.Data\POManager.Data.csproj --startup-project .\POManager.Wpf\POManager.Wpf.csproj
```

## Configuration

Config is generated automatically at first run. Main section:

```json
{
  "POManager": {
    "Database": {
      "Host": "localhost",
      "Port": 5432,
      "Database": "<your-db-name>",
      "Username": "<your-db-user>",
      "Password": "...",
      "AdminDatabase": "postgres",
      "AdminUsername": "<your-admin-user>",
      "AdminPassword": "..."
    },
    "Setup": {
      "SeedSampleData": true,
      "BundledInstallerPath": null,
      "PostgresBinPath": null
    },
    "Reporting": {
      "DefaultExportDirectory": "..."
    }
  }
}
```

## Remote PostgreSQL Support

The app can run against a remote PostgreSQL server by setting DB host/credentials in generated config files. No code changes required.

## One-click PostgreSQL Setup

In-app setup wizard uses elevated PowerShell flow:

- tries bundled installer (`BundledInstallerPath`) if provided
- otherwise falls back to:

```powershell
winget install --id PostgreSQL.PostgreSQL.16 -e --silent --accept-package-agreements --accept-source-agreements
```

Standalone helper script:

- `installer/scripts/install-postgres.ps1`

## Backup / Restore Requirements

`pg_dump` and `pg_restore` must be resolvable from:

1. `POManager:Setup:PostgresBinPath`, or
2. system `PATH`

## WiX Packaging (MSI / EXE bootstrapper)

### Prerequisites

- WiX CLI v5 (`wix`)
- .NET SDK

### Build installer

```powershell
# MSI only (recommended standard delivery)
.\installer\wix\build-installer.ps1 -Configuration Release -Runtime win-x64 -Version 1.0.0

# MSI + bootstrapper EXE (chains PostgreSQL installer + app MSI)
.\installer\wix\build-installer.ps1 -Configuration Release -Runtime win-x64 -Version 1.0.0 -PostgresInstallerPath "C:\Installers\postgresql-16.x-windows-x64.exe"
```

Outputs:

- `artifacts/installer/POManager-<version>.msi`
- optional bootstrapper EXE if `-PostgresInstallerPath` is provided: `artifacts/installer/POManager-<version>-Setup.exe`

The publish step is `self-contained`, so customer machines do not need a separate .NET Desktop Runtime install.

## Change Logo and Company Details

1. Open app.
2. Click `Company Settings`.
3. Update logo path and company defaults.
4. Save.

Settings are stored in `companies_settings` table and used for new drafts + PDF rendering.

## Localization Readiness

Current UI is English, but viewmodels/services are structured to allow localized resources without schema or architecture changes.

## Notes

- No authentication system is implemented (as requested).
- Admin PIN protects only Company Settings access.
- For enterprise distribution, validate QuestPDF licensing and PostgreSQL redistribution terms for your installer bundle.
