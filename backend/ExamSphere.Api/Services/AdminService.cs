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


    public async Task<UserSummaryDto?> UpdateUserAsync(Guid id, UpdateUserRequest request)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return null;
        var role = request.Role.Trim();
        if (!new[] { Roles.Administrator, Roles.Examiner, Roles.Student }.Contains(role, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Role must be Administrator, Examiner or Student.");
        var normalizedRole = role.Equals(Roles.Administrator, StringComparison.OrdinalIgnoreCase) ? Roles.Administrator
            : role.Equals(Roles.Examiner, StringComparison.OrdinalIgnoreCase) ? Roles.Examiner : Roles.Student;
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(x => x.Id != id && x.Email == email)) throw new InvalidOperationException("An account with this email already exists.");
        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.Role = normalizedRole;
        await db.SaveChangesAsync();
        return new UserSummaryDto(user.Id, user.FullName, user.Email, user.Role, user.IsActive);
    }

    public async Task<bool> SetUserActiveAsync(Guid id, bool active)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return false;
        user.IsActive = active;
        await db.SaveChangesAsync();
        return true;
    }
}
