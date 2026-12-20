using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectManager.Web.Models;

namespace ProjectManager.Web.Data;
public static class SeedData
{
    public static async Task Apply(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var role in new[] { "Admin", "Project Manager", "Team Member", "Partner" })
            if (!await roles.RoleExistsAsync(role)) Assert(await roles.CreateAsync(new IdentityRole(role)));
        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password)) return;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("Налаштуйте обидва значення Seed:AdminEmail та Seed:AdminPassword.");
        var admin = await users.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new ApplicationUser { UserName = email, Email = email, DisplayName = "Керівник команди" };
            Assert(await users.CreateAsync(admin, password));
            Assert(await users.AddToRolesAsync(admin, ["Admin", "Project Manager"]));
        }
        else if (!await users.IsInRoleAsync(admin, "Admin"))
            throw new InvalidOperationException("Адресу адміністратора вже використовує інший обліковий запис.");
        if (!config.GetValue<bool>("Seed:DemoData") || await db.Projects.AnyAsync(p => p.OwnerId == admin.Id)) return;
        var now = DateTime.UtcNow;
        Project Plan(string name, string description, params (string name, int days, bool done)[] tasks) => new() {
            OwnerId = admin.Id, Name = name, Description = description, CreatedAt = now.AddDays(-14),
            Tasks = tasks.Select(t => new ProjectTask { Title = t.name, DueDate = now.Date.AddDays(t.days),
                AssignedUserId = admin.Id, IsCompleted = t.done }).ToList()
        };
        var sprint = Plan("Портал для команди", "Оновлення командного простору: новий каталог проєктів, профілі та сповіщення.", ("Погодити структуру порталу", -6, true), ("Перевірити адаптивність", 2, false), ("Підготувати макети сторінок", 4, false));
        db.Projects.AddRange(sprint,
            Plan("Аналітика продукту", "Спільний дашборд метрик і звітів для навчальної команди.", ("Описати ключові метрики", -8, true), ("Побудувати звіт за спринт", -1, false)),
            Plan("Бібліотека компонентів", "Єдині UI-компоненти для командних проєктів.", ("Створити набір кольорів", -7, true), ("Оновити документацію", 6, false)));
        await db.SaveChangesAsync();
        db.Notifications.Add(new Notification { UserId = admin.Id, ProjectId = sprint.ProjectId, Kind = "assignment",
            Message = "Вам призначено завдання «Перевірити адаптивність»." });
        await db.SaveChangesAsync();
    }
    private static void Assert(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Не вдалося ініціалізувати обліковий запис або роль. Перевірте локальні параметри.");
    }
}
