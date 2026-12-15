using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/results")]
[Authorize]
public sealed class ResultsController(DashboardService dashboard, AppDbContext db) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Role => User.FindFirstValue(ClaimTypes.Role)!;

    [HttpGet("my")]
    public async Task<ActionResult<List<ResultDto>>> MyResults() =>
        Ok(await dashboard.GetMyResultsAsync(UserId, Role));

    [HttpGet("exam/{examId:guid}")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<ActionResult<List<ResultDto>>> ExamResults(Guid examId)
    {
        var exam = await db.Examinations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == examId);
        if (exam is null)
            return NotFound(new { message = "Examination not found." });
        if (Role == Roles.Examiner && exam.CreatedById != UserId)
            return Forbid();

        var rows = await db.ExamResults.AsNoTracking()
            .Where(x => x.ExamId == examId)
            .OrderByDescending(x => x.Percentage)
            .Select(x => new ResultDto(
                x.Id,
                x.ExamId,
                exam.Title,
                x.StudentId,
                x.ExamAttempt!.Student!.FullName,
                x.Score,
                x.TotalMarks,
                x.Percentage,
                x.Passed,
                x.IsPublished,
                x.GeneratedAtUtc))
            .ToListAsync();

        return Ok(rows);
    }

    // Publish or hide every evaluated result for one examination.
    [HttpPatch("exam/{examId:guid}/publication")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<ActionResult<ResultPublicationResponseDto>> SetExamResultsPublication(
        Guid examId,
        PublishExamResultsRequest request)
    {
        var exam = await db.Examinations
            .SingleOrDefaultAsync(x => x.Id == examId);
        if (exam is null)
            return NotFound(new { message = "Examination not found." });
        if (Role == Roles.Examiner && exam.CreatedById != UserId)
            return Forbid();

        var results = await db.ExamResults
            .Where(x => x.ExamId == examId)
            .ToListAsync();

        if (results.Count == 0)
            return BadRequest(new { message = "There are no evaluated results to publish for this examination." });

        foreach (var result in results)
            result.IsPublished = request.IsPublished;

        await db.SaveChangesAsync();

        return Ok(new ResultPublicationResponseDto(
            examId,
            request.IsPublished,
            results.Count));
    }
}
