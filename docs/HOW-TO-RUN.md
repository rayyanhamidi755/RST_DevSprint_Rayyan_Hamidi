# How to Run ExamSphere (Windows)

This guide assumes a local PostgreSQL installation and PowerShell.

## Prerequisites

- .NET 10 SDK.
- Node.js 22.12 or later and npm.
- PostgreSQL running locally (default connection: `localhost:5432`).
- PostgreSQL command-line tools `psql` and `createdb` available on `PATH`.
- Git and Postman (Postman is needed for the optional API test workflow).

Check the tools:

```powershell
dotnet --version
node --version
npm --version
psql --version
createdb --version
```

## First-time setup

1. Start the PostgreSQL service.
2. Open PowerShell at the repository root.
3. Run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\setup.ps1
```

The script prompts for the local PostgreSQL `postgres` password and for a new Development demo password. The demo password must be at least 12 characters. The script creates `examsphere_db` if it does not exist, stores database/JWT/demo credentials in .NET User Secrets, restores backend dependencies, ensures the initial migration exists, and applies all EF Core migrations.

The script expects the database user to be named `postgres`. If your local database uses a different role, edit the connection configuration and setup script for your environment. Never paste a real database password into committed files.

## Run the API

From the repository root, terminal 1:

```powershell
dotnet run --project .\backend\ExamSphere.Api\ExamSphere.Api.csproj
```

Default endpoints:

- API: `http://localhost:5194`
- Swagger UI: `http://localhost:5194/swagger` (Development only)
- Health check: `http://localhost:5194/health`

The API applies pending EF Core migrations at startup. Demo data is seeded only in Development, only when `Seed:Enabled` is true, and only when the Users table is empty.

## Run the frontend

In terminal 2:

```powershell
cd .\frontend
npm install
npm run dev
```

Open the Vite URL printed in the terminal (default `http://127.0.0.1:5173`). The Vite development server is bound to loopback by default.

Create a production bundle:

```powershell
npm run build
```

## Demo accounts

Seeded only in Development on an empty Users table:

- Administrator: `admin@examsphere.local`
- Examiner: `examiner@examsphere.local`
- Student: `student@examsphere.local`

All three use the unique Development password chosen during setup. Existing user rows are not overwritten or reseeded; an existing database retains its previously stored password hashes.

## Frontend API URL

The frontend reads `VITE_API_BASE_URL`. The example value is:

```env
VITE_API_BASE_URL=http://localhost:5194/api
```

Copy `frontend/.env.example` to `frontend/.env` only if you need to override the default. Do not put secrets in Vite variables because they are compiled into the browser bundle.

## Manual migration commands

The project includes a global `dotnet-ef` setup through the setup script. If it is not installed, the script installs/updates version `10.0.16`.

Apply migrations manually:

```powershell
dotnet ef database update --project .\backend\ExamSphere.Api --startup-project .\backend\ExamSphere.Api
```

Create a migration after changing entity classes or EF mappings:

```powershell
dotnet ef migrations add MeaningfulMigrationName --project .\backend\ExamSphere.Api --startup-project .\backend\ExamSphere.Api
```

Commit the migration `.cs` files and model snapshot. Do not commit generated `bin` or `obj` folders.

## Postman setup

1. Import `postman/ExamSphere.postman_collection.json`.
2. Import `postman/ExamSphere Local.postman_environment.json`.
3. Select the **ExamSphere Local** environment.
4. Set `demoPassword` to the password selected during setup.
5. Run the collection in order as described in [`POSTMAN-TESTING.md`](POSTMAN-TESTING.md).

## Troubleshooting

| Symptom | Check |
|---|---|
| `dotnet` not found | Install the .NET 10 SDK and open a new terminal. |
| `psql` or `createdb` not found | Add the PostgreSQL `bin` directory to `PATH`. |
| PostgreSQL connection refused | Start the PostgreSQL Windows service and verify port `5432`. |
| Password authentication failed | Verify the PostgreSQL password and rerun `scripts/setup.ps1`. |
| Missing connection string/JWT key | Rerun setup or set the relevant values with `dotnet user-secrets`. |
| Migration command not found | Run the setup script to install/update `dotnet-ef` 10.0.16. |
| Browser CORS error | Match `Frontend:Origin` to the exact frontend origin. In Development, `localhost` and `127.0.0.1` on port `5173` are allowed. |
| Login returns 401 | Check the configured demo password and confirm the Development seeder ran against an empty Users table. |
| Login returns 429 | Wait for the one-minute per-IP login window to replenish. |
| Frontend cannot reach the API | Confirm the backend is listening on port `5194` and `VITE_API_BASE_URL` points to `/api`. |
