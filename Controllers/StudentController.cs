
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using DemoMVC.Data;
using DemoMVC.Models.Entities;

namespace DemoMVC.Controllers
{
    [Authorize]
    public class StudentController : Controller
    {
        private readonly ApplicationDbContext _context;

        public StudentController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. Trang quản lý sinh viên
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        // 2. AJAX - Lấy danh sách sinh viên có phân trang và tìm kiếm
        [HttpGet]
        public async Task<IActionResult> GetStudents(
            int page = 1,
            int pageSize = 5,
            string keyword = "")
        {
            // Kiểm tra tham số đầu vào
            page = Math.Max(1, page);

            // Chỉ chấp nhận các kích thước trang được quy định
            int[] allowedPageSizes = { 5, 10, 20, 50 };

            if (!allowedPageSizes.Contains(pageSize))
            {
                pageSize = 5;
            }

            keyword = (keyword ?? "").Trim();

            // Tạo truy vấn ban đầu
            var query = _context.Students
                .AsNoTracking()
                .AsQueryable();

            // Tìm theo mã sinh viên hoặc họ tên
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(s =>
                    s.StudentCode.Contains(keyword) ||
                    s.FullName.Contains(keyword));
            }

            // Đếm tổng số bản ghi sau khi tìm kiếm
            int totalItems = await query.CountAsync();

            // Tính tổng số trang
            int totalPages = Math.Max(
                1,
                (int)Math.Ceiling(totalItems / (double)pageSize)
            );

            // Đảm bảo trang hiện tại không vượt quá tổng số trang
            page = Math.Min(page, totalPages);

            // Lấy dữ liệu của trang hiện tại
            var students = await query
                .OrderBy(s => s.StudentCode)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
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
                data = students,
                pagination = new
                {
                    currentPage = page,
                    pageSize = pageSize,
                    totalItems = totalItems,
                    totalPages = totalPages
                }
            });
        }

        // 3. AJAX - Lấy danh sách khoa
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

        // 4. AJAX - Thêm sinh viên
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAjax(
            [Bind("FullName,FacultyId")] Student student)
        {
            try
            {
                student.StudentCode = await GenerateStudentCodeAsync();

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

        // 5. AJAX - Sửa sinh viên
        [HttpPost]
        [Authorize(Roles = "Admin")]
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

        // 6. AJAX - Xóa sinh viên
        [HttpPost]
        [Authorize(Roles = "Admin")]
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

        // 7. Tự động sinh mã sinh viên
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

        // 8. Lấy lỗi Validation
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
