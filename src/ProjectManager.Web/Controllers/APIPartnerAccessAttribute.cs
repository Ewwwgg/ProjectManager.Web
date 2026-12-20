using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ProjectManager.Web.Models;

namespace ProjectManager.Web.Controllers;

/// <summary>Bearer access requires the Partner role; a browser uses its own authenticated session.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ApiPartnerAccessAttribute() : TypeFilterAttribute(typeof(ApiPartnerAccessFilter)) { }

public sealed class ApiPartnerAccessFilter(
    IAntiforgery antiforgery,
    UserManager<ApplicationUser> users) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        var bearer = await http.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        if (bearer.Succeeded && bearer.Principal is { } principal)
        {
            var partner = await users.GetUserAsync(principal);
            if (!principal.IsInRole("Partner") || partner is null || !await users.IsInRoleAsync(partner, "Partner"))
                context.Result = new ForbidResult(JwtBearerDefaults.AuthenticationScheme);
            return;
        }

        var method = http.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
            return;
        try
        {
            await antiforgery.ValidateRequestAsync(http);
        }
        catch (AntiforgeryValidationException)
        {
            context.Result = new BadRequestObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Не вдалося перевірити захисний код форми. Оновіть сторінку й повторіть запит."
            });
        }
    }
}
