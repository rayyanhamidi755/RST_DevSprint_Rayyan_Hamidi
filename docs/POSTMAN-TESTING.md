# Postman Test Guide

## Files

Import these two files into Postman:

1. `postman/ExamSphere.postman_collection.json`
2. `postman/ExamSphere Local.postman_environment.json`

Select the **ExamSphere Local** environment before sending requests or running the collection.

## Configure the environment

Set these values in the selected environment:

| Variable | Default | Purpose |
|---|---|---|
| `baseUrl` | `http://localhost:5194/api` | Local API base URL |
| `demoPassword` | Empty | The Development password chosen in `scripts/setup.ps1` |

Do not commit or export the environment after putting a real password into it. The environment file included in the repository contains an empty password field intentionally.

The collection manages the following values automatically from successful responses: JWT token, subject/question/exam/student/user/attempt IDs, option ID, temporary subject code, and generated schedule timestamps. Do not manually edit those values unless running an individual request outside the complete sequence.

## Before running

Run this collection only against a disposable/local Development database. It creates a demonstration subject, question, examination, attempt, result and a temporary user. Temporary CRUD test resources are deactivated or deleted where the API allows it; the main exam and its attempt/result are retained so the result-publication workflow can be verified.

1. Ensure PostgreSQL is running and the `examsphere_db` database has been migrated.
2. Start the backend using `dotnet run --project .\backend\ExamSphere.Api\ExamSphere.Api.csproj`.
3. Confirm `http://localhost:5194/health` returns a healthy response.
4. Confirm the three Development demo users have been seeded.
5. Set `demoPassword` in the Postman environment.

## Recommended execution

Run the entire collection from top to bottom using **Collection Runner**. The requests are deliberately ordered because later requests use IDs and JWTs captured by earlier test scripts.

| Folder | What it verifies |
|---|---|
| Authentication | Administrator login and `/auth/me`; captures the JWT and Admin ID. |
| Administration and catalogue | Dashboard, user/student lists, subjects, MCQ creation; captures subject, question, correct-option and student IDs. |
| Examinations | Creates a currently-open examination and a future-scheduled exam; captures exam IDs and UTC timestamps. |
| Student attempt workflow | Logs in as Student, starts/resumes an attempt, checks student DTO secrecy, saves an answer, records an activity event, submits and retries submission. |
| Results and monitoring | Administrator result listing and monitoring-event retrieval. |
| Examiner dashboard and authorization scope | Examiner dashboard, owned examination list, monitoring access, and rejection of an Administrator-only route (403). |
| Verification / negative paths | Missing-token request (401), wrong-role request (403), invalid three-option MCQ (400), future-scheduled start (400), and repeated finalized submission. |
| User management CRUD | Creates a temporary student, updates its details and deactivates it. |
| Subject management CRUD | Creates a uniquely coded temporary subject, updates it and deactivates it. |
| Question management CRUD | Creates, updates and deletes a standalone question that is not linked to an examination. |
| Examination management CRUD | Updates a future-scheduled draft, assigns students, publishes/unpublishes and deletes it while it has no attempts. |
| Result publication workflow | Confirms the student cannot see the score before publication, publishes all exam results, confirms the student can see the score, then unpublishes and confirms it is hidden again. |

## Important test behaviour

- The main exam uses a start time just before the collection starts and an end time about two hours later. This lets the attempt workflow start immediately.
- The future-scheduled exam starts about 24 hours later and is used to test server-side start-window enforcement and safe draft editing/deletion.
- The MCQ correct option is captured from the created question response. The student attempt response is checked to ensure it does not include an `isCorrect` property.
- The collection deliberately uses dynamic email and subject-code values to reduce duplicate conflicts when run more than once.
- The temporary question is deleted only after the collection confirms it is not linked to an exam.
- The future exam is published and unpublished for API coverage, then deleted while it has no attempts. The main exam and its result remain available for review.
- The result publication test depends on the student attempt having been submitted successfully earlier in the collection.

## Expected negative-path outcomes

| Scenario | Expected status | Reason |
|---|---:|---|
| Call an Administrator endpoint without a bearer token | 401 | No authenticated identity |
| Call an Administrator endpoint with a Student token | 403 | Wrong role |
| Create an MCQ with only three options | 400 | MCQ validation requires exactly four options |
| Start before scheduled start time | 400 | Server rejects attempts outside the schedule |
| Submit an already finalized attempt again | 200 receipt | Retry is idempotent; no duplicate result should be generated |

## Interpreting failures

- `401` at login usually means `demoPassword` does not match the local seeded accounts.
- `401` on a protected route usually means no token was captured or the token expired.
- `403` is expected for the wrong-role negative-path request; it is not a test failure if the assertion passes.
- `400` on a positive request usually indicates a validation or schedule precondition was not met. Inspect the JSON `detail` field.
- `409` indicates a database uniqueness, foreign-key or concurrency conflict.
- If a collection is run starting from a middle folder, required variables may not exist. Run the complete collection from the beginning or populate the required IDs manually.

The collection is an executable smoke-test workflow, not a substitute for a full regression, penetration or load test.
