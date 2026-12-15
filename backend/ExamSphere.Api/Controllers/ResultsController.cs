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
    public async Task<ActionResult<List<ResultDto>>> MyResults() => Ok(await dashboard.GetMyResultsAsync(UserId, Role));

    [HttpGet("exam/{examId:guid}")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<ActionResult<List<ResultDto>>> ExamResults(Guid examId)
    {
        var query = db.ExamResults.AsNoTracking().Include(x => x.ExamAttempt).ThenInclude(x => x!.Exam)
            .Include(x => x.ExamAttempt).ThenInclude(x => x!.Student).Where(x => x.ExamId == examId);
        if (Role == Roles.Examiner) query = query.Where(x => x.ExamAttempt!.Exam!.CreatedById == UserId);
        var rows = await query.OrderByDescending(x => x.Percentage).Select(x => new ResultDto(
            x.Id, x.ExamId, x.ExamAttempt!.Exam!.Title, x.StudentId, x.ExamAttempt.Student!.FullName,
            x.Score, x.TotalMarks, x.Percentage, x.Passed, x.GeneratedAtUtc)).ToListAsync();
        return Ok(rows);
    }
}
