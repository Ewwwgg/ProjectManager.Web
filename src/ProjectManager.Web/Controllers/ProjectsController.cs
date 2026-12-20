using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectManager.Web.Models;
using ProjectManager.Web.Services;

namespace ProjectManager.Web.Controllers;
[Authorize]
public sealed class ProjectsController(ProjectService service) : Controller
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
}
