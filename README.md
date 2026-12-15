# ExamSphere

**Online Examination & Monitoring System** — React + ASP.NET Core Web API + PostgreSQL.

ExamSphere is a role-based examination platform for administrators, examiners and students. It focuses on the complete examination workflow: account access, subjects, MCQ questions, scheduled assessments, student attempts, server-side deadlines, automatic evaluation and browser activity review.

> This is a development/hackathon MVP scaffold generated during the project build. Review the implementation, run it locally, test all workflows and be ready to explain the security and deadline logic. Browser monitoring is best-effort and is not proof of misconduct.

## Stack

- Frontend: React 19 + Vite 8
- Backend: C# + ASP.NET Core 10 Web API
- ORM: Entity Framework Core 10
- Database: PostgreSQL 18 via Npgsql
- Authentication: JWT bearer tokens
- API docs: Swagger UI
- Frontend lint: Oxlint

## What is implemented

### Administrator
- Sign in with JWT.
- View overview metrics.
- Create users as Administrator, Examiner or Student.
- Activate/deactivate accounts.
- Create and deactivate subjects.
- Create, review, update and delete MCQ questions (questions already linked to an exam are protected from edits/deletion).
- Create exams and assign students.
- Review results and activity events.
- Publish or unpublish evaluated results for each examination.

### Examiner
- Sign in with JWT.
- Manage a question bank.
- Create examinations, choose questions, schedule windows and assign students.
- Review results and browser-activity signals for examinations they created.
- Publish or unpublish results for examinations they own.

### Student
- View assigned, published examinations.
- Start only inside the server-enforced schedule window.
- Resume an in-progress attempt after refresh.
- Save answers to PostgreSQL as they are selected.
- Submit manually or be finalized after the server deadline.
- View published results only; unpublished scores remain hidden until an Administrator or the owning Examiner releases them.

### Integrity and evaluation
- Correct MCQ answers are kept out of student-facing question responses.
- Four options and exactly one correct answer are validated by the API.
- Backend computes each attempt deadline as the earlier of the student's duration deadline and scheduled exam end.
- A background service finalizes expired attempts every ten seconds; answer writes also check the server deadline.
- MCQ marking is calculated on the server. Unanswered questions receive zero marks.
- Results are generated as unpublished. Only an Administrator or the Examiner who owns the examination can publish/unpublish the results. Student APIs and submission receipts do not expose unpublished scores.
- Tab-hidden, window-blur, fullscreen-exit, copy, paste and context-menu events can be logged.
- Activity events are review signals only. Browser APIs cannot guarantee prevention or detection of all cheating.

## Prerequisites

- .NET 10 SDK
- Node.js 22.12+ (or a current supported Node 22 release)
- PostgreSQL 18 (or a compatible PostgreSQL version)
- Git / GitHub Desktop

## Quick setup on Windows

1. Extract the project into your existing hackathon repository. Keep your repository's `.git` folder; this ZIP intentionally does not contain one.
2. Open PowerShell at the extracted project root.
3. Run the setup script:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\setup.ps1
```

The script asks for the local PostgreSQL password and a unique Development demo password without echoing either, creates `examsphere_db` if needed, saves the connection string, JWT signing key and demo password in .NET User Secrets, restores .NET packages, generates `InitialCreate` if needed and applies all migrations.

The script prompts you to choose a unique Development demo password (minimum 12 characters) and stores it in local .NET User Secrets. No fixed demo password is embedded in the repository. The seeder runs only in the Development environment and only when the database has no users. Set the Postman collection variable `demoPassword` to this same password before running login requests.

4. Start the backend in terminal 1:

```powershell
 dotnet run --project .\backend\ExamSphere.Api\ExamSphere.Api.csproj
```

5. Start the frontend in terminal 2:

```powershell
cd .\frontend
npm install
npm run dev
```

6. Open `http://127.0.0.1:5173` (or the Vite URL printed in your terminal).
7. Open Swagger at `http://localhost:5194/swagger` (Development only) and health check at `http://localhost:5194/health`.

### Demo accounts (Development only)

All three accounts are seeded on the first backend startup when the database has no users:

| Role | Email | Password |
|---|---|---|
| Administrator | `admin@examsphere.local` | The unique password chosen during setup |
| Examiner | `examiner@examsphere.local` | The same configured Development password |
| Student | `student@examsphere.local` | The same configured Development password |

The demo examiner owns a seeded Data Structures Fundamentals assessment assigned to the demo student. These accounts are Development-only. The seeder is invoked only when `ASPNETCORE_ENVIRONMENT=Development`; never run the application in Development in a publicly accessible environment. Existing local databases keep their already-seeded password; rotate any previously used demo password before sharing access.

## Environment configuration

Frontend: copy `frontend/.env.example` to `frontend/.env` only if you need to change the API URL.

Backend: use .NET User Secrets or deployment environment variables. Do not store real passwords, database connection strings or signing keys in committed files. For deployment, override `AllowedHosts` with the exact API hostname and `Frontend:Origin` with the exact frontend origin; keep CORS origins specific (never `*`).

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=examsphere_db;Username=postgres;Password=YOUR_LOCAL_PASSWORD" --project .\backend\ExamSphere.Api

