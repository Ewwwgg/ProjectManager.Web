using Microsoft.AspNetCore.Identity;

namespace ProjectManager.Web.Models;

public sealed class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = "";
    public bool DeadlineReminders { get; set; } = true;
}
public sealed class Project
{
    public int ProjectId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public string OwnerId { get; set; } = "";
    public ApplicationUser Owner { get; set; } = null!;
    public List<ProjectTask> Tasks { get; set; } = [];
    public List<ProjectMember> Members { get; set; } = [];
}
public sealed class ProjectTask
{
    public int TaskId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime? DueDate { get; set; }
    public bool IsCompleted { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public string? AssignedUserId { get; set; }
    public ApplicationUser? AssignedUser { get; set; }
}
public sealed class ProjectMember
{
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public string UserId { get; set; } = "";
    public ApplicationUser User { get; set; } = null!;
}
public sealed class Notification
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public int? ProjectId { get; set; }
    public string Message { get; set; } = "";
    public string Kind { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsRead { get; set; }
    public string? DedupKey { get; set; }
}
