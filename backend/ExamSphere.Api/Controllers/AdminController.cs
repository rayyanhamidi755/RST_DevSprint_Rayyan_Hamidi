using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Administrator)]
public sealed class AdminController(AdminService admin, DashboardService dashboard) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<OverviewDto>> Overview()
    {
        var id = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        return Ok(await dashboard.GetOverviewAsync(id, Roles.Administrator));
    }

    [HttpGet("users")]
    public async Task<ActionResult<List<UserSummaryDto>>> Users([FromQuery] string? role) => Ok(await admin.GetUsersAsync(role));

    [HttpPost("users")]
    public async Task<ActionResult<UserSummaryDto>> CreateUser(CreateUserRequest request)
    {
        var user = await admin.CreateUserAsync(request);
        return Created($"/api/admin/users/{user.Id}", user);
    }

    [HttpPut("users/{id:guid}")]
    public async Task<ActionResult<UserSummaryDto>> UpdateUser(Guid id, UpdateUserRequest request)
    {
        var actorId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        var user = await admin.UpdateUserAsync(id, actorId, request);
        return user is null ? NotFound() : Ok(user);
    }

    [HttpPatch("users/{id:guid}/status")]
    public async Task<IActionResult> SetUserStatus(Guid id, UpdateUserStatusRequest request)
    {
        var actorId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        return await admin.SetUserActiveAsync(id, actorId, request.IsActive) ? NoContent() : NotFound();
    }
}
