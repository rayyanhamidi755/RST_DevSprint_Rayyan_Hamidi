# ExamSphere ER Model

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

## Main tables

| Table | Key fields |
|---|---|
| Users | Id, FullName, Email (unique), PasswordHash, Role, IsActive |
| Subjects | Id, Name, Code (unique), Description, IsActive |
| Questions | Id, SubjectId, Text, Difficulty, Marks |
| QuestionOptions | Id, QuestionId, Text, IsCorrect |
| Examinations | Id, SubjectId, CreatedById, StartsAtUtc, EndsAtUtc, DurationMinutes, TotalMarks, PassingMarks, IsPublished |
| ExamQuestions | Id, ExamId, QuestionId, SortOrder; unique ExamId+QuestionId |
| ExamAssignments | Id, ExamId, StudentId; unique ExamId+StudentId |
| ExamAttempts | Id, ExamId, StudentId, StartedAtUtc, DeadlineAtUtc, SubmittedAtUtc, Status |
| StudentAnswers | Id, ExamAttemptId, QuestionId, SelectedOptionId, UpdatedAtUtc; unique AttemptId+QuestionId |
| ExamActivityLogs | Id, ExamAttemptId, StudentId, EventType, Details, OccurredAtUtc |
| ExamResults | Id, ExamAttemptId (unique), ExamId, StudentId, Score, TotalMarks, Percentage, Passed |

Correct option data is stored in QuestionOptions and is never projected into the student attempt DTO.
