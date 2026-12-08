namespace DemoMVC.Models.ViewModels;

public sealed class UserRoleVM
{
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public List<string> SelectedRoleIds { get; set; } = [];
    public List<UserRoleOptionVM> Roles { get; set; } = [];
}

public sealed class UserRoleOptionVM
{
    public string RoleId { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public bool Selected { get; set; }
}
