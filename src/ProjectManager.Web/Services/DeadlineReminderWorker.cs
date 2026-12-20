using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProjectManager.Web.Data;
using ProjectManager.Web.Models;

namespace ProjectManager.Web.Services;

public sealed class DeadlineReminderWorker(
    IServiceScopeFactory scopes,
    ILogger<DeadlineReminderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        using (timer)
        {
            do
            {
                try
                {
                    await ScanAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    logger.LogWarning("Нагадування про дедлайни тимчасово недоступні ({ErrorType}).", ex.GetType().Name);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }

    private async Task ScanAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var horizon = now.AddDays(2);
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tasks = await (
            from task in db.ProjectTasks.AsNoTracking()
            join user in db.Users.AsNoTracking() on task.AssignedUserId equals user.Id
            where !task.IsCompleted && task.DueDate > now && task.DueDate <= horizon && user.DeadlineReminders
            orderby task.DueDate, task.TaskId
            select new { task.TaskId, task.ProjectId, task.Title, Due = task.DueDate!.Value, UserId = user.Id }
        ).ToListAsync(ct);

        foreach (var task in tasks)
        {
            var key = $"due:{task.TaskId}:{task.Due.Ticks}";
            if (await db.Notifications.AnyAsync(n => n.UserId == task.UserId && n.DedupKey == key, ct)) continue;
            var notification = new Notification
            {
                UserId = task.UserId, ProjectId = task.ProjectId, DedupKey = key,
                Kind = "Deadline", CreatedAt = now,
                Message = $"Наближається дедлайн завдання «{task.Title}»: {task.Due:dd.MM.yyyy HH:mm} UTC."
            };
            db.Notifications.Add(notification);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                // Another instance has already delivered this reminder.
                db.Entry(notification).State = EntityState.Detached;
            }
        }
    }
}
