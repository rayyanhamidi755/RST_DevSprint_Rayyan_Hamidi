# ExamSphere API Guide

Base URL: `http://localhost:5194/api`

Login with `POST /auth/login` and send the returned token in `Authorization: Bearer <token>` for protected requests.

## Authentication

### POST `/auth/login`

Request:
```json
{ "email": "admin@examsphere.local", "password": "<your configured Development demo password>" }
```

Response contains `token`, `expiresAtUtc` and a role-bearing `user` object.

### GET `/auth/me`
Returns the authenticated user's id, name, email and role.

## Administration

- GET `/admin/overview`
- GET `/admin/users?role=Student`
- POST `/admin/users`
- PUT `/admin/users/{id}` with `fullName`, `email`, and `role` (updates account details; it does not change the password)
- PATCH `/admin/users/{id}/status` with `{ "isActive": false }`

## Catalogue

- GET `/subjects`
- POST `/subjects` with `{ "name": "Data Structures", "code": "CS201", "description": "..." }` (Administrator)
- PUT `/subjects/{id}` (Administrator)

- PATCH `/subjects/{id}/deactivate` (Administrator)
- GET `/questions?subjectId={guid}` (Administrator/Examiner)
- POST `/questions` with `subjectId`, `text`, `difficulty`, `marks`, and four `{ text, isCorrect }` options (exactly one correct)
- PUT `/questions/{id}` to update an unused question, including its four option texts and correct-answer flag; questions already linked to an examination are protected
- DELETE `/questions/{id}` to delete an unused question; questions already linked to exams are protected

## Examinations

- GET `/exams` (role-filtered)
- GET `/exams/{id}`
- POST `/exams` (Administrator/Examiner): `title`, `description`, `subjectId`, `questionIds`, `studentIds`, `startsAtUtc`, `endsAtUtc`, `durationMinutes`, `passingMarks`, `isPublished`.
- PUT `/exams/{id}` (Administrator or owning Examiner) to update examination details.
- DELETE `/exams/{id}` (Administrator or owning Examiner) to delete an unpublished examination with no attempts.
- PATCH `/exams/{id}/publish` (Administrator or owning Examiner): `{ "isPublished": true }`
- POST `/exams/{id}/assign` (Administrator or owning Examiner): `{ "studentIds": ["guid"] }`

The server computes total marks from the selected questions. Start/end timestamps should be ISO-8601 timestamps with a UTC offset.

## Student attempts

- POST `/attempts/exams/{examId}/start`
- GET `/attempts/{attemptId}`
- PUT `/attempts/{attemptId}/answers` with `{ "questionId": "guid", "selectedOptionId": "guid-or-null" }`
- POST `/attempts/{attemptId}/submit` (returns a submission receipt; score details are withheld until publication)
- POST `/attempts/{attemptId}/events` with `{ "eventType": "tab-hidden", "details": "..." }`

Allowed monitoring event types: `tab-hidden`, `window-blur`, `fullscreen-exit`, `copy`, `paste`, `context-menu`.

The server checks assignment, publication, schedule, ownership and attempt deadline. Student-facing attempt DTOs omit correct-answer flags.

## Results and monitoring

- GET `/results/my`
- GET `/results/exam/{examId}` (Administrator/owning Examiner)
- GET `/monitoring/events?examId={guid}` (Administrator/Examiner; examiner results are limited to exams they created)

## Error responses

The API returns JSON problem responses with `title`, `status`, `detail` and `traceId`. Expected status codes include 400 for invalid business requests, 401 for missing/invalid authentication, 403 for forbidden access, 404 for missing resources, 409 for database conflicts and 500 for unexpected server errors.


## Result publication workflow

Results are generated automatically when an attempt is submitted, but they are hidden from students by default (`isPublished: false`). Administrators and the Examiner who owns an examination can view all evaluated results and publish or unpublish the examination's results as a group.

| Method | Endpoint | Access | Purpose |
|---|---|---|---|
| GET | `/api/results/my` | Authenticated | Students receive published results only; Administrators and Examiners receive results within their management scope. |
| GET | `/api/results/exam/{examId}` | Administrator, owning Examiner | View all evaluated results for an examination, including hidden results. |
| PATCH | `/api/results/exam/{examId}/publication` | Administrator, owning Examiner | Publish or unpublish all evaluated results for an examination. |

Publication request:

```json
{ "isPublished": true }
```

Publication response:

```json
{ "examId": "<guid>", "isPublished": true, "updatedResults": 3 }
```

The student submission endpoint returns a submission receipt only. It does not return score or percentage before publication.

## Dashboard overview

`GET /api/dashboard/overview` is available to Administrators and Examiners. Examiner counts, attempts, results and activity are scoped to examinations created by that Examiner. The response includes upcoming/active/completed exam counts, pass/fail counts, monitoring event counts, examination-wise participation and recent student activity.


## Security behaviour

- Login is limited to 20 attempts per source IP per minute; excess requests return HTTP 429.
- Access tokens are JWT bearer tokens with issuer, audience, signature and expiry validation. Every authenticated request also verifies that the account is active and that its current role, email and name still match the JWT claims.
- Passwords are stored as PBKDF2-SHA256 hashes with per-password random salts and constant-time verification. Unknown/inactive accounts use a dummy hash check to reduce timing-based account enumeration. New accounts require passwords of at least 12 characters.
- Administrator APIs are role-protected. An administrator cannot deactivate their own account, demote their own role, or deactivate/demote the last active administrator.
- Student attempt APIs scope all reads and writes to the authenticated student. Correct-answer flags are not included in student-facing question responses.
- Activity events are allow-listed and capped at 300 records per attempt.
- Swagger is enabled only in Development. Production deployments must use HTTPS and deployment-managed secrets.
