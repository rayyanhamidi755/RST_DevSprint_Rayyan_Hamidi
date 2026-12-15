using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/exams")]
[Authorize]
public sealed class ExaminationsController(
    ExamService exams,
    AttemptService attempts
) : ControllerBase
{
    private Guid UserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private string Role =>
        User.FindFirstValue(ClaimTypes.Role)!;

    // GET: api/exams
    [HttpGet]
    public async Task<ActionResult<List<ExamDto>>> GetAll()
    {
        if (Role == Roles.Student)
            return Ok(await attempts.GetMyExamsAsync(UserId));

        return Ok(await exams.GetExamsAsync(UserId, Role));
    }

    // GET: api/exams/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ExamDto>> Get(Guid id)
    {
        var exam = await exams.GetExamAsync(id, UserId, Role);

        return exam is null ? NotFound() : Ok(exam);
    }

    // POST: api/exams
    [HttpPost]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<ActionResult<ExamDto>> Create(
        CreateExamRequest request)
    {
        var exam = await exams.CreateAsync(UserId, request);

        return CreatedAtAction(
            nameof(Get),
            new { id = exam.Id },
            exam
        );
    }

    // PUT: api/exams/{id}
    // Update examination details
    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<ActionResult<ExamDto>> Update(
        Guid id,
        UpdateExamRequest request)
    {
        var exam = await exams.UpdateAsync(
            id,
            UserId,
            Role,
            request
        );

        return Ok(exam);
    }

    // DELETE: api/exams/{id}
    // Delete eligible draft examinations
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await exams.DeleteAsync(id, UserId, Role);

        return NoContent();
    }

    // PATCH: api/exams/{id}/publish
    [HttpPatch("{id:guid}/publish")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<IActionResult> SetPublished(
        Guid id,
        PublishExamRequest request)
    {
        await exams.SetPublishedAsync(
            id,
            UserId,
            Role,
            request.IsPublished
        );

        return NoContent();
    }

    // POST: api/exams/{id}/assign
    [HttpPost("{id:guid}/assign")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<IActionResult> Assign(
        Guid id,
        AssignStudentsRequest request)
    {
        await exams.AssignAsync(
            id,
            UserId,
            Role,
            request.StudentIds ?? []
        );

        return NoContent();
    }
}