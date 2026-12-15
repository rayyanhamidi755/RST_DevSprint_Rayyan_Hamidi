using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
public sealed class StudentsController(AdminService admin) : ControllerBase
{
    [HttpGet("students")]
    public async Task<ActionResult<List<UserSummaryDto>>> Students() => Ok(await admin.GetUsersAsync(Roles.Student));
}
