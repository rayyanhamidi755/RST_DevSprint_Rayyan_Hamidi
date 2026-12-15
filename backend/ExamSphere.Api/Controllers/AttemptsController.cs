using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/attempts")]
[Authorize(Roles = Roles.Student)]
public sealed class AttemptsController(AttemptService attempts) : ControllerBase
{
    private Guid StudentId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost("exams/{examId:guid}/start")]
    public async Task<ActionResult<AttemptDto>> Start(Guid examId) => Ok(await attempts.StartAsync(examId, StudentId));

    [HttpGet("{attemptId:guid}")]
    public async Task<ActionResult<AttemptDto>> Get(Guid attemptId) => Ok(await attempts.GetAttemptAsync(attemptId, StudentId));

    [HttpPut("{attemptId:guid}/answers")]
    public async Task<IActionResult> SaveAnswer(Guid attemptId, SaveAnswerRequest request)
    {
        await attempts.SaveAnswerAsync(attemptId, StudentId, request);
        return NoContent();
    }

    [HttpPost("{attemptId:guid}/submit")]
    public async Task<ActionResult<SubmissionReceiptDto>> Submit(Guid attemptId) => Ok(await attempts.SubmitAsync(attemptId, StudentId));

    [HttpPost("{attemptId:guid}/events")]
    public async Task<IActionResult> RecordEvent(Guid attemptId, ActivityEventRequest request)
    {
        await attempts.RecordEventAsync(attemptId, StudentId, request);
        return Accepted();
    }
}
