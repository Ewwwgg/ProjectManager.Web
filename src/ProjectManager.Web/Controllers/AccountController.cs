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
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    ILogger<AccountController> logger) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Register() =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new RegisterVm());

    [HttpPost, AllowAnonymous, EnableRateLimiting("credentials")]
    public async Task<IActionResult> Register(RegisterVm input)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        if (!ModelState.IsValid) return View(input);

        var email = input.Email.Trim();
        var user = new ApplicationUser { Email = email, UserName = email, DisplayName = input.DisplayName.Trim() };
        IdentityResult created;
        try
        {
            created = await users.CreateAsync(user, input.Password);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError("", "Цю електронну адресу вже зареєстровано.");
            return View(input);
        }
        if (!created.Succeeded)
        {
            foreach (var error in created.Errors) ModelState.AddModelError("", AccountErrors.Localize(error));
            return View(input);
        }

        var granted = await users.AddToRoleAsync(user, "Team Member");
        if (!granted.Succeeded)
        {
            logger.LogError("Не вдалося призначити базову роль новому користувачеві");
            if (!(await users.DeleteAsync(user)).Succeeded)
                logger.LogError("Не вдалося скасувати незавершену реєстрацію");
            ModelState.AddModelError("", "Реєстрацію не завершено. Спробуйте пізніше.");
            return View(input);
        }

        if (await signIn.CanSignInAsync(user))
        {
            await signIn.SignInAsync(user, isPersistent: false);
            TempData["Status"] = "Обліковий запис створено.";
            return RedirectToAction("Index", "Home");
        }

        TempData["Status"] = "Обліковий запис створено. Підтвердьте облікові дані, якщо цього вимагає ваш адміністратор.";
        return RedirectToAction(nameof(Login));
    }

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

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        ViewData["Email"] = user.Email;
        ViewData["Roles"] = string.Join(", ", await users.GetRolesAsync(user));
        return View(new ProfileVm { DisplayName = user.DisplayName, DeadlineReminders = user.DeadlineReminders });
    }

    [HttpPost]
    public async Task<IActionResult> Profile(ProfileVm input)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        if (ModelState.IsValid)
        {
            user.DisplayName = input.DisplayName.Trim();
            user.DeadlineReminders = input.DeadlineReminders;
            var result = await users.UpdateAsync(user);
            if (result.Succeeded)
            {
                await signIn.RefreshSignInAsync(user);
                TempData["Status"] = "Налаштування збережено.";
                return RedirectToAction(nameof(Profile));
            }

            foreach (var error in result.Errors) ModelState.AddModelError("", AccountErrors.Localize(error));
        }
        ViewData["Email"] = user.Email;
        ViewData["Roles"] = string.Join(", ", await users.GetRolesAsync(user));
        return View(input);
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
