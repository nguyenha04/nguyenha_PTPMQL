namespace DemoMVC.Models.Entities;

public sealed class RolePermission
{
    public string RoleId { get; set; } = string.Empty;
    public string ControllerName { get; set; } = string.Empty;
    public string ActionName { get; set; } = string.Empty;
    public string HttpMethod { get; set; } = string.Empty;
}
