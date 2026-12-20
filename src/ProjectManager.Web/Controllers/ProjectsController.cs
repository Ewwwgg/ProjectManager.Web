using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectManager.Web.Models;
using ProjectManager.Web.Services;

namespace ProjectManager.Web.Controllers;
[Authorize]
public sealed class ProjectsController(ProjectService service, UserManager<ApplicationUser> users) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    public async Task<IActionResult> Index(string? query) => View(await service.GetProjects(UserId, query));
    public async Task<IActionResult> Details(int id, string? query, string? status, string? sort)
    {
        var p = await service.GetProject(id, UserId);
        if (p is null) return NotFound();
        IEnumerable<TaskDto> tasks = await service.GetTasks(id, UserId) ?? [];
        if (!string.IsNullOrWhiteSpace(query)) tasks = tasks.Where(t => t.Title.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase));
        tasks = status switch { "active" => tasks.Where(t => !t.IsCompleted), "completed" => tasks.Where(t => t.IsCompleted),
            "overdue" => tasks.Where(t => !t.IsCompleted && t.DueDate < DateTime.UtcNow.Date), _ => tasks };
        tasks = sort switch { "title" => tasks.OrderBy(t => t.Title), "status" => tasks.OrderBy(t => t.IsCompleted).ThenBy(t => t.Title),
            _ => tasks.OrderBy(t => t.DueDate ?? DateTime.MaxValue).ThenBy(t => t.Id) };
        var owns = p.OwnerId == UserId;
        return View(new ProjectDetailsVm(p, tasks.ToList(), owns, await service.Members(id, p.OwnerId), query, status, sort));
    }
    public IActionResult Create() => View(new ProjectInput());
    [HttpPost] public async Task<IActionResult> Create(ProjectInput input)
    {
        if (!ModelState.IsValid) return View(input);
        var row = await service.CreateProject(UserId, input);
        TempData["Success"] = "Проєкт створено.";
        return RedirectToAction(nameof(Details), new { id = row.Id });
    }
    public async Task<IActionResult> Edit(int id)
    {
        var row = await service.GetProject(id, UserId);
        if (row is null) return NotFound();
        if (row.OwnerId != UserId) return Forbid();
        ViewBag.Id = id;
        return View(new ProjectInput { Name = row.Name, Description = row.Description });
    }
    [HttpPost] public async Task<IActionResult> Edit(int id, ProjectInput input)
    {
        var row = await service.GetProject(id, UserId);
        if (row is null) return NotFound();
        if (row.OwnerId != UserId) return Forbid();
        ViewBag.Id = id;
        if (!ModelState.IsValid) return View(input);
        if (await service.UpdateProject(id, UserId, input) is null) return NotFound();
        TempData["Success"] = "Зміни збережено.";
        return RedirectToAction(nameof(Details), new { id });
    }
    public async Task<IActionResult> Delete(int id)
    {
        var row = await service.GetProject(id, UserId);
        return row is null ? NotFound() : row.OwnerId != UserId ? Forbid() : View(row);
    }
    [HttpPost, ActionName(nameof(Delete))] public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var row = await service.GetProject(id, UserId);
        if (row is null) return NotFound();
        if (row.OwnerId != UserId) return Forbid();
        if (!await service.DeleteProject(id, UserId)) return NotFound();
        TempData["Success"] = "Проєкт видалено.";
        return RedirectToAction(nameof(Index));
    }
    [HttpPost] public async Task<IActionResult> AddMember(int id, string? email)
    {
        var row = await service.GetProject(id, UserId);
        if (row is null) return NotFound();
        if (row.OwnerId != UserId) return Forbid();
        if (email is null || email.Length > 254 || !new EmailAddressAttribute().IsValid(email)
            || await users.FindByEmailAsync(email.Trim()) is not { } user)
            TempData["Error"] = "Зареєстрованого користувача з такою адресою не знайдено.";
        else
        {
            await service.AddMember(id, UserId, user.Id);
            TempData["Success"] = "Учасника додано.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }
}
