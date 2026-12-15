# ExamSphere

**Online Examination & Monitoring System**

ExamSphere is a role-based online examination platform built with **React, ASP.NET Core Web API, Entity Framework Core and PostgreSQL**. It supports examination setup, assigned student attempts, server-controlled deadlines, automatic MCQ evaluation, examiner-controlled result publication and best-effort browser activity monitoring.

> **Project scope:** ExamSphere is a hackathon/MVP implementation. Browser activity events are review signals only; they do not prove misconduct or guarantee prevention of cheating.

## Table of contents

- [Features](#features)
- [Application screenshots](#application-screenshots)
- [Technology stack](#technology-stack)
- [Roles and permissions](#roles-and-permissions)
- [Examination lifecycle](#examination-lifecycle)
- [Project structure](#project-structure)
- [Prerequisites](#prerequisites)
- [Run locally on Windows](#run-locally-on-windows)
- [Demo accounts](#demo-accounts-development-only)
- [Configuration and secrets](#configuration-and-secrets)
- [API and Postman](#api-and-postman)
- [Database and migrations](#database-and-migrations)
- [Security controls and limitations](#security-controls-and-limitations)
- [Verification checklist](#verification-checklist)
- [RST DevSprint submission checklist](#rst-devsprint-submission-checklist)
- [Documentation](#documentation)

## Features

### Administration

- JWT-based sign-in.
- Dashboard with student/examiner counts, exam status, participation, attempts, results and monitoring-event summaries.
- Create, update, activate and deactivate user accounts.
- Create, update and deactivate subjects.
- Create, edit and delete MCQ questions that are not already linked to an examination.
- Create examinations, select questions, assign students, schedule the examination and publish/unpublish it.
- Review results and activity events across the system.
- Publish or unpublish all evaluated results for an examination.

### Examiner

- Manage the question bank.
- Create, update, publish and assign examinations they own.
- Review results and monitoring events for examinations they created.
- Publish or unpublish results for examinations they own.

### Student

- View only assigned, published examinations.
- Start an attempt only inside the server-enforced examination window.
- Navigate between MCQs and view answered/unanswered progress.
- Save answers to PostgreSQL and resume an in-progress attempt after refresh.
- Submit manually or be finalized when the server-side deadline is reached.
- View their own results only after an Administrator or the owning Examiner publishes them.

### Evaluation and monitoring

- Automatic MCQ evaluation on the server; unanswered questions receive zero marks.
- One attempt per student per examination.
- Attempt deadline is the earlier of the configured attempt duration and the examination end time.
- A hosted background service checks for expired attempts every ten seconds; answer writes also enforce the server deadline.
- Tab-hidden, window-blur, fullscreen-exit, copy, paste and context-menu events can be recorded.
- Student-facing question DTOs omit correct-answer flags. Student-facing examination DTOs omit peer-assignment and question-bank management IDs.

## Application screenshots

Screenshots below show the local demonstration interface using sample development data.

### Administrator dashboard

![ExamSphere administrator dashboard](docs/screenshots/admin-dashboard.png)

### Subject management and question bank

| Subject management | Question bank |
|---|---|
| ![Subject management](docs/screenshots/subject-management.png) | ![Question bank](docs/screenshots/question-bank.png) |

### Examination creation

![Examination creation](docs/screenshots/exam-creation.png)

### Student examination attempt

![Student examination workspace](docs/screenshots/student-exam-attempt.png)

### Published results and integrity monitoring

| Published results | Integrity monitor |
|---|---|
| ![Published results](docs/screenshots/published-results.png) | ![Integrity monitor](docs/screenshots/integrity-monitor.png) |

## Technology stack

| Layer | Technology |
|---|---|
| Frontend | React 19, Vite 8, JavaScript, CSS |
| Backend | C#, ASP.NET Core 10 Web API |
| ORM | Entity Framework Core 10 |
| Database | PostgreSQL with Npgsql provider |
| Authentication | JWT bearer authentication |
| API documentation | Swagger / OpenAPI (Development only) |
| API verification | Postman collection |
| Version control | Git and GitHub |

## Roles and permissions

| Capability | Administrator | Examiner | Student |
|---|:---:|:---:|:---:|
| Manage user accounts | Yes | No | No |
| Manage subjects | Yes | View active subjects | View active subjects |
| Manage question bank | Yes | Yes | No |
| Create/manage examinations | All examinations | Own examinations | No |
| Assign students | Yes | Own examinations | No |
| Start assigned examination | No | No | Yes |
| View examination results | All | Own examinations | Own published results |
| Publish examination results | Yes | Own examinations | No |
| View monitoring events | All | Own examinations | No |
| View dashboard | Yes | Scoped to own examinations | No |

Authorization is enforced by backend policies and service-level ownership/assignment checks. Hiding a frontend button is not treated as authorization. Examiner dashboards scope exam, attempt, result and activity data to owned examinations; the active-examiner total is a system-wide aggregate count.

## Examination lifecycle

1. An Administrator or Examiner creates an examination with a subject, selected questions, assigned students, schedule, optional duration and passing marks.
2. The examination is published. Only assigned students can see it.
3. The student starts within the scheduled start/end window. The API creates or resumes that student's attempt.
4. Answers are saved through the API. Refreshing the page restores the attempt and saved answers.
5. The backend calculates the deadline as `min(start time + duration, scheduled end time)` and uses UTC server time.
6. Manual submission or server-side expiry finalizes the attempt and generates an unpublished result.
7. An Administrator or the Examiner who owns the examination publishes the results. Students can then see their own scores.

The browser countdown is a display aid. The backend is authoritative for eligibility, answer saves and finalization.

## Project structure

```text
RST_DevSprint_RayyanHamidi/
├── backend/
│   └── ExamSphere.Api/
│       ├── Controllers/       # REST API endpoints
│       ├── Data/              # DbContext and design-time factory
│       ├── DTOs/              # Request and response contracts
│       ├── Middleware/        # Centralized API exception handling
│       ├── Migrations/        # EF Core migrations
│       ├── Models/            # Database entities and role constants
│       ├── Services/          # Business logic and background finalizer
│       ├── Program.cs
│       └── appsettings.json   # Non-secret defaults only
├── frontend/
│   ├── src/
│   │   ├── lib/               # API client
│   │   ├── components/
│   │   ├── pages/
│   │   ├── App.jsx
│   │   └── styles.css
│   ├── .env.example
│   └── package.json
├── docs/
│   ├── screenshots/
│   ├── API-DOCUMENTATION.md
│   ├── ARCHITECTURE.md
│   ├── ER-DIAGRAM.md
│   ├── HOW-TO-RUN.md
│   ├── POSTMAN-TESTING.md
│   └── SECURITY-REVIEW.md
├── postman/
│   ├── ExamSphere.postman_collection.json
│   └── ExamSphere Local.postman_environment.json
├── scripts/
│   └── setup.ps1
├── README.md
└── .gitignore
```

## Prerequisites

- Windows PowerShell (the included setup script is a PowerShell script).
- .NET 10 SDK.
- Node.js 22.12 or later, with npm.
- PostgreSQL installed and running locally.
- PostgreSQL command-line tools `psql` and `createdb` available on `PATH`.
- Git / GitHub Desktop.
- Postman (for API verification).

## Run locally on Windows

### 1. Get the source

Clone your GitHub repository or extract the source into your existing repository folder. When copying files into an existing repository, keep its `.git` directory. Do not copy or publish local secrets.

### 2. Run the setup script

Open PowerShell at the project root:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\setup.ps1
```

The script:

- Checks for the .NET SDK and PostgreSQL command-line tools.
- Connects to the local PostgreSQL server and creates `examsphere_db` if it does not exist.
- Stores the database connection string and generated JWT signing key in .NET User Secrets.
- Prompts for a unique Development demo password (at least 12 characters) and stores it in User Secrets.
- Restores backend packages, installs/updates the EF Core CLI tool, creates the initial migration only if it is absent, and applies migrations.

The script expects the local PostgreSQL superuser to be named `postgres`. Adapt it if your local PostgreSQL setup uses another database user.

### 3. Start the backend

From the project root, in terminal 1:

```powershell
dotnet run --project .\backend\ExamSphere.Api\ExamSphere.Api.csproj
```

Default local endpoints:

- API base: `http://localhost:5194`
- Swagger UI: `http://localhost:5194/swagger` (Development only)
- Health check: `http://localhost:5194/health`

### 4. Start the frontend

In terminal 2:

```powershell
cd .\frontend
npm install
npm run dev
```

Open the Vite URL printed in the terminal. The default development URL is `http://127.0.0.1:5173`.

For a production frontend build:

```powershell
npm run build
```

### 5. Verify the services

- Open `http://localhost:5194/health`; expect a JSON response with `status: healthy`.
- Open Swagger in Development to inspect protected endpoints.
- Open the frontend and sign in with one of the Development accounts below.

## Demo accounts (Development only)

The demo seeder runs only when `ASPNETCORE_ENVIRONMENT=Development`, `Seed:Enabled` is true, and the Users table is empty.

| Role | Email | Password |
|---|---|---|
| Administrator | `admin@examsphere.local` | The unique password chosen by the setup script |
| Examiner | `examiner@examsphere.local` | Same configured Development password |
| Student | `student@examsphere.local` | Same configured Development password |

The seeded Examiner owns a sample Data Structures Fundamentals examination assigned to the seeded Student. Existing databases that already contain users are not reseeded; their existing password hashes remain unchanged. Do not use Development demo accounts in a public deployment.

## Configuration and secrets

### Frontend

The frontend reads `VITE_API_BASE_URL`. The example file is `frontend/.env.example`:

```env
VITE_API_BASE_URL=http://localhost:5194/api
```

Copy it to `frontend/.env` only when you need to change the API URL. Do not put private credentials in Vite environment variables; frontend variables are bundled into client-side code.

### Backend

Use .NET User Secrets for local development and environment variables or a managed secret store for deployment. The committed `appsettings.json` intentionally leaves the connection string and JWT key empty.

To configure values manually from the project root:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=examsphere_db;Username=postgres;Password=YOUR_LOCAL_PASSWORD" --project .\backend\ExamSphere.Api

dotnet user-secrets set "Jwt:Key" "YOUR_RANDOM_SECRET_AT_LEAST_32_BYTES" --project .\backend\ExamSphere.Api
```

The normal setup script also configures the JWT issuer/audience and Development seed password. Never commit real database passwords, JWT signing keys, tokens or `.env` files.

## API and Postman

The default API prefix is `http://localhost:5194/api`. Protected endpoints require:

```http
Authorization: Bearer <access-token>
```

Interactive Swagger is available only in Development. The complete route inventory, request contracts, permissions and examples are in [`docs/API-DOCUMENTATION.md`](docs/API-DOCUMENTATION.md).

Import both files from `postman/`:

- `ExamSphere.postman_collection.json`
- `ExamSphere Local.postman_environment.json`

Select the **ExamSphere Local** environment and set its `demoPassword` current value to the password chosen during local setup. The collection captures access tokens and IDs from successful responses. It creates demo records in the configured database, so run it only against a local Development database. Follow the ordered workflow in [`docs/POSTMAN-TESTING.md`](docs/POSTMAN-TESTING.md).

## Database and migrations

The EF Core model includes:

- Users
- Subjects
- Questions and QuestionOptions
- Examinations, ExamQuestions and ExamAssignments
- ExamAttempts and StudentAnswers
- ExamActivityLogs
- ExamResults

Migrations are stored in `backend/ExamSphere.Api/Migrations`. The application applies existing migrations at startup; the setup script also applies them during initial setup.

To apply migrations manually from the repository root:

```powershell
dotnet ef database update --project .\backend\ExamSphere.Api --startup-project .\backend\ExamSphere.Api
```

To add a future migration after changing an entity or EF mapping:

```powershell
dotnet ef migrations add MeaningfulMigrationName --project .\backend\ExamSphere.Api --startup-project .\backend\ExamSphere.Api
```

Commit the generated migration files. Do not commit `bin/`, `obj/`, `node_modules/`, local `.env` files or secrets.

## Security controls and limitations

Implemented controls include password hashing with PBKDF2-SHA256 and random salts, JWT issuer/audience/signature/lifetime validation, active-account and current-role checks on authenticated requests, role/ownership authorization, per-IP login rate limiting, request-body limits, activity-event allow-listing/caps, protected result publication and centralized API error responses.

Important limitations and production requirements:

- Access tokens are stored in browser `localStorage` in this MVP. A successful same-origin XSS could expose them. A production design should consider an HttpOnly, Secure, SameSite cookie with a backend-for-frontend pattern.
- Login rate limiting is in-memory and per source IP; it is not shared across multiple server instances and resets on restart.
- MFA, email verification, password reset and refresh-token rotation are not implemented.
- Configure HTTPS/TLS, production-managed secrets, exact allowed host and frontend origin, least-privilege database access, backups, monitoring and dependency updates before public deployment.
- Browser activity monitoring is best-effort and must not be used as sole evidence of misconduct.

See [`docs/SECURITY-REVIEW.md`](docs/SECURITY-REVIEW.md) for the security checklist and known limitations.

## Verification checklist

Before demonstrating or submitting the project, verify these scenarios locally:

- [ ] Backend builds with `dotnet build`.
- [ ] Frontend production bundle builds with `npm run build`.
- [ ] `/health` responds successfully and Swagger opens only in Development.
- [ ] Administrator can create a user, subject, question and examination.
- [ ] Examiner can manage only examinations they own and review their results/activity.
- [ ] Student sees only assigned, published examinations.
- [ ] Student cannot start before the start time or after the scheduled end.
- [ ] Answers survive a browser refresh and an in-progress attempt can be resumed.
- [ ] Server finalizes an expired attempt and generates one result.
- [ ] Student cannot see an unpublished result; publication makes it visible.
- [ ] Student cannot see correct-answer flags in the attempt response.
- [ ] Anonymous and wrong-role API requests receive 401/403 as appropriate.
- [ ] The Postman collection completes its positive and negative-path checks.

## RST DevSprint submission checklist

- [ ] Repository is public and named `RST_DevSprint_RayyanHamidi` (or the exact required participant-name format).
- [ ] Add the organizer GitHub account `ricrbhopal` as a collaborator and send the invitation.
- [ ] At least five meaningful commits exist in Git history.
- [ ] Migration files, README, `docs/`, Postman collection and environment template are committed.
- [ ] No real passwords, JWT keys, connection strings, access tokens or personal secrets are committed.
- [ ] Submit the GitHub repository URL.

## Documentation

- [API documentation](docs/API-DOCUMENTATION.md)
- [Architecture](docs/ARCHITECTURE.md)
- [ER diagram and table notes](docs/ER-DIAGRAM.md)
- [Local setup guide](docs/HOW-TO-RUN.md)
- [Postman test guide](docs/POSTMAN-TESTING.md)
- [Security review](docs/SECURITY-REVIEW.md)
- [Backend environment example](docs/backend-env-example.env)
- [Frontend environment example](docs/frontend-env-example.env)
