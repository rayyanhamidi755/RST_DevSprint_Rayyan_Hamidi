using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class AdminService(AppDbContext db, PasswordService passwords)
{
    public async Task<List<UserSummaryDto>> GetUsersAsync(string? role)
    {
        var query = db.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(role)) query = query.Where(x => x.Role == role);
        return await query.OrderBy(x => x.Role).ThenBy(x => x.FullName)
            .Select(x => new UserSummaryDto(x.Id, x.FullName, x.Email, x.Role, x.IsActive)).ToListAsync();
    }

    public async Task<UserSummaryDto> CreateUserAsync(CreateUserRequest request)
    {
        var role = request.Role.Trim();
        if (!new[] { Roles.Administrator, Roles.Examiner, Roles.Student }.Contains(role, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Role must be Administrator, Examiner or Student.");
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(x => x.Email == email)) throw new InvalidOperationException("An account with this email already exists.");
        var normalizedRole = role.Equals(Roles.Administrator, StringComparison.OrdinalIgnoreCase) ? Roles.Administrator
            : role.Equals(Roles.Examiner, StringComparison.OrdinalIgnoreCase) ? Roles.Examiner : Roles.Student;
        var user = new AppUser { FullName = request.FullName.Trim(), Email = email, Role = normalizedRole, PasswordHash = passwords.Hash(request.Password) };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return new UserSummaryDto(user.Id, user.FullName, user.Email, user.Role, user.IsActive);
    }


    public async Task<UserSummaryDto?> UpdateUserAsync(Guid id, Guid actorId, UpdateUserRequest request)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return null;
        var role = request.Role.Trim();
        if (!new[] { Roles.Administrator, Roles.Examiner, Roles.Student }.Contains(role, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Role must be Administrator, Examiner or Student.");
        var normalizedRole = role.Equals(Roles.Administrator, StringComparison.OrdinalIgnoreCase) ? Roles.Administrator
            : role.Equals(Roles.Examiner, StringComparison.OrdinalIgnoreCase) ? Roles.Examiner : Roles.Student;

        if (id == actorId && normalizedRole != user.Role)
            throw new InvalidOperationException("You cannot change your own administrator role.");

        if (user.IsActive && user.Role == Roles.Administrator && normalizedRole != Roles.Administrator &&
            await db.Users.CountAsync(x => x.Role == Roles.Administrator && x.IsActive) <= 1)
            throw new InvalidOperationException("The last active administrator cannot be demoted.");

        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(x => x.Id != id && x.Email == email)) throw new InvalidOperationException("An account with this email already exists.");
        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.Role = normalizedRole;
        await db.SaveChangesAsync();
        return new UserSummaryDto(user.Id, user.FullName, user.Email, user.Role, user.IsActive);
    }

    public async Task<bool> SetUserActiveAsync(Guid id, Guid actorId, bool active)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return false;
        if (id == actorId && !active)
            throw new InvalidOperationException("You cannot deactivate your own administrator account.");

        if (!active && user.IsActive && user.Role == Roles.Administrator &&
            await db.Users.CountAsync(x => x.Role == Roles.Administrator && x.IsActive) <= 1)
            throw new InvalidOperationException("The last active administrator cannot be deactivated.");

        user.IsActive = active;
        await db.SaveChangesAsync();
        return true;
    }
}
