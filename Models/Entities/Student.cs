
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DemoMVC.Models.Entities
{
    public class Student
    {
        [Key]
        [Required(ErrorMessage = "Mã sinh viên không được để trống")]
        [MinLength(6, ErrorMessage = "Mã sinh viên phải có ít nhất 6 ký tự")]
        public string StudentCode { get; set; } = default!;

        [Required(ErrorMessage = "Họ và tên không được để trống")]
        public string FullName { get; set; } = default!;

        [Required(ErrorMessage = "Vui lòng chọn khoa")]
        public string FacultyId { get; set; } = default!;

        [ForeignKey(nameof(FacultyId))]
        public virtual Faculty? Faculty { get; set; }
    }
}
