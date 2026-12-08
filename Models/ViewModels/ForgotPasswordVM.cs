
using System.ComponentModel.DataAnnotations;

namespace DemoMVC.Models.ViewModels
{
    public class ForgotPasswordVM
    {
        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        [Display(Name = "Email đăng ký")]
        public string Email { get; set; } = string.Empty;
    }
}
