using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;
using ProjectManager.Web.Data;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ProjectManager.Web.Services;

public sealed class DatabaseHealthCheck(IServiceScopeFactory scopes) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken token = default)
    {
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.CanConnectAsync(token)
            ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
    }
}
public sealed class MvcAntiforgeryConvention : IControllerModelConvention
{
    public void Apply(ControllerModel controller)
    {
        if (!controller.Attributes.OfType<ApiControllerAttribute>().Any())
            controller.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    }
}
public sealed class SwaggerAuthFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var attrs = context.MethodInfo.GetCustomAttributes(true)
            .Concat(context.MethodInfo.DeclaringType?.GetCustomAttributes(true) ?? []);
        if (!attrs.OfType<IAuthorizeData>().Any() || attrs.OfType<IAllowAnonymous>().Any()) return;
        operation.Security ??= [];
        operation.Security.Add(new OpenApiSecurityRequirement { [new OpenApiSecurityScheme {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
        }] = Array.Empty<string>() });
    }
}
