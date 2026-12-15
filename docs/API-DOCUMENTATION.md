# ExamSphere API Documentation

This document describes the HTTP API implemented by the ASP.NET Core application. The interactive Swagger/OpenAPI page is available at `http://localhost:5194/swagger` while the API runs in the **Development** environment.

## Base URL and authentication

Default local base URL:

```text
http://localhost:5194/api
```

The login endpoint is public. All other application endpoints require a valid JWT unless stated otherwise. Send the token in the request header:

```http
Authorization: Bearer <access-token>
Content-Type: application/json
```

### Login

`POST /auth/login`

Request:

```json
{
  "email": "admin@examsphere.local",
  "password": "<the Development password configured during setup>"
}
```

Success response (`200 OK`, abbreviated):

```json
{
  "token": "<jwt>",
  "expiresAtUtc": "<UTC timestamp>",
  "user": {
    "id": "<guid>",
    "fullName": "System Administrator",
    "email": "admin@examsphere.local",
    "role": "Administrator",
    "isActive": true
  }
}
```

Invalid credentials return `401 Unauthorized`. Login is limited to 20 requests per source IP per minute; requests beyond the limit return `429 Too Many Requests`.

`GET /auth/me` — any authenticated role. Returns the current user's ID, name, email and role.

## Roles and authorization model

| Role | Scope |
|---|---|
| Administrator | User management, all examinations, subjects, question bank, all results and all monitoring events. |
| Examiner | Question bank and examinations created by that Examiner; results and activity are restricted to those owned examinations. |
| Student | Assigned, published examinations; own attempts; own published results only. |

The API checks role at the controller/policy level and applies ownership, assignment and attempt-owner checks in service logic. A hidden UI control is not an authorization boundary.

## Endpoint inventory

`{id}`, `{examId}` and `{attemptId}` are GUID values. All paths below are relative to `/api`.

### Authentication

| Method | Route | Access | Success |
|---|---|---|---|
| POST | `/auth/login` | Public; rate limited | `200` with JWT; `401` for invalid credentials |
| GET | `/auth/me` | Any authenticated role | `200` current identity |

### Dashboard and administration

| Method | Route | Access | Purpose / success |
|---|---|---|---|
| GET | `/dashboard/overview` | Administrator, Examiner | `200` overview; Examiner results are scoped to owned exams |
| GET | `/admin/overview` | Administrator | `200` administrator overview |
| GET | `/admin/users?role=Student` | Administrator | `200` user list; `role` query is optional |
| POST | `/admin/users` | Administrator | `201` created user |
| PUT | `/admin/users/{id}` | Administrator | `200` updated name, email and role; password is unchanged |
| PATCH | `/admin/users/{id}/status` | Administrator | `204` status updated; body: `{ "isActive": false }` |
| GET | `/users/students` | Administrator, Examiner | `200` student list used for exam assignment |

Create user request:

```json
{
  "fullName": "Demo Student",
  "email": "student2@example.test",
  "password": "<at-least-12-characters>",
  "role": "Student"
}
```

Update user request:

```json
{
  "fullName": "Updated Student",
  "email": "student2@example.test",
  "role": "Student"
}
```

Only `Administrator`, `Examiner` and `Student` are valid roles. An Administrator cannot deactivate their own account, change their own role, or deactivate/demote the last active Administrator.

### Subjects and question bank

| Method | Route | Access | Purpose / success |
|---|---|---|---|
| GET | `/subjects` | Any authenticated role | `200` active subjects |
| POST | `/subjects` | Administrator | `201` create subject |
| PUT | `/subjects/{id}` | Administrator | `200` update subject |
| PATCH | `/subjects/{id}/deactivate` | Administrator | `204` deactivate subject |
| GET | `/questions?subjectId={guid}` | Administrator, Examiner | `200` question bank; filter optional |
| POST | `/questions` | Administrator, Examiner | `201` create MCQ |
| PUT | `/questions/{id}` | Administrator, Examiner | `200` update an unused question |
| DELETE | `/questions/{id}` | Administrator, Examiner | `204` delete an unused question |

Subject request:

```json
{
  "name": "Data Structures",
  "code": "CS201",
  "description": "Core data structures"
}
```

MCQ create/update request:

```json
{
  "subjectId": "<subject-guid>",
  "text": "Which data structure follows FIFO?",
  "difficulty": "Easy",
  "marks": 2,
  "options": [
    { "text": "Stack", "isCorrect": false },
    { "text": "Queue", "isCorrect": true },
    { "text": "Tree", "isCorrect": false },
    { "text": "Graph", "isCorrect": false }
  ]
}
```

Validation requires exactly four options and exactly one correct option. Difficulty must be `Easy`, `Medium` or `Hard`; marks must be greater than zero and at most 100. A question already linked to an examination cannot be edited or deleted. Correct-answer flags appear only in the authenticated question-bank response; they are omitted from student attempt DTOs.

### Examinations

| Method | Route | Access | Purpose / success |
|---|---|---|---|
| GET | `/exams` | Any authenticated role | `200` role-filtered list |
| GET | `/exams/{id}` | Any authenticated role | `200` allowed exam details; `404` when missing/out of scope |
| POST | `/exams` | Administrator, Examiner | `201` create examination |
| PUT | `/exams/{id}` | Administrator, owning Examiner | `200` update examination before any attempt exists |
| DELETE | `/exams/{id}` | Administrator, owning Examiner | `204` delete an unpublished exam with no attempts |
| PATCH | `/exams/{id}/publish` | Administrator, owning Examiner | `204` publish/unpublish exam; body below |
| POST | `/exams/{id}/assign` | Administrator, owning Examiner | `204` assign students; body below |

Create/update examination request:

