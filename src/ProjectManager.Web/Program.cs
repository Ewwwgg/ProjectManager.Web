using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using ProjectManager.Web.Data;
using ProjectManager.Web.Models;
using ProjectManager.Web.Services;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Налаштуйте ConnectionStrings:DefaultConnection.");
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connection));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o => {
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = 12;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    o.Lockout.AllowedForNewUsers = true;
}).AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(o => {
    o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Account/AccessDenied";
    o.Cookie.Name = "pm.session"; o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromHours(4); o.SlidingExpiration = true;
    o.Events.OnRedirectToLogin = ctx => CookieRedirect(ctx.Request, ctx.Response, 401, ctx.RedirectUri);
    o.Events.OnRedirectToAccessDenied = ctx => CookieRedirect(ctx.Request, ctx.Response, 403, ctx.RedirectUri);
});
builder.Services.AddAuthentication()
    .AddPolicyScheme("AppOrBearer", "Сесія або JWT", o => o.ForwardDefaultSelector = context =>
        context.Request.Headers.ContainsKey("Authorization") ? JwtBearerDefaults.AuthenticationScheme : IdentityConstants.ApplicationScheme)
    .AddJwtBearer(o => {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = JwtTokenService.GetValidationParameters(builder.Configuration);
    });
builder.Services.AddAuthorization(o => o.AddPolicy("PartnerProjects", p => p.AddAuthenticationSchemes("AppOrBearer").RequireAuthenticatedUser()));
builder.Services.AddAntiforgery(o => { o.HeaderName = "X-CSRF-TOKEN"; o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always; });
builder.Services.AddControllersWithViews(o => {
    // JSON endpoints use conditional antiforgery in their dedicated filter.
    o.Conventions.Add(new MvcAntiforgeryConvention());
    o.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(_ => "Заповніть обов’язкове поле.");
    o.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((_, name) => $"Некоректне значення поля «{name}».");
});
builder.Services.AddRazorPages();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ProjectService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddHostedService<DeadlineReminderWorker>();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("sql-server");
builder.Services.AddRateLimiter(o => {
    o.RejectionStatusCode = 429;
    o.AddPolicy("credentials", c => RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o => {
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "ProjectManager API", Version = "v1", Description = "JWT для авторизованих партнерів; доступ обмежено проєктами власника або учасника." });
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer",
        BearerFormat = "JWT", Description = "Введіть короткостроковий JWT. Для проєктів потрібна роль Partner." });
    o.OperationFilter<SwaggerAuthFilter>();
});

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
else
{
    app.UseSwagger(); app.UseSwaggerUI();
}
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapHealthChecks("/health/ready");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.MapRazorPages();
await SeedData.Apply(app.Services, app.Configuration);
app.Run();

static Task CookieRedirect(HttpRequest request, HttpResponse response, int status, string target)
{
    if (request.Path.StartsWithSegments("/api")) response.StatusCode = status;
    else response.Redirect(target);
    return Task.CompletedTask;
}
public partial class Program;
