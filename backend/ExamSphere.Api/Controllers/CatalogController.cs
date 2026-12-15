using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public sealed class CatalogController(CatalogService catalog) : ControllerBase
{
    [HttpGet("subjects")]
    public async Task<ActionResult<List<SubjectDto>>> Subjects() => Ok(await catalog.GetSubjectsAsync());

    [HttpPost("subjects")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<SubjectDto>> CreateSubject(CreateSubjectRequest request)
    {
        var subject = await catalog.CreateSubjectAsync(request);
        return Created($"/api/subjects/{subject.Id}", subject);
    }

    [HttpPut("subjects/{id:guid}")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<SubjectDto>> UpdateSubject(Guid id, CreateSubjectRequest request)
    {
        var subject = await catalog.UpdateSubjectAsync(id, request);
        return subject is null ? NotFound() : Ok(subject);
    }

    [HttpPatch("subjects/{id:guid}/deactivate")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<IActionResult> DeactivateSubject(Guid id) =>
        await catalog.DeactivateSubjectAsync(id) ? NoContent() : NotFound();

    [HttpGet("questions")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<ActionResult<List<QuestionDto>>> Questions([FromQuery] Guid? subjectId) => Ok(await catalog.GetQuestionsAsync(subjectId));

    [HttpPost("questions")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<ActionResult<QuestionDto>> CreateQuestion(CreateQuestionRequest request)
    {
        var question = await catalog.CreateQuestionAsync(request);
        return Created($"/api/questions/{question.Id}", question);
    }

    [HttpPut("questions/{id:guid}")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<ActionResult<QuestionDto>> UpdateQuestion(Guid id, CreateQuestionRequest request)
    {
        var question = await catalog.UpdateQuestionAsync(id, request);
        return question is null ? NotFound() : Ok(question);
    }

    [HttpDelete("questions/{id:guid}")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Examiner)]
    public async Task<IActionResult> DeleteQuestion(Guid id) =>
        await catalog.DeleteQuestionAsync(id) ? NoContent() : NotFound();
}
