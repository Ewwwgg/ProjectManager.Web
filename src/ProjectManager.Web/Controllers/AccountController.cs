using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProjectManager.Web.Models;

namespace ProjectManager.Web.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
public sealed class AccountController(
    SignInManager<ApplicationUser> signIn) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToLocal(returnUrl);
        if (!Url.IsLocalUrl(returnUrl))
        {
            ModelState.Remove(nameof(LoginVm.ReturnUrl));
            returnUrl = null;
        }
        return View(new LoginVm { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous, EnableRateLimiting("credentials")]
    public async Task<IActionResult> Login(LoginVm input)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToLocal(input.ReturnUrl);
        if (!Url.IsLocalUrl(input.ReturnUrl))
        {
            ModelState.Remove(nameof(LoginVm.ReturnUrl));
            input.ReturnUrl = null;
        }
        if (!ModelState.IsValid) return View(input);
        var result = await signIn.PasswordSignInAsync(input.Email.Trim(), input.Password, input.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded) return RedirectToLocal(input.ReturnUrl);
        ModelState.AddModelError("", "Невірна адреса чи пароль або вхід тимчасово недоступний.");
        return View(input);
    }

    [HttpGet]
    public IActionResult Logout() => View();

    [HttpPost, ActionName(nameof(Logout))]
    public async Task<IActionResult> LogoutPost()
    {
        await signIn.SignOutAsync();
        TempData["Status"] = "Ви вийшли з облікового запису.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = 403;
        return View();
    }

    private IActionResult RedirectToLocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
}
