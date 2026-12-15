# ExamSphere Architecture

## System context

React provides role-specific user experiences. ASP.NET Core exposes a JWT-protected REST API. Entity Framework Core maps domain entities and queries to PostgreSQL through Npgsql.

```text
Browser (React + Vite)
       | HTTP/JSON + Bearer JWT
       v
ASP.NET Core middleware pipeline
       | authentication / authorization / CORS / errors
       v
Controllers -> Services -> AppDbContext (EF Core)
       |                              |
       |                              v
       +--------------------------> PostgreSQL

Background service -> expired-attempt scan -> EvaluationService
```

## Backend layers

- Controllers: HTTP routing, request/response status and identity extraction.
- Services: authentication, catalogue operations, exam rules, attempt lifecycle, evaluation and dashboard projections.
- Data: EF Core DbContext and design-time migration factory.
- Models: persistent entities.
- DTOs: public request/response contracts; student question DTOs never include `IsCorrect`.
- Middleware: centralized exception-to-ProblemDetails-style JSON responses.

## Key design decisions

1. **Server-authoritative scheduling:** `DateTime.UtcNow` on the backend validates exam windows and answer writes. The frontend countdown is display-only.
2. **Deadline formula:** `min(attempt start + configured duration, scheduled exam end)`; if no duration is configured, the scheduled end is used.
3. **Automatic finalization:** a hosted background service scans expired in-progress attempts every ten seconds. Submission/evaluation is idempotency-guarded by attempt state and a unique result index.
4. **Answer persistence:** answers are upserted by `(ExamAttemptId, QuestionId)` so refresh can restore them.
5. **Question secrecy:** student DTOs contain option IDs and text only; correct-answer flags are returned only to authenticated Administrator/Examiner question-bank APIs.
6. **Role checks:** role authorization is enforced on API routes and ownership/assignment checks are repeated in services.
7. **Password storage:** PBKDF2-SHA256 with a unique random salt and constant-time verification.
8. **JWT:** short-lived bearer token (8 hours) signed with a secret supplied through User Secrets/environment.
9. **Monitoring:** browser event APIs record best-effort signals; they cannot prove or fully prevent cheating.

## Roles

- Administrator: user administration, subjects, question bank, all exams/results/activity.
- Examiner: question bank, own exams, assigned-student management, own exam results/activity.
- Student: assigned published exams, own attempts and own results.
