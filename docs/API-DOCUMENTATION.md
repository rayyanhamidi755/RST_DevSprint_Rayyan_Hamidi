# ExamSphere API Guide

Base URL: `http://localhost:5194/api`

Login with `POST /auth/login` and send the returned token in `Authorization: Bearer <token>` for protected requests.

## Authentication

### POST `/auth/login`

Request:
```json
{ "email": "admin@examsphere.local", "password": "ExamSphere@123" }
```

Response contains `token`, `expiresAtUtc` and a role-bearing `user` object.

### GET `/auth/me`
Returns the authenticated user's id, name, email and role.

## Administration

- GET `/admin/overview`
- GET `/admin/users?role=Student`
- POST `/admin/users`
- PUT `/admin/users/{id}` with `fullName`, `email`, `password`, `role`
- PATCH `/admin/users/{id}/status` with `{ "isActive": false }`

## Catalogue

- GET `/subjects`
- POST `/subjects` with `{ "name": "Data Structures", "code": "CS201", "description": "..." }` (Administrator)
- PUT `/subjects/{id}` (Administrator)

- PATCH `/subjects/{id}/deactivate` (Administrator)
- GET `/questions?subjectId={guid}` (Administrator/Examiner)
- POST `/questions` with `subjectId`, `text`, `difficulty`, `marks`, and four `{ text, isCorrect }` options (exactly one correct)
- PUT `/questions/{id}` to update an unused question
- DELETE `/questions/{id}` to delete an unused question; questions already linked to exams are protected

## Examinations

- GET `/exams` (role-filtered)
- GET `/exams/{id}`
- POST `/exams` (Administrator/Examiner): `title`, `description`, `subjectId`, `questionIds`, `studentIds`, `startsAtUtc`, `endsAtUtc`, `durationMinutes`, `passingMarks`, `isPublished`.
- PATCH `/exams/{id}/publish` (Administrator or owning Examiner): `{ "isPublished": true }`
- POST `/exams/{id}/assign` (Administrator or owning Examiner): `{ "studentIds": ["guid"] }`

The server computes total marks from the selected questions. Start/end timestamps should be ISO-8601 timestamps with a UTC offset.

## Student attempts

- POST `/attempts/exams/{examId}/start`
- GET `/attempts/{attemptId}`
- PUT `/attempts/{attemptId}/answers` with `{ "questionId": "guid", "selectedOptionId": "guid-or-null" }`
- POST `/attempts/{attemptId}/submit`
- POST `/attempts/{attemptId}/events` with `{ "eventType": "tab-hidden", "details": "..." }`

Allowed monitoring event types: `tab-hidden`, `window-blur`, `fullscreen-exit`, `copy`, `paste`, `context-menu`.

The server checks assignment, publication, schedule, ownership and attempt deadline. Student-facing attempt DTOs omit correct-answer flags.

## Results and monitoring

- GET `/results/my`
- GET `/results/exam/{examId}` (Administrator/owning Examiner)
- GET `/monitoring/events?examId={guid}` (Administrator/Examiner; examiner results are limited to exams they created)

## Error responses

The API returns JSON problem responses with `title`, `status`, `detail` and `traceId`. Expected status codes include 400 for invalid business requests, 401 for missing/invalid authentication, 403 for forbidden access, 404 for missing resources, 409 for database conflicts and 500 for unexpected server errors.
