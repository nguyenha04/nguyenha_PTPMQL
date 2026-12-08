namespace DemoMVC.Models.ViewModels;

public sealed class RolePermissionVM
{
    public string RoleId { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public List<string> SelectedPermissionKeys { get; set; } = [];
    public List<RolePermissionOptionVM> Permissions { get; set; } = [];
}

public sealed class RolePermissionOptionVM
{
    public string Key { get; set; } = string.Empty;
    public string ControllerName { get; set; } = string.Empty;
    public string ActionName { get; set; } = string.Empty;
    public string HttpMethod { get; set; } = string.Empty;
    public bool Allowed { get; set; }
}
