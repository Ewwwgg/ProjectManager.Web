using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ProjectManager.Web.Pages.Identity.Account;

// A single registration implementation for MVC and conventional Identity links.
[AllowAnonymous]
public sealed class RegisterModel : PageModel
{
    public IActionResult OnGet() => RedirectToAction("Register", "Account", new { area = "" });
}
