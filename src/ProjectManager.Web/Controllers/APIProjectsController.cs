using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectManager.Web.Models;
using ProjectManager.Web.Services;

namespace ProjectManager.Web.Controllers;

[ApiController]
[Route("api/projects")]
[Authorize(Policy = "PartnerProjects")]
[ApiPartnerAccess]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class APIProjectsController(ProjectService projects) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    [ProducesResponseType<List<ProjectDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Index([FromQuery] string? query)
    {
        if (query?.Length > 100)
        {
            ModelState.AddModelError("query", "Пошуковий запит не може бути довшим за 100 символів.");
            return ValidationProblem(ModelState);
        }
        return Ok(await projects.GetProjects(UserId, query));
    }

    [HttpGet("{id:int:min(1)}", Name = "api-project")]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Details(int id)
    {
        var project = await projects.GetProject(id, UserId);
        return project is null ? Missing() : Ok(project);
    }

    [HttpPost]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(ProjectInput input)
    {
        var project = await projects.CreateProject(UserId, input);
        return CreatedAtRoute("api-project", new { id = project.Id }, project);
    }

    [HttpPut("{id:int:min(1)}")]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Edit(int id, ProjectInput input)
    {
        var current = await projects.GetProject(id, UserId);
        if (current is null) return Missing();
        if (current.OwnerId != UserId) return Forbid("AppOrBearer");
        var updated = await projects.UpdateProject(id, UserId, input);
        return updated is null ? Missing() : Ok(updated);
    }

    [HttpDelete("{id:int:min(1)}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(int id)
    {
        var project = await projects.GetProject(id, UserId);
        if (project is null) return Missing();
        if (project.OwnerId != UserId) return Forbid("AppOrBearer");
        return await projects.DeleteProject(id, UserId) ? NoContent() : Missing();
    }

    private IActionResult Missing() => NotFound(new ProblemDetails
    {
        Status = StatusCodes.Status404NotFound, Title = "Проєкт не знайдено."
    });
}