```json
{
  "title": "Data Structures Assessment",
  "description": "Unit assessment",
  "subjectId": "<subject-guid>",
  "questionIds": ["<question-guid>"],
  "studentIds": ["<student-guid>"],
  "startsAtUtc": "2030-01-10T09:00:00Z",
  "endsAtUtc": "2030-01-10T10:00:00Z",
  "durationMinutes": 45,
  "passingMarks": 1,
  "isPublished": true
}
```

- `startsAtUtc` and `endsAtUtc` are ISO-8601 timestamps with an explicit UTC offset; the API stores UTC.
- `durationMinutes` is optional; when omitted, the scheduled end is the deadline.
- The server derives `totalMarks` from selected questions; clients do not supply it.
- Questions must belong to the selected active subject. Assigned IDs must be active Student accounts.
- An exam cannot be edited after an attempt exists. Deletion is restricted to unpublished exams with no attempts.

Publish request:

```json
{ "isPublished": true }
```

Assign request:

```json
{ "studentIds": ["<student-guid>"] }
```

List visibility: Administrators see all exams; Examiners see exams they created; Students see only assigned and published exams. Student-facing exam DTOs omit management-only question IDs, student assignment IDs and assigned-student counts.

### Student attempt and answer workflow

All routes in this subsection require the **Student** role and are scoped to the authenticated student's attempt.

| Method | Route | Purpose / success |
|---|---|---|
| POST | `/attempts/exams/{examId}/start` | Start or resume the student's attempt; `200` |
| GET | `/attempts/{attemptId}` | Restore attempt and saved answers; `200` |
| PUT | `/attempts/{attemptId}/answers` | Save/update an answer; `204` |
| POST | `/attempts/{attemptId}/submit` | Finalize attempt and return a receipt; `200` |
| POST | `/attempts/{attemptId}/events` | Record allow-listed browser activity; `202` |

Save answer request:

```json
{
  "questionId": "<question-guid>",
  "selectedOptionId": "<option-guid-or-null>"
}
```

Activity event request:

```json
{
  "eventType": "tab-hidden",
  "details": "The examination tab lost visibility."
}
```

Allowed event types: `tab-hidden`, `window-blur`, `fullscreen-exit`, `copy`, `paste`, `context-menu`.

Start is blocked before the scheduled start or at/after scheduled end. The deadline is the earlier of `startedAtUtc + durationMinutes` and `endsAtUtc`. The server clock is authoritative. The frontend countdown is not used to authorize saving/submission. A background service checks expired attempts every ten seconds, and request handlers also enforce the deadline. One attempt is permitted per student per examination. Repeated submission of a finalized attempt returns a receipt and does not create another result.

Submission receipt example:

```json
{
  "attemptId": "<attempt-guid>",
  "status": "Submitted",
  "message": "Your submission has been recorded. Your result will appear here after the examiner publishes it."
}
```

The receipt does not include score or percentage. Student attempt questions include option IDs/text and the saved selection, never `isCorrect`.

### Results and publication

| Method | Route | Access | Purpose / success |
|---|---|---|---|
| GET | `/results/my` | Any authenticated role | `200` results in the caller's permitted scope |
| GET | `/results/exam/{examId}` | Administrator, owning Examiner | `200` all results for the examination, including unpublished results |
| PATCH | `/results/exam/{examId}/publication` | Administrator, owning Examiner | `200` publish/unpublish all evaluated results for an examination |

`GET /results/my` behaviour:

- Student: only their own published results.
- Examiner: results for examinations they created, including publication state.
- Administrator: all results.

Publish/unpublish request:

```json
{ "isPublished": true }
```

Response:

```json
{
  "examId": "<exam-guid>",
  "isPublished": true,
  "updatedResults": 3
}
```

Results are generated after attempt finalization with `IsPublished = false`. The publication operation updates all currently evaluated results for that examination. A request returns `400` when the examination has no evaluated results. Students cannot retrieve unpublished scores through `/results/my` or the submission receipt.

### Monitoring

| Method | Route | Access | Purpose / success |
|---|---|---|---|
| GET | `/monitoring/events?examId={guid}` | Administrator, Examiner | `200` activity event list; `examId` filter optional |

Administrators can review all events. Examiners are restricted to examinations they created. The endpoint returns at most 250 recent events. Browser activity monitoring is best-effort and is not proof of cheating.

## Error format and status codes

The centralized exception middleware returns `application/problem+json` for application exceptions:

```json
{
  "type": "about:blank",
  "title": "Invalid operation",
  "status": 400,
  "detail": "A readable explanation of the rejected request.",
  "traceId": "<request-trace-id>"
}
```

| Status | Meaning |
|---|---|
| 200 | Successful read, login, or operation returning a body |
| 201 | Resource created |
| 202 | Activity event accepted |
| 204 | Successful update/delete/answer save with no response body |
| 400 | Validation or business-rule failure |
| 401 | Missing/invalid/expired JWT or invalid login |
| 403 | Authenticated identity lacks role/ownership permission |
| 404 | Requested resource not found or intentionally hidden by scope |
| 409 | Database constraint or concurrency conflict |
| 413 | Request body exceeds the configured request-size limit |
| 429 | Login rate limit exceeded |
| 500 | Unexpected server error; inspect server logs using `traceId` |

Automatic model validation can also return `400`. Unexpected server exceptions are logged server-side; the response does not expose stack traces.

## Postman verification

Import `postman/ExamSphere.postman_collection.json` and `postman/ExamSphere Local.postman_environment.json`. Set the environment's `demoPassword` value to the password chosen during local setup. Follow [`POSTMAN-TESTING.md`](POSTMAN-TESTING.md) for the ordered end-to-end workflow and negative-path checks.
