using System.ComponentModel.DataAnnotations;

namespace ProjectManager.Web.Models;

public class ProjectInput
{
    [Display(Name = "Назва")]
    [Required(ErrorMessage = "Вкажіть назву проєкту.")]
    [StringLength(100, ErrorMessage = "Назва може містити не більше 100 символів.")]
    public string Name { get; set; } = "";
    [Display(Name = "Опис")]
    [StringLength(2000, ErrorMessage = "Опис може містити не більше 2000 символів.")]
    public string? Description { get; set; }
}
public class TaskInput
{
    [Display(Name = "Назва")]
    [Required(ErrorMessage = "Вкажіть назву завдання.")]
    [StringLength(100, ErrorMessage = "Назва може містити не більше 100 символів.")]
    public string Title { get; set; } = "";
    [Display(Name = "Опис")]
    [StringLength(2000, ErrorMessage = "Опис може містити не більше 2000 символів.")]
    public string? Description { get; set; }
    [Display(Name = "Кінцевий термін (UTC)")]
    [DataType(DataType.Date)]
    public DateTime? DueDate { get; set; }
    [Display(Name = "Виконано")]
    public bool IsCompleted { get; set; }
    [Display(Name = "Виконавець")]
    [StringLength(450)]
    public string? AssignedUserId { get; set; }
}
public sealed record ProjectDto(int Id, string Name, string Description, string OwnerId, int Completion, DateTime CreatedAt, DateTime? UpdatedAt);
public sealed record TaskDto(int Id, int ProjectId, string Title, string Description, DateTime? DueDate, bool IsCompleted, string? AssignedUserId);
public sealed record MemberDto(string Id, string Name, string Email);
public sealed record ProjectDetailsVm(ProjectDto Project, List<TaskDto> Tasks, bool IsOwner, List<MemberDto> Members, string? Query, string? Status, string? Sort);
public sealed record DashboardVm(int Projects, int Active, int Completed, int Overdue, List<ProjectDto> Items, List<TaskDto> Deadlines);
