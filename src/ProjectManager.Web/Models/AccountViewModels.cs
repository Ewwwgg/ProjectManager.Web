using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace ProjectManager.Web.Models;

public sealed class RegisterVm
{
    [Required(ErrorMessage = "Вкажіть ім’я.")]
    [StringLength(80, ErrorMessage = "Ім’я має містити до 80 символів.")]
    [Display(Name = "Ім’я")]
    public string DisplayName { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть електронну пошту.")]
    [EmailAddress(ErrorMessage = "Некоректна електронна адреса.")]
    [StringLength(254, ErrorMessage = "Електронна адреса має містити до 254 символів.")]
    [Display(Name = "Електронна пошта")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть пароль.")]
    [StringLength(128, MinimumLength = 12, ErrorMessage = "Пароль має містити від 12 до 128 символів.")]
    [DataType(DataType.Password)]
    [Display(Name = "Пароль")]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Підтвердьте пароль.")]
    [Compare(nameof(Password), ErrorMessage = "Паролі не збігаються.")]
    [DataType(DataType.Password)]
    [Display(Name = "Підтвердження пароля")]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class LoginVm
{
    [Required(ErrorMessage = "Вкажіть електронну пошту.")]
    [EmailAddress(ErrorMessage = "Некоректна електронна адреса.")]
    [StringLength(254, ErrorMessage = "Електронна адреса має містити до 254 символів.")]
    [Display(Name = "Електронна пошта")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть пароль.")]
    [StringLength(128, ErrorMessage = "Пароль має містити до 128 символів.")]
    [DataType(DataType.Password)]
    [Display(Name = "Пароль")]
    public string Password { get; set; } = "";

    [Display(Name = "Запам’ятати мене")]
    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public sealed class ProfileVm
{
    [Required(ErrorMessage = "Вкажіть ім’я.")]
    [StringLength(80, ErrorMessage = "Ім’я має містити до 80 символів.")]
    [Display(Name = "Ім’я")]
    public string DisplayName { get; set; } = "";

    [Display(Name = "Нагадувати про дедлайни")]
    public bool DeadlineReminders { get; set; } = true;
}

public sealed class ChangeUserRolesVm
{
    [Required, StringLength(450)]
    public string UserId { get; set; } = "";
    public List<string> Roles { get; set; } = [];
}

public sealed record UserRolesRow(string Id, string Email, string DisplayName, IReadOnlyList<string> Roles);
public sealed record AdminUsersVm(IReadOnlyList<UserRolesRow> Users, IReadOnlyList<string> RoleNames, string? Filter, int Page, bool HasNextPage);
public sealed record NotificationsVm(IReadOnlyList<Notification> Items, int UnreadCount, bool OnlyUnread);

public static class AccountErrors
{
    public static string Localize(IdentityError error) => error.Code switch
    {
        "DuplicateEmail" or "DuplicateUserName" => "Цю електронну адресу вже зареєстровано.",
        "InvalidEmail" or "InvalidUserName" => "Некоректна електронна адреса.",
        "PasswordTooShort" => "Пароль закороткий.",
        "PasswordRequiresDigit" => "Пароль має містити цифру.",
        "PasswordRequiresNonAlphanumeric" => "Пароль має містити спеціальний символ.",
        "PasswordRequiresLower" => "Пароль має містити малу літеру латиниці.",
        "PasswordRequiresUpper" => "Пароль має містити велику літеру латиниці.",
        "PasswordRequiresUniqueChars" => "Пароль має містити більше різних символів.",
        "ConcurrencyFailure" => "Запис уже змінено. Оновіть сторінку й спробуйте знову.",
        _ => "Не вдалося зберегти зміни."
    };
}
