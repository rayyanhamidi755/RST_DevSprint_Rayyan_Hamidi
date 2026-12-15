# How to Run ExamSphere (Windows)

## 1. Prerequisites

- .NET 10 SDK
- Node.js 22.12 or later
- PostgreSQL service running on `localhost:5432`
- PostgreSQL command-line tools (`psql`, `createdb`) on PATH

## 2. First-time setup

Open PowerShell in the repository root:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\setup.ps1
```

The script requests the PostgreSQL `postgres` password and a unique Development demo password (minimum 12 characters) using secure console input, ensures the `examsphere_db` database exists, writes the connection string, JWT signing key and demo password to .NET User Secrets, restores packages, generates `InitialCreate` if absent, and applies all migrations.

## 3. Run backend

```powershell
dotnet run --project .\backend\ExamSphere.Api\ExamSphere.Api.csproj
```

- API: `http://localhost:5194`
- Swagger UI: `http://localhost:5194/swagger` (Development only)
- Health: `http://localhost:5194/health`

## 4. Run frontend

In another terminal:

```powershell
cd .\frontend
npm install
npm run dev
```

Open the Vite local URL (default `http://127.0.0.1:5173`).

## 5. Demo accounts

- Admin: `admin@examsphere.local`
- Examiner: `examiner@examsphere.local`
- Student: `student@examsphere.local`
- Password: the unique Development password chosen during setup (all three seeded users share it)

Demo records are seeded only when the Users table is empty and only in Development. Existing local accounts keep their existing password hashes; rotate previously used demo credentials before sharing access. Configure the Postman collection variable `demoPassword` to the password chosen during setup.

## 6. Change frontend API URL

Copy `.env.example` to `.env` and set `VITE_API_BASE_URL`, e.g. `http://localhost:5194/api`.

## 7. Generate later migrations

```powershell
dotnet ef migrations add MeaningfulName --project .\backend\ExamSphere.Api --startup-project .\backend\ExamSphere.Api
dotnet ef database update --project .\backend\ExamSphere.Api --startup-project .\backend\ExamSphere.Api
```

## 8. Common fixes

- If `dotnet ef` is unavailable, run `dotnet tool install --global dotnet-ef --version 10.0.16` and open a new terminal.
- If PostgreSQL login fails, verify password with `psql -U postgres -h localhost -d postgres` and rerun `scripts/setup.ps1`.
- If the API cannot read its connection string, confirm the User Secrets project path is `backend/ExamSphere.Api/ExamSphere.Api.csproj`.
- If CORS is blocked, set the `Frontend:Origin` configuration to the exact browser origin.
