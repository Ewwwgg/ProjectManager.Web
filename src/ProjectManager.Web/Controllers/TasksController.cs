using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectManager.Web.Models;
using ProjectManager.Web.Services;

namespace ProjectManager.Web.Controllers;
[Authorize]
public sealed class TasksController(ProjectService service) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private async Task<(ProjectDto? Project, IActionResult? Error)> Check(int id)
    {
        var row = await service.GetProject(id, UserId);
        return (row, row is null ? NotFound() : row.OwnerId != UserId ? Forbid() : null);
    }
    private async Task ViewDataFor(ProjectDto p, int? taskId)
    {
        ViewBag.ProjectId = p.Id; ViewBag.TaskId = taskId; ViewBag.Members = await service.Members(p.Id, p.OwnerId);
    }
    public async Task<IActionResult> Create(int projectId)
    {
        var (p, error) = await Check(projectId);
        if (error is not null) return error;
        await ViewDataFor(p!, null);
        return View(new TaskInput());
    }
    [HttpPost] public Task<IActionResult> Create(int projectId, TaskInput input) => Save(projectId, null, input);
    public async Task<IActionResult> Edit(int id, int projectId)
    {
        var (p, error) = await Check(projectId);
        if (error is not null) return error;
        var t = (await service.GetTasks(projectId, UserId))?.SingleOrDefault(t => t.Id == id);
        if (t is null) return NotFound();
        await ViewDataFor(p!, id);
        return View(new TaskInput { Title = t.Title, Description = t.Description, DueDate = t.DueDate, IsCompleted = t.IsCompleted, AssignedUserId = t.AssignedUserId });
    }
    [HttpPost] public Task<IActionResult> Edit(int id, int projectId, TaskInput input) => Save(projectId, id, input);
    private async Task<IActionResult> Save(int projectId, int? id, TaskInput input)
    {
        var (p, error) = await Check(projectId);
        if (error is not null) return error;
        if (ModelState.IsValid)
        {
            try
            {
                if (await service.SaveTask(projectId, id, UserId, input) is null) return NotFound();
                TempData["Success"] = "Завдання збережено.";
                return RedirectToAction("Details", "Projects", new { id = projectId });
            }
            catch (ValidationException e) { ModelState.AddModelError("", e.Message); }
        }
        await ViewDataFor(p!, id);
        return View(id is null ? nameof(Create) : nameof(Edit), input);
    }
    public async Task<IActionResult> Delete(int id, int projectId)
    {
        var (_, error) = await Check(projectId);
        if (error is not null) return error;
        var t = (await service.GetTasks(projectId, UserId))?.SingleOrDefault(t => t.Id == id);
        return t is null ? NotFound() : View(t);
    }
    [HttpPost, ActionName(nameof(Delete))] public async Task<IActionResult> DeleteConfirmed(int id, int projectId)
    {
        var (_, error) = await Check(projectId);
        if (error is not null) return error;
        if (!await service.DeleteTask(projectId, id, UserId)) return NotFound();
        TempData["Success"] = "Завдання видалено.";
        return RedirectToAction("Details", "Projects", new { id = projectId });
    }
    [HttpPost] public async Task<IActionResult> Toggle(int id, int projectId, bool isCompleted)
    {
        if (await service.GetProject(projectId, UserId) is null) return NotFound();
        if (!await service.ToggleTask(projectId, id, UserId, isCompleted)) return Forbid();
        return RedirectToAction("Details", "Projects", new { id = projectId });
    }
}
