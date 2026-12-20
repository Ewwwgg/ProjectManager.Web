using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectManager.Web.Data;
using ProjectManager.Web.Models;

namespace ProjectManager.Web.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
public sealed class NotificationsController(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(bool unread = false, CancellationToken cancellationToken = default)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var own = db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        var unreadCount = await own.CountAsync(n => !n.IsRead, cancellationToken);
        var items = await own.Where(n => !unread || !n.IsRead)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Take(100).ToListAsync(cancellationToken);
        return View(new NotificationsVm(items, unreadCount, unread));
    }

    [HttpGet]
    public async Task<IActionResult> Count(CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        Response.Headers.CacheControl = "no-store";
        var unread = await db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, cancellationToken);
        return Json(new { unread });
    }

    [HttpPost]
    public async Task<IActionResult> MarkRead(int id, bool unread, CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var changed = await db.Notifications.Where(n => n.Id == id && n.UserId == userId)
            .ExecuteUpdateAsync(p => p.SetProperty(n => n.IsRead, true), cancellationToken);
        if (changed == 0) return NotFound();
        return RedirectToAction(nameof(Index), new { unread });
    }

    [HttpPost]
    public async Task<IActionResult> ReadAll(CancellationToken cancellationToken)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        await db.Notifications.Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(p => p.SetProperty(n => n.IsRead, true), cancellationToken);
        return RedirectToAction(nameof(Index));
    }
}
