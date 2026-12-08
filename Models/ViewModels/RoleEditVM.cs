using System.ComponentModel.DataAnnotations;

namespace DemoMVC.Models.ViewModels;

public sealed class RoleEditVM
{
    public string? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên Role.")]
    [StringLength(50, MinimumLength = 2)]
    [Display(Name = "Tên Role")]
    public string Name { get; set; } = string.Empty;

    public bool IsSystemRole { get; set; }
}