dotnet user-secrets set "Jwt:Key" "YOUR_RANDOM_SECRET_AT_LEAST_32_BYTES" --project .\backend\ExamSphere.Api
```

See [`docs/SECURITY-REVIEW.md`](docs/SECURITY-REVIEW.md) for implemented security controls, deployment requirements and known MVP limitations.

## API overview

| Method | Endpoint | Access | Purpose |
|---|---|---|---|
| POST | `/api/auth/login` | Public | Obtain JWT |
| GET | `/api/auth/me` | Any authenticated role | Current identity |
| GET | `/api/dashboard/overview` | Administrator, Examiner | Overview metrics |
| GET/POST | `/api/admin/users` | Administrator | List/create accounts |
| PUT | `/api/admin/users/{id}` | Administrator | Update account name/email/role |
| PATCH | `/api/admin/users/{id}/status` | Administrator | Activate/deactivate account |
| GET/POST | `/api/subjects` | Authenticated / Administrator | List/create subjects |
| PUT | `/api/subjects/{id}` | Administrator | Update subject |
| PATCH | `/api/subjects/{id}/deactivate` | Administrator | Deactivate subject |
| GET/POST | `/api/questions` | Administrator, Examiner | List/create MCQs |
| PUT/DELETE | `/api/questions/{id}` | Administrator, Examiner | Update/delete unused questions |
| GET/POST | `/api/exams` | Authenticated / Administrator, Examiner | List/create exams |
| PUT/DELETE | `/api/exams/{id}` | Administrator, owning Examiner | Update an exam / delete an eligible draft without attempts |
| PATCH | `/api/exams/{id}/publish` | Administrator, owning Examiner | Publish/unpublish an exam |
| POST | `/api/exams/{id}/assign` | Administrator, owning Examiner | Assign students |
| POST | `/api/attempts/exams/{examId}/start` | Student | Start or resume attempt |
| GET | `/api/attempts/{attemptId}` | Owning Student | Restore attempt |
| PUT | `/api/attempts/{attemptId}/answers` | Owning Student | Save answer |
| POST | `/api/attempts/{attemptId}/submit` | Owning Student | Finalize attempt |
| POST | `/api/attempts/{attemptId}/events` | Owning Student | Record browser event |
| GET | `/api/results/my` | Authenticated | Own/authorized results |
| GET | `/api/results/exam/{examId}` | Administrator, owning Examiner | Exam results including hidden results |
| PATCH | `/api/results/exam/{examId}/publication` | Administrator, owning Examiner | Publish/unpublish all evaluated results for an exam |
| GET | `/api/monitoring/events` | Administrator, Examiner | Activity signals |

Protected endpoints require `Authorization: Bearer <token>`.

## Database and migrations

Entities: Users, Subjects, Questions, QuestionOptions, Examinations, ExamQuestions, ExamAssignments, ExamAttempts, StudentAnswers, ExamActivityLogs and ExamResults.

The repository includes the initial EF Core migration and `AddResultPublication` migration. The setup script applies all existing migrations. To apply the result-publication migration to an existing local database, run:

```powershell
dotnet ef database update --project .\backend\ExamSphere.Api --startup-project .\backend\ExamSphere.Api
```

For future entity changes, generate a new migration first with `dotnet ef migrations add MeaningfulMigrationName --project .\backend\ExamSphere.Api --startup-project .\backend\ExamSphere.Api`, then run `dotnet ef database update`.

Commit generated migration `.cs` files. Do not commit `bin`, `obj`, node_modules, local `.env` or secrets.

## Git checklist for RST DevSprint

- Use your individual public GitHub repository named `RST_DevSprint_YourName`.
- Add the organizer account `ricrbhopal` as a collaborator.
- Make at least five meaningful commits during development.
- Commit the generated EF Core migration and documentation.
- Submit the repository URL, not a ZIP-only submission.

Suggested commit sequence:
1. `Initialize ExamSphere React and ASP.NET Core applications`
2. `Add PostgreSQL schema and EF Core migration`
3. `Implement JWT authentication and role-based access`
4. `Build question bank and examination scheduling`
5. `Implement student attempts and answer persistence`
6. `Add server-side evaluation and integrity event logging`
7. `Document setup and verify API workflows`

## Known MVP boundaries to verify and extend

- Browser monitoring is best-effort; no claim of full anti-cheat protection is made.
- This MVP uses one attempt per student per exam.
- MCQ evaluation is automatic; subjective questions and manual grading are not implemented.
- Result publication is implemented per examination. Results remain hidden from students until explicitly published by an Administrator or the owning Examiner.
- API hardening includes per-IP login throttling, bounded request bodies, activity-event caps, production-only HSTS, development-only Swagger, secure password hashing, immediate JWT invalidation after deactivation/role changes, and protected administrator lifecycle rules.
- Deployment still requires HTTPS/TLS at the hosting platform or reverse proxy, strong deployment-managed secrets, restricted network/database access, backups, log retention, dependency updates, monitoring and load/security testing. Access tokens are held in browser localStorage in this MVP; this remains exposed to any successful same-origin XSS, so do not add untrusted HTML rendering and consider an HttpOnly-cookie/BFF design for a production deployment.

## Troubleshooting

- **Database connection refused:** confirm the PostgreSQL Windows service is running and port `5432` is listening.
- **Login fails:** check the unique Development demo password chosen during setup and make sure the demo seeder ran against an empty database. Existing databases retain their existing account hashes. If the rate limit is reached, wait for the one-minute window to reset.
- **CORS error:** verify the frontend URL matches `Frontend:Origin` in configuration (default `http://localhost:5173`).
- **JWT key error:** rerun the setup script or set `Jwt:Key` in User Secrets.
- **Migration error:** run `dotnet restore`, then rerun `dotnet ef database update`.
- **Frontend API error:** verify backend is listening on `http://localhost:5194` and check `frontend/.env`.
