using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using ExamSphere.Api.Data;
using ExamSphere.Api.Middleware;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Database connection string is missing. Run scripts/setup.ps1 or set ConnectionStrings:DefaultConnection.");

var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("JWT key is missing or too short. Run scripts/setup.ps1 to generate a secure key.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

// Keep request bodies bounded. The application only accepts small JSON API payloads.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 1_048_576);
builder.Services.AddScoped<PasswordService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<ExamService>();
builder.Services.AddScoped<EvaluationService>();
builder.Services.AddScoped<AttemptService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddHostedService<AttemptFinalizerService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "ExamSphere",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "ExamSphere.Client",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        // Reject tokens immediately when an account is deactivated or its role changes.
        // This avoids leaving old role claims valid until the JWT expires.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;
                var idValue = principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? principal?.FindFirst("sub")?.Value;
                var role = principal?.FindFirst(ClaimTypes.Role)?.Value;
                var email = principal?.FindFirst(ClaimTypes.Email)?.Value;
                var fullName = principal?.FindFirst(ClaimTypes.Name)?.Value;

                if (!Guid.TryParse(idValue, out var userId) ||
                    string.IsNullOrWhiteSpace(role) ||
                    string.IsNullOrWhiteSpace(email) ||
                    string.IsNullOrWhiteSpace(fullName))
                {
                    context.Fail("Invalid access token.");
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var account = await db.Users.AsNoTracking()
                    .Where(user => user.Id == userId && user.IsActive)
                    .Select(user => new { user.Role, user.Email, user.FullName })
                    .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

                // A role, email, name or active-state change makes the old token stale.
                if (account is null || account.Role != role ||
                    !string.Equals(account.Email, email, StringComparison.OrdinalIgnoreCase) ||
                    account.FullName != fullName)
                {
                    context.Fail("The account or its permissions have changed. Sign in again.");
                }
            }
        };
    });
builder.Services.AddAuthorization();

// Throttle repeated password attempts by source IP. A successful login uses the same quota.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var configuredFrontendOrigin = builder.Configuration["Frontend:Origin"];
var frontendOrigin = string.IsNullOrWhiteSpace(configuredFrontendOrigin)
    ? "http://localhost:5173"
    : configuredFrontendOrigin.Trim();
var allowedOrigins = builder.Environment.IsDevelopment()
    ? new[] { frontendOrigin, "http://localhost:5173", "http://127.0.0.1:5173" }.Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
    : new[] { frontendOrigin };

builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();
app.UseMiddleware<ApiExceptionMiddleware>();

// Baseline browser security headers for API responses.
app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.Headers["Cache-Control"] = "no-store";
        context.Response.Headers["Pragma"] = "no-cache";
    }
    await next();
});

if (!app.Environment.IsDevelopment())
{
    // Production deployments should terminate TLS at the host/reverse proxy.
    app.UseHsts();
}

app.UseRouting();
app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// API schema and interactive exploration are development-only.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "ExamSphere API", utc = DateTime.UtcNow }));

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    if (app.Environment.IsDevelopment())
        await DemoSeeder.SeedAsync(scope.ServiceProvider, app.Configuration, scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DemoSeeder"));
}

app.Run();
