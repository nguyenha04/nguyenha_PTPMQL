
using System.ComponentModel.DataAnnotations;

namespace DemoMVC.Models.Entities
{
    public class Faculty
    {
        [Key]
        [Required(ErrorMessage = "Mã khoa không được để trống")]
        public string FacultyId { get; set; } = default!;

        [Required(ErrorMessage = "Tên khoa không được để trống")]
        public string FacultyName { get; set; } = default!;

        public virtual ICollection<Student> Students { get; set; }
            = new List<Student>();
    }
}
