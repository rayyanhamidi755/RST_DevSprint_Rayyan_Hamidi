using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/monitoring")]
[Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
public sealed class MonitoringController(DashboardService dashboard) : ControllerBase
{
    [HttpGet("events")]
    public async Task<ActionResult<List<ActivityDto>>> Events([FromQuery] Guid? examId)
    {
        var id = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var role = User.FindFirstValue(ClaimTypes.Role)!;
        return Ok(await dashboard.GetActivityAsync(examId, id, role));
    }
}
