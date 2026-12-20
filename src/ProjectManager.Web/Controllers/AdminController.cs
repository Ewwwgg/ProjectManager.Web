using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectManager.Web.Data;
using ProjectManager.Web.Models;

namespace ProjectManager.Web.Controllers;

[Authorize(Roles = "Admin")]
[AutoValidateAntiforgeryToken]
public sealed class AdminController(
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles,
    ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q = null, int page = 1)
    {
        const int pageSize = 25;
        page = Math.Clamp(page, 1, 10_000);
        var query = users.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            if (q.Length > 100) q = q[..100];
            query = query.Where(u => u.DisplayName.Contains(q) || u.Email != null && u.Email.Contains(q));
        }

        var pageUsers = await query.OrderBy(u => u.Email).ThenBy(u => u.Id)
            .Skip((page - 1) * pageSize).Take(pageSize + 1).ToListAsync();
        var result = new List<UserRolesRow>();
        foreach (var user in pageUsers.Take(pageSize))
            result.Add(new UserRolesRow(user.Id, user.Email ?? "", user.DisplayName, (await users.GetRolesAsync(user)).ToArray()));
        var roleNames = await roles.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync();
        return View(new AdminUsersVm(result, roleNames, q, page, pageUsers.Count > pageSize));
    }

    [HttpPost]
    public async Task<IActionResult> UpdateRoles(ChangeUserRolesVm input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || input.Roles.Count > 100 || input.Roles.Any(r => string.IsNullOrWhiteSpace(r) || r.Length > 256))
            return BadRequest("Некоректні дані ролей.");
        if (input.UserId == users.GetUserId(User)) return BadRequest("Не можна змінити власні ролі.");

        var outcome = await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            // A retry must start with the persisted role memberships, not a failed attempt's entities.
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var target = await users.FindByIdAsync(input.UserId);
            if (target is null) return (IActionResult)NotFound();
            var available = await roles.Roles.Select(r => r.Name!).ToListAsync(cancellationToken);
            var selected = input.Roles.Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
            if (selected.Except(available).Any()) return BadRequest("Невідома роль.");

            var current = await users.GetRolesAsync(target);
            var remove = current.Except(selected).ToArray();
            var add = selected.Except(current).ToArray();
            if (remove.Length > 0 && !(await users.RemoveFromRolesAsync(target, remove)).Succeeded)
                return Conflict("Не вдалося видалити ролі. Оновіть сторінку.");
            if (add.Length > 0 && !(await users.AddToRolesAsync(target, add)).Succeeded)
                return Conflict("Не вдалося призначити ролі. Оновіть сторінку.");
            if (remove.Length + add.Length > 0 && !(await users.UpdateSecurityStampAsync(target)).Succeeded)
                return Conflict("Не вдалося поновити захист облікового запису.");
            await transaction.CommitAsync(cancellationToken);
            TempData["Status"] = "Ролі користувача збережено.";
            return RedirectToAction(nameof(Index));
        });
        return outcome;
    }
}
