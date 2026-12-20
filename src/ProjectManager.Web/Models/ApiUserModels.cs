using System.ComponentModel.DataAnnotations;

namespace ProjectManager.Web.Models;

public sealed class ApiRegisterRequest
{
    [Required(ErrorMessage = "Вкажіть ім’я."), StringLength(100, MinimumLength = 2, ErrorMessage = "Ім’я має містити від 2 до 100 символів.")]
    public string DisplayName { get; init; } = "";

    [Required(ErrorMessage = "Вкажіть електронну пошту."), EmailAddress(ErrorMessage = "Вкажіть коректну електронну адресу."), StringLength(254)]
    public string Email { get; init; } = "";

    [Required(ErrorMessage = "Вкажіть пароль."), StringLength(128, MinimumLength = 12, ErrorMessage = "Пароль має містити від 12 до 128 символів.")]
    public string Password { get; init; } = "";
}

public sealed class ApiLoginRequest
{
    [Required(ErrorMessage = "Вкажіть електронну пошту."), EmailAddress(ErrorMessage = "Вкажіть коректну електронну адресу."), StringLength(254)]
    public string Email { get; init; } = "";

    [Required(ErrorMessage = "Вкажіть пароль."), StringLength(128)]
    public string Password { get; init; } = "";
}

public sealed class ApiCreateRoleRequest
{
    [Required(ErrorMessage = "Вкажіть назву ролі."), StringLength(64), RegularExpression(@"^[\p{L}\p{Nd}][\p{L}\p{Nd} _-]*$", ErrorMessage = "Дозволено літери, цифри, пробіли, дефіси й підкреслення.")]
    public string Role { get; init; } = "";
}

public sealed class ApiAssignRoleRequest
{
    [Required, StringLength(450)]
    public string UserId { get; init; } = "";

    [Required, StringLength(64)]
    public string Role { get; init; } = "";
}

public sealed record ApiCurrentUser(string Id, string Email, string DisplayName, IReadOnlyList<string> Roles);
public sealed record ApiTokenResponse(string AccessToken, DateTimeOffset ExpiresAt, string TokenType = "Bearer");
