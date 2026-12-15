# ExamSphere Entity Relationship Model

## Relationship overview

```text
Users (1) --------< Examinations (CreatedBy)
Users (1) --------< ExamAssignments >-------- (1) Examinations
Users (1) --------< ExamAttempts >------------ (1) Examinations
Subjects (1) -----< Questions
Subjects (1) -----< Examinations
Questions (1) ----< QuestionOptions
Questions (1) ----< ExamQuestions >----------- (1) Examinations
ExamAttempts (1) -< StudentAnswers >---------- (1) Questions
QuestionOptions (1) <---- StudentAnswers (selected option, optional)
ExamAttempts (1) -< ExamActivityLogs
ExamAttempts (1) ---- (0..1) ExamResults
Users (1) --------< ExamActivityLogs (Student)
```

## Tables and important fields

| Table | Important fields | Notes / constraints |
|---|---|---|
| `Users` | `Id`, `FullName`, `Email`, `PasswordHash`, `Role`, `IsActive`, `CreatedAtUtc` | Unique email; supported roles are Administrator, Examiner, Student. |
| `Subjects` | `Id`, `Name`, `Code`, `Description`, `IsActive`, `CreatedAtUtc` | Unique subject code. |
| `Questions` | `Id`, `SubjectId`, `Text`, `Difficulty`, `Marks`, `CreatedAtUtc` | Belongs to one subject. |
| `QuestionOptions` | `Id`, `QuestionId`, `Text`, `IsCorrect` | Four options and one correct option are enforced by service validation. |
| `Examinations` | `Id`, `Title`, `Description`, `SubjectId`, `CreatedById`, `StartsAtUtc`, `EndsAtUtc`, `DurationMinutes`, `TotalMarks`, `PassingMarks`, `IsPublished`, `CreatedAtUtc` | Subject and creator references are restricted from deletion. Total marks are computed from selected questions. |
| `ExamQuestions` | `Id`, `ExamId`, `QuestionId`, `SortOrder` | Unique `(ExamId, QuestionId)`; links selected bank questions to an exam. |
| `ExamAssignments` | `Id`, `ExamId`, `StudentId`, `AssignedAtUtc` | Unique `(ExamId, StudentId)`. |
| `ExamAttempts` | `Id`, `ExamId`, `StudentId`, `StartedAtUtc`, `DeadlineAtUtc`, `SubmittedAtUtc`, `Status` | Unique `(ExamId, StudentId)`; one attempt per student/exam. |
| `StudentAnswers` | `Id`, `ExamAttemptId`, `QuestionId`, `SelectedOptionId`, `UpdatedAtUtc` | Unique `(ExamAttemptId, QuestionId)`; selected option may be null. |
| `ExamActivityLogs` | `Id`, `ExamAttemptId`, `StudentId`, `EventType`, `Details`, `OccurredAtUtc` | Stores allow-listed browser activity events. |
| `ExamResults` | `Id`, `ExamAttemptId`, `ExamId`, `StudentId`, `Score`, `TotalMarks`, `Percentage`, `Passed`, `IsPublished`, `GeneratedAtUtc` | Unique `ExamAttemptId`; one result per attempt. `IsPublished` defaults to false. |

## Important foreign-key and index rules

- User email and subject code have unique indexes.
- Examination/question links and examination/student assignments are unique by their respective pairs.
- A student can have only one attempt for an examination (`ExamId + StudentId` unique).
- An attempt can have only one answer per question (`ExamAttemptId + QuestionId` unique).
- An attempt can have only one result (`ExamAttemptId` unique).
- Exam questions, assignments, attempts and results use restrictive/cascade relationships as configured in `AppDbContext`; consult the EF model for the authoritative delete behavior.
- Results are hidden by default using `ExamResults.IsPublished = false`. Publication is controlled by the result publication API.

Correct-answer data is stored in `QuestionOptions.IsCorrect`. Management question endpoints may return the flag to authorized Administrator/Examiner clients; student attempt DTOs intentionally omit it.
