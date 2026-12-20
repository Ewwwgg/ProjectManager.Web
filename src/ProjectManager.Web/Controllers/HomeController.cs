using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectManager.Web.Models;
using ProjectManager.Web.Services;

namespace ProjectManager.Web.Controllers;

public sealed class HomeController(ProjectService projects) : Controller
{
    public async Task<IActionResult> Index() => View(User.FindFirstValue(ClaimTypes.NameIdentifier) is { } id
        ? await projects.Dashboard(id) : new DashboardVm(0, 0, 0, 0, [], []));
    [Authorize] public IActionResult Workspace() => View();
    [AllowAnonymous, ApiExplorerSettings(IgnoreApi = true), Route("/error")] public IActionResult Error() => Problem("Сталася внутрішня помилка. Спробуйте ще раз пізніше.");
}
