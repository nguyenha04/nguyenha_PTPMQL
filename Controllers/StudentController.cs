
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DemoMVC.Data;
using DemoMVC.Models.Entities;

namespace DemoMVC.Controllers
{
    public class StudentController : Controller
    {
        private readonly ApplicationDbContext _context;

        public StudentController(ApplicationDbContext context)
        {
            _context = context;
        }

        // =========================================
        // 1. TRANG DANH SÁCH SINH VIÊN
        // =========================================
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        // =========================================
        // 2. AJAX - LẤY DANH SÁCH SINH VIÊN
        // =========================================
        [HttpGet]
        public async Task<IActionResult> GetStudents()
        {
            var students = await _context.Students
                .AsNoTracking()
                .OrderBy(s => s.StudentCode)
                .Select(s => new
                {
                    studentCode = s.StudentCode,
                    fullName = s.FullName,
                    facultyId = s.FacultyId,
                    facultyName = s.Faculty != null
                        ? s.Faculty.FacultyName
                        : "Chưa phân khoa"
                })
                .ToListAsync();

            return Ok(new
            {
                success = true,
                data = students
            });
        }

        // =========================================
        // 3. AJAX - LẤY DANH SÁCH KHOA
        // =========================================
        [HttpGet]
        public async Task<IActionResult> GetFaculties()
        {
            var faculties = await _context.Faculties
                .AsNoTracking()
                .OrderBy(f => f.FacultyName)
                .Select(f => new
                {
                    facultyId = f.FacultyId,
                    facultyName = f.FacultyName
                })
                .ToListAsync();

            return Ok(new
            {
                success = true,
                data = faculties
            });
        }

        // =========================================
        // 4. AJAX - THÊM SINH VIÊN
        // =========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAjax(
            [Bind("FullName,FacultyId")] Student student)
        {
            try
            {
                // Sinh mã sinh viên tự động
                student.StudentCode = await GenerateStudentCodeAsync();

                // Mã sinh viên không được gửi từ form
                ModelState.Remove(nameof(Student.StudentCode));

                if (!ModelState.IsValid)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Dữ liệu không hợp lệ.",
                        errors = GetValidationErrors()
                    });
                }

                // Kiểm tra khoa
                bool facultyExists = await _context.Faculties
                    .AnyAsync(f => f.FacultyId == student.FacultyId);

                if (!facultyExists)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Khoa được chọn không tồn tại."
                    });
                }

                // Kiểm tra mã trùng
                bool codeExists = await _context.Students
                    .AnyAsync(s => s.StudentCode == student.StudentCode);

                if (codeExists)
                {
                    return Conflict(new
                    {
                        success = false,
                        message = "Mã sinh viên đã tồn tại. Vui lòng thử lại."
                    });
                }

                _context.Students.Add(student);

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Thêm sinh viên thành công!",
                    data = new
                    {
                        studentCode = student.StudentCode
                    }
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            catch (DbUpdateException)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "Không thể lưu sinh viên vào Database."
                });
            }
        }

        // =========================================
        // 5. AJAX - SỬA SINH VIÊN
        // =========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditAjax(
            [Bind("StudentCode,FullName,FacultyId")] Student student)
        {
            if (string.IsNullOrWhiteSpace(student.StudentCode))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã sinh viên không hợp lệ."
                });
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Dữ liệu không hợp lệ.",
                    errors = GetValidationErrors()
                });
            }

            var existingStudent = await _context.Students
                .FirstOrDefaultAsync(
                    s => s.StudentCode == student.StudentCode
                );

            if (existingStudent == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy sinh viên."
                });
            }

            bool facultyExists = await _context.Faculties
                .AnyAsync(f => f.FacultyId == student.FacultyId);

            if (!facultyExists)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Khoa được chọn không tồn tại."
                });
            }

            try
            {
                // Chỉ cập nhật họ tên và khoa
                // Không thay đổi mã sinh viên
                existingStudent.FullName = student.FullName;
                existingStudent.FacultyId = student.FacultyId;

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Cập nhật sinh viên thành công!"
                });
            }
            catch (DbUpdateException)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "Không thể cập nhật sinh viên."
                });
            }
        }

        // =========================================
        // 6. AJAX - XÓA SINH VIÊN
        // =========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAjax(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã sinh viên không hợp lệ."
                });
            }

            var student = await _context.Students
                .FirstOrDefaultAsync(s => s.StudentCode == id);

            if (student == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy sinh viên."
                });
            }

            try
            {
                _context.Students.Remove(student);

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Xóa sinh viên thành công!"
                });
            }
            catch (DbUpdateException)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "Không thể xóa sinh viên."
                });
            }
        }

        // =========================================
        // 7. TỰ ĐỘNG SINH MÃ SINH VIÊN
        // =========================================
        private async Task<string> GenerateStudentCodeAsync()
        {
            const string prefix = "282105";

            var codes = await _context.Students
                .AsNoTracking()
                .Where(s => s.StudentCode.StartsWith(prefix))
                .Select(s => s.StudentCode)
                .ToListAsync();

            int maxSequence = codes
                .Where(code => code.Length == 10)
                .Select(code =>
                {
                    string suffix = code.Substring(6, 4);

                    return int.TryParse(suffix, out int number)
                        ? number
                        : 0;
                })
                .DefaultIfEmpty(0)
                .Max();

            int nextSequence = maxSequence + 1;

            if (nextSequence > 9999)
            {
                throw new InvalidOperationException(
                    "Đã vượt quá số lượng mã sinh viên."
                );
            }

            return prefix + nextSequence.ToString("D4");
        }

        // =========================================
        // 8. LẤY LỖI VALIDATION
        // =========================================
        private Dictionary<string, string[]> GetValidationErrors()
        {
            return ModelState
                .Where(x =>
                    x.Value != null &&
                    x.Value.Errors.Count > 0
                )
                .ToDictionary(
                    x => x.Key,
                    x => x.Value!.Errors
                        .Select(e =>
                            string.IsNullOrWhiteSpace(e.ErrorMessage)
                                ? "Dữ liệu không hợp lệ."
                                : e.ErrorMessage
                        )
                        .ToArray()
                );
        }
    }
}
