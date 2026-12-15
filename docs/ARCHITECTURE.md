# ExamSphere Architecture

## System context

ExamSphere is a browser-based client/server application. React renders the role-specific experience. ASP.NET Core exposes the REST API, validates authentication and authorization, executes application rules and uses EF Core/Npgsql to persist data in PostgreSQL.

```text
+---------------------------+
| Browser                   |
| React 19 + Vite           |
| role-based application UI |
+-------------+-------------+
              |
              | HTTP / JSON
              | Authorization: Bearer JWT
              v
+-------------+-------------+
| ASP.NET Core 10 Web API   |
|                           |
| Middleware                |
| - error handling          |
| - security headers        |
| - CORS                    |
| - rate limiting           |
| - JWT authentication      |
| - authorization           |
|                           |
| Controllers               |
|       |                   |
|       v                   |
| Application services      |
| - Auth/Admin/Catalog      |
| - Exams/Attempts          |
| - Evaluation/Dashboard    |
+-------------+-------------+
              |
              | EF Core 10 / Npgsql
              v
+-------------+-------------+
| PostgreSQL                |
| users, exams, attempts,   |
| answers, activity, results|
+---------------------------+

Hosted service:
AttemptFinalizerService
  -> finds expired InProgress attempts
  -> EvaluationService finalizes them
```

## Backend responsibilities

| Area | Responsibility |
|---|---|
| Controllers | Define routes, bind DTOs, return HTTP status codes and extract authenticated identity. |
| Services | Enforce business rules, ownership, assignment, exam schedule, attempt deadlines, evaluation and dashboard projections. |
| Data | Configure EF Core entities, relationships, unique indexes and migration design-time support. |
| Models | Define persistent entities, roles and attempt statuses. |
| DTOs | Define API request/response contracts; student-facing DTOs are separate from management question DTOs. |
| Middleware | Convert expected application exceptions into bounded problem-style JSON responses. |
| Hosted service | Periodically find and finalize expired in-progress attempts. |

## Main request flows

### Authentication

1. Client posts email and password to `POST /api/auth/login`.
2. AuthService loads an active account and verifies the PBKDF2 password hash.
3. A signed JWT with issuer, audience, role and expiry claims is returned.
4. Each authenticated request validates the JWT and rechecks that the account remains active and its current role/email/name still match the claims.

### Examination attempt

1. Student requests `POST /api/attempts/exams/{examId}/start`.
2. AttemptService verifies that the exam is published, assigned to the student and inside its scheduled window.
3. The attempt deadline is `min(startedAtUtc + durationMinutes, endsAtUtc)`. If no duration is configured, the scheduled end applies.
4. The frontend sends answer updates to the API. StudentAnswer rows are upserted by the attempt/question key.
5. Refresh requests restore the attempt DTO and saved selections. Correct-answer flags are never included in this DTO.
6. Manual submit or server deadline finalization calls EvaluationService. A unique result per attempt and finalized attempt status prevent duplicate result creation.

### Result publication

1. EvaluationService generates an ExamResult with `IsPublished = false`.
2. An Administrator or the owning Examiner invokes the publication endpoint for the exam.
3. The API updates all currently evaluated results for that exam.
4. The Student `/api/results/my` query filters to the authenticated student's rows where `IsPublished = true`.

### Browser activity monitoring

The browser may send allow-listed events for tab visibility, focus, fullscreen, copy/paste and context-menu interactions. The server checks attempt ownership/state and limits activity rows. These events are stored as review signals, not as conclusive evidence of misconduct.

## Authorization boundaries

- Administrator: global management and review scope.
- Examiner: question bank access and ownership-limited examination, result and monitoring scope.
- Student: own assigned published examinations, own attempts, and own published results.
- Attempt endpoints are restricted to the Student role and include the Student ID from the validated identity rather than trusting a client-supplied owner ID.

## Key implementation decisions

1. **Server-authoritative time:** All schedule and deadline checks use backend UTC time. The browser countdown is display-only.
2. **UTC persistence:** Examination and attempt timestamps are persisted/handled in UTC; API clients should send ISO-8601 timestamps with an explicit offset.
3. **Automatic finalization:** A hosted service scans up to 100 expired attempts per cycle every ten seconds; attempt retrieval and submission paths also account for expiry.
4. **Idempotency protections:** A unique result index exists for `ExamAttemptId`; finalized attempts return a receipt rather than creating another result.
5. **Answer persistence:** `StudentAnswers` has a unique `(ExamAttemptId, QuestionId)` index. Selected options must belong to the referenced question.
6. **Correct-answer secrecy:** Management question DTOs can include `IsCorrect`; student attempt question DTOs only include option IDs and display text.
7. **Password storage:** PBKDF2-SHA256 using per-password random salts and constant-time hash comparison.
8. **JWT validation:** Issuer, audience, signature, expiry and HMAC-SHA256 algorithm are validated. The signing key is supplied from User Secrets/environment configuration.
9. **CORS:** Development permits the configured frontend origin plus the two local Vite origins. Non-Development uses only the configured frontend origin.
10. **Operational limits:** Login is rate-limited per source IP in process memory; request bodies and per-attempt event counts are bounded.

## Known architectural limitations

- Browser access tokens are stored in localStorage, which increases exposure if same-origin XSS occurs.
- The in-memory login limiter is not shared across instances.
- There is no refresh-token rotation, MFA, email verification or password reset workflow.
- The current implementation is an MVP, not a horizontally scaled or penetration-tested production system.
