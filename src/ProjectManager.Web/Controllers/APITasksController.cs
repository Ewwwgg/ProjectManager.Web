using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectManager.Web.Models;
using ProjectManager.Web.Services;

namespace ProjectManager.Web.Controllers;

[ApiController]
[Route("api/projects/{projectId:int:min(1)}/tasks")]
[Authorize(Policy = "PartnerProjects")]
[ApiPartnerAccess]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class APITasksController(ProjectService projects) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    [ProducesResponseType<List<TaskDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Index(int projectId)
    {
        var tasks = await projects.GetTasks(projectId, UserId);
        return tasks is null ? Missing() : Ok(tasks);
    }

    [HttpGet("{taskId:int:min(1)}", Name = "api-task")]
    [ProducesResponseType<TaskDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Details(int projectId, int taskId)
    {
        var task = (await projects.GetTasks(projectId, UserId))?.FirstOrDefault(x => x.Id == taskId);
        return task is null ? Missing() : Ok(task);
    }

    [HttpPost]
    [ProducesResponseType<TaskDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Create(int projectId, TaskInput input) => Save(projectId, null, input);

    [HttpPut("{taskId:int:min(1)}")]
    [ProducesResponseType<TaskDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Edit(int projectId, int taskId, TaskInput input) => Save(projectId, taskId, input);

    [HttpDelete("{taskId:int:min(1)}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int projectId, int taskId)
    {
        var project = await projects.GetProject(projectId, UserId);
        if (project is null) return Missing();
        if (project.OwnerId != UserId) return Forbid("AppOrBearer");
        return await projects.DeleteTask(projectId, taskId, UserId) ? NoContent() : Missing();
    }

    [HttpPatch("{taskId:int:min(1)}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetStatus(int projectId, int taskId, ApiTaskStatusRequest input)
    {
        var project = await projects.GetProject(projectId, UserId);
        if (project is null) return Missing();
        var task = (await projects.GetTasks(projectId, UserId))?.FirstOrDefault(x => x.Id == taskId);
        if (task is null) return Missing();
        if (project.OwnerId != UserId && task.AssignedUserId != UserId) return Forbid("AppOrBearer");
        return await projects.ToggleTask(projectId, taskId, UserId, input.IsCompleted!.Value)
            ? NoContent() : Missing();
    }

    private async Task<IActionResult> Save(int projectId, int? taskId, TaskInput input)
    {
        var project = await projects.GetProject(projectId, UserId);
        if (project is null) return Missing();
        if (project.OwnerId != UserId) return Forbid("AppOrBearer");
        try
        {
            var task = await projects.SaveTask(projectId, taskId, UserId, input);
            if (task is null) return Missing();
            return taskId is null
                ? CreatedAtRoute("api-task", new { projectId, taskId = task.Id }, task)
                : Ok(task);
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(ex.ValidationResult?.MemberNames.FirstOrDefault() ?? "", ex.Message);
            return ValidationProblem(ModelState);
        }
    }

    private IActionResult Missing() => NotFound(new ProblemDetails
    {
        Status = StatusCodes.Status404NotFound, Title = "Проєкт або завдання не знайдено."
    });
}

public sealed class ApiTaskStatusRequest
{
    [Required(ErrorMessage = "Вкажіть стан завдання.")]
    public bool? IsCompleted { get; init; }
}
