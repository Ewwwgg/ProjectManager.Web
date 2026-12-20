using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using ProjectManager.Web.Data;
using ProjectManager.Web.Models;

namespace ProjectManager.Web.Services;

public sealed class ProjectService(ApplicationDbContext db)
{
    private IQueryable<Project> Visible(string userId) => db.Projects.Where(p => p.OwnerId == userId || p.Members.Any(m => m.UserId == userId));
    public static int Percent(int done, int count) => count == 0 ? 0 : (int)Math.Round(100d * done / count);
    private static ProjectDto Map(Project p, int done, int all) => new(p.ProjectId, p.Name, p.Description, p.OwnerId, Percent(done, all), Utc(p.CreatedAt), p.UpdatedAt is { } updated ? Utc(updated) : null);
    private static DateTime Utc(DateTime dt) => DateTime.SpecifyKind(dt, DateTimeKind.Utc);
    private static TaskDto Map(ProjectTask t) => new(t.TaskId, t.ProjectId, t.Title, t.Description, t.DueDate is { } due ? Utc(due) : null, t.IsCompleted, t.AssignedUserId);

    public async Task<List<ProjectDto>> GetProjects(string userId, string? query = null)
    {
        var q = Visible(userId).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query)) q = q.Where(x => x.Name.Contains(query.Trim()) || x.Description.Contains(query.Trim()));
        var rows = await q.OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
            .Select(p => new { Project = p, Done = p.Tasks.Count(t => t.IsCompleted), All = p.Tasks.Count }).ToListAsync();
        return rows.Select(x => Map(x.Project, x.Done, x.All)).ToList();
    }
    public async Task<ProjectDto?> GetProject(int id, string userId)
    {
        var row = await Visible(userId).AsNoTracking().Where(x => x.ProjectId == id)
            .Select(p => new { Project = p, Done = p.Tasks.Count(t => t.IsCompleted), All = p.Tasks.Count }).SingleOrDefaultAsync();
        return row is null ? null : Map(row.Project, row.Done, row.All);
    }
    public async Task<List<TaskDto>?> GetTasks(int projectId, string userId)
    {
        if (!await Visible(userId).AnyAsync(x => x.ProjectId == projectId)) return null;
        var tasks = await db.ProjectTasks.AsNoTracking().Where(t => t.ProjectId == projectId &&
            (t.Project.OwnerId == userId || t.Project.Members.Any(m => m.UserId == userId))).OrderBy(t => t.TaskId).ToListAsync();
        return tasks.Select(Map).ToList();
    }
    public async Task<ProjectDto> CreateProject(string userId, ProjectInput input)
    {
        var p = new Project { Name = input.Name.Trim(), Description = input.Description?.Trim() ?? "", OwnerId = userId };
        db.Projects.Add(p);
        await db.SaveChangesAsync();
        return Map(p, 0, 0);
    }
    public async Task<ProjectDto?> UpdateProject(int id, string userId, ProjectInput input)
    {
        var p = await db.Projects.Include(x => x.Members).SingleOrDefaultAsync(x => x.ProjectId == id && x.OwnerId == userId);
        if (p is null) return null;
        p.Name = input.Name.Trim();
        p.Description = input.Description?.Trim() ?? "";
        p.UpdatedAt = DateTime.UtcNow;
        foreach (var m in p.Members.Where(m => m.UserId != userId))
            db.Notifications.Add(new Notification { UserId = m.UserId, ProjectId = id, Kind = "project", Message = $"Оновлено проєкт «{p.Name}»." });
        await db.SaveChangesAsync();
        return await GetProject(id, userId);
    }
    public async Task<bool> DeleteProject(int id, string userId) =>
        await db.Projects.Where(x => x.ProjectId == id && x.OwnerId == userId).ExecuteDeleteAsync() == 1;
    public async Task<TaskDto?> SaveTask(int projectId, int? taskId, string userId, TaskInput input)
    {
        var p = await db.Projects.AsNoTracking().SingleOrDefaultAsync(x => x.ProjectId == projectId && x.OwnerId == userId);
        if (p is null) return null;
        var task = taskId is int id ? await db.ProjectTasks.SingleOrDefaultAsync(t => t.ProjectId == projectId && t.TaskId == id) : new ProjectTask { ProjectId = projectId };
        if (task is null) return null;
        if (input.DueDate is { } due && (due.Date < p.CreatedAt.Date || due.Date > DateTime.UtcNow.Date.AddYears(10)))
            throw new ValidationException("Термін має бути не раніше дати створення проєкту та не пізніше ніж через 10 років.");
        var assignee = string.IsNullOrWhiteSpace(input.AssignedUserId) ? null : input.AssignedUserId.Trim();
        if (assignee is not null && assignee != userId && !await db.ProjectMembers.AnyAsync(m => m.ProjectId == projectId && m.UserId == assignee))
            throw new ValidationException("Виконавець має бути зареєстрованим учасником цього проєкту.");
        var assignedNow = assignee is not null && task.AssignedUserId != assignee;
        task.Title = input.Title.Trim(); task.Description = input.Description?.Trim() ?? "";
        task.DueDate = input.DueDate?.Date; task.IsCompleted = input.IsCompleted; task.AssignedUserId = assignee;
        if (taskId is null) db.ProjectTasks.Add(task);
        if (assignedNow && assignee is not null) db.Notifications.Add(new Notification {
            UserId = assignee, ProjectId = projectId, Kind = "assignment", Message = $"Вам призначено завдання «{task.Title}»."
        });
        await db.SaveChangesAsync();
        return Map(task);
    }
    public async Task<bool> DeleteTask(int projectId, int taskId, string userId) =>
        await db.ProjectTasks.Where(t => t.ProjectId == projectId && t.TaskId == taskId && t.Project.OwnerId == userId).ExecuteDeleteAsync() == 1;
    public async Task<bool> ToggleTask(int projectId, int taskId, string userId, bool isCompleted) =>
        await db.ProjectTasks.Where(t => t.ProjectId == projectId && t.TaskId == taskId &&
            (t.Project.OwnerId == userId || (t.AssignedUserId == userId && t.Project.Members.Any(m => m.UserId == userId))))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsCompleted, isCompleted)) == 1;
    public async Task<List<MemberDto>> Members(int projectId, string ownerId) => await db.Users.AsNoTracking()
        .Where(u => u.Id == ownerId || db.ProjectMembers.Any(m => m.ProjectId == projectId && m.UserId == u.Id))
        .OrderBy(u => u.DisplayName).Select(u => new MemberDto(u.Id, u.DisplayName, u.Email ?? "")).ToListAsync();
    public async Task AddMember(int id, string userId, string newId)
    {
        if (!await db.Projects.AnyAsync(p => p.ProjectId == id && p.OwnerId == userId)) throw new ValidationException("Проєкт недоступний.");
        if (userId == newId || await db.ProjectMembers.AnyAsync(m => m.ProjectId == id && m.UserId == newId)) return;
        db.ProjectMembers.Add(new ProjectMember { ProjectId = id, UserId = newId });
        await db.SaveChangesAsync();
    }
    public async Task<DashboardVm> Dashboard(string userId)
    {
        var projects = await GetProjects(userId);
        var tasks = await db.ProjectTasks.AsNoTracking().Where(t => t.Project.OwnerId == userId || t.Project.Members.Any(m => m.UserId == userId)).ToListAsync();
        var today = DateTime.UtcNow.Date;
        var active = tasks.Where(t => !t.IsCompleted).ToList();
        return new DashboardVm(projects.Count, active.Count, tasks.Count - active.Count, active.Count(t => t.DueDate < today),
            projects.Take(6).ToList(), active.Where(t => t.DueDate >= today).OrderBy(t => t.DueDate).Take(6).Select(Map).ToList());
    }
}
