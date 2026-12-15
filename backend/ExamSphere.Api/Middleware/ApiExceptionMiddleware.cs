using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace ExamSphere.Api.Middleware;

public sealed class ApiExceptionMiddleware(
    RequestDelegate next,
    ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted)
                throw;

            var (status, title) = ex switch
            {
                KeyNotFoundException =>
                    (StatusCodes.Status404NotFound, "Resource not found"),
                UnauthorizedAccessException =>
                    (StatusCodes.Status403Forbidden, "Forbidden"),
                InvalidOperationException =>
                    (StatusCodes.Status400BadRequest, "Invalid operation"),
                ArgumentException =>
                    (StatusCodes.Status400BadRequest, "Invalid request"),
                DbUpdateConcurrencyException =>
                    (StatusCodes.Status409Conflict, "Concurrency conflict"),
                DbUpdateException =>
                    (StatusCodes.Status409Conflict, "Database conflict"),
                _ =>
                    (StatusCodes.Status500InternalServerError, "Unexpected server error")
            };

            if (status >= StatusCodes.Status500InternalServerError)
            {
                logger.LogError(ex, "Unhandled API error");
            }
            else
            {
                logger.LogWarning(ex, "API request rejected: {Message}", ex.Message);
            }

            var detail = ex switch
            {
                DbUpdateConcurrencyException =>
                    "The record changed while this request was being saved. Refresh the page and try again.",
                DbUpdateException =>
                    "The requested change conflicts with existing database data.",
                _ when status == StatusCodes.Status500InternalServerError =>
                    "An unexpected error occurred. Check the server logs.",
                _ => ex.Message
            };

            context.Response.Clear();
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/problem+json";

            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                type = "about:blank",
                title,
                status,
                detail,
                traceId = context.TraceIdentifier
            }));
        }
    }
}
