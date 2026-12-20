using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProjectManager.Web.Data;
using ProjectManager.Web.Models;
using ProjectManager.Web.Services;

namespace ProjectManager.Web.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class APIUsersController(
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles,
    SignInManager<ApplicationUser> signIn,
    ApplicationDbContext database,
    JwtTokenService tokens) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("credentials")]
    [ProducesResponseType<ApiCurrentUser>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(ApiRegisterRequest input)
    {
        var email = input.Email.Trim();
        var userId = Guid.NewGuid().ToString();
        var strategy = database.Database.CreateExecutionStrategy();
        try
        {
            return await strategy.ExecuteAsync<IActionResult>(async () =>
            {
                database.ChangeTracker.Clear();
                var existing = await users.FindByEmailAsync(email);
                if (existing is not null)
                    return existing.Id == userId
                        ? StatusCode(StatusCodes.Status201Created, new ApiCurrentUser(existing.Id, email, existing.DisplayName, ["Team Member"]))
                        : FieldError(nameof(input.Email), "Користувач із цією електронною поштою вже зареєстрований.");
                await using var transaction = await database.Database.BeginTransactionAsync();
                var user = new ApplicationUser { Id = userId, Email = email, UserName = email, DisplayName = input.DisplayName.Trim() };
                var created = await users.CreateAsync(user, input.Password);
                if (!created.Succeeded)
                    return IdentityErrors(created);
                var assigned = await users.AddToRoleAsync(user, "Team Member");
                if (!assigned.Succeeded)
                    return Problem(title: "Не вдалося завершити реєстрацію.", statusCode: StatusCodes.Status500InternalServerError);
                await transaction.CommitAsync();
                return StatusCode(StatusCodes.Status201Created, new ApiCurrentUser(user.Id, email, user.DisplayName, ["Team Member"]));
            });
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return FieldError(nameof(input.Email), "Користувач із цією електронною поштою вже зареєстрований.");
        }
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("credentials")]
    [ProducesResponseType<ApiTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(ApiLoginRequest input)
    {
        var user = await users.FindByEmailAsync(input.Email.Trim());
        if (user is null || await users.GetTwoFactorEnabledAsync(user) ||
            !(await signIn.CheckPasswordSignInAsync(user, input.Password, lockoutOnFailure: true)).Succeeded)
            return Unauthorized(new ProblemDetails { Status = StatusCodes.Status401Unauthorized, Title = "Не вдалося увійти. Перевірте дані або спробуйте пізніше." });
        return Ok(tokens.Issue(user, await users.GetRolesAsync(user)));
    }

    [HttpGet("me")]
    [ProducesResponseType<ApiCurrentUser>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        return Ok(new ApiCurrentUser(user.Id, user.Email!, user.DisplayName, (await users.GetRolesAsync(user)).ToList()));
    }

    [HttpPost("roles")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateRole(ApiCreateRoleRequest input)
    {
        if (!await IsCurrentAdmin()) return Forbid(JwtBearerDefaults.AuthenticationScheme);
        var name = input.Role.Trim();
        if (await roles.RoleExistsAsync(name))
            return Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "Така роль уже існує." });
        var result = await roles.CreateAsync(new IdentityRole(name));
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, new { role = name }) : IdentityErrors(result);
    }

    [HttpPost("roles/assign")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AssignRole(ApiAssignRoleRequest input)
    {
        if (!await IsCurrentAdmin()) return Forbid(JwtBearerDefaults.AuthenticationScheme);
        var user = await users.FindByIdAsync(input.UserId);
        if (user is null) return NotFound(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "Користувача не знайдено." });
        var role = await roles.FindByNameAsync(input.Role.Trim());
        if (role?.Name is null) return FieldError(nameof(input.Role), "Такої ролі не існує.");
        if (await users.IsInRoleAsync(user, role.Name)) return NoContent();
        var result = await users.AddToRoleAsync(user, role.Name);
        if (!result.Succeeded) return IdentityErrors(result);
        await users.UpdateSecurityStampAsync(user);
        return NoContent();
    }

    private async Task<bool> IsCurrentAdmin()
    {
        var user = await users.GetUserAsync(User);
        return user is not null && await users.IsInRoleAsync(user, "Admin");
    }

    private IActionResult FieldError(string name, string message)
    {
        ModelState.AddModelError(name, message);
        return ValidationProblem(ModelState);
    }

    private IActionResult IdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            var isPasswordError = error.Code.StartsWith("Password", StringComparison.Ordinal);
            var key = isPasswordError ? "Password" : "";
            var message = error.Code switch
            {
                "DuplicateEmail" or "DuplicateUserName" => "Користувач із цією електронною поштою вже зареєстрований.",
                "InvalidEmail" or "InvalidUserName" => "Перевірте адресу електронної пошти.",
                "DuplicateRoleName" => "Така роль уже існує.",
                "PasswordTooShort" => "Пароль надто короткий.",
                "PasswordRequiresDigit" => "Пароль має містити цифру.",
                "PasswordRequiresLower" => "Пароль має містити малу літеру.",
                "PasswordRequiresUpper" => "Пароль має містити велику літеру.",
                "PasswordRequiresNonAlphanumeric" => "Пароль має містити спеціальний символ.",
                "PasswordRequiresUniqueChars" => "Пароль має містити більше унікальних символів.",
                _ => "Не вдалося виконати операцію. Перевірте введені дані."
            };
            ModelState.AddModelError(key, message);
        }
        return ValidationProblem(ModelState);
    }
}
