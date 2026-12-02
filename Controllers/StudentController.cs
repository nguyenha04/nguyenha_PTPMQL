
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using DemoMVC.Data;
using DemoMVC.Models.Entities;
using DemoMVC.Models.ViewModels;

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
        // 1. DANH SÁCH SINH VIÊN - GET
        // =========================================
        public async Task<IActionResult> Index()
        {
            var students = await _context.Students
                .AsNoTracking()
                .Select(s => new StudentVM
                {
                    StudentCode = s.StudentCode,
                    FullName = s.FullName,
                    FacultyName = s.Faculty != null
                        ? s.Faculty.FacultyName
                        : "Chưa phân khoa"
                })
                .ToListAsync();

            return View(students);
        }

        // =========================================
        // 2. CHI TIẾT - GET
        // =========================================
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var student = await _context.Students
                .AsNoTracking()
                .Include(s => s.Faculty)
                .FirstOrDefaultAsync(s => s.StudentCode == id);

            if (student == null)
                return NotFound();

            return View(student);
        }

        // =========================================
        // 3. CREATE - GET
        // =========================================
        public async Task<IActionResult> Create()
        {
            await LoadFacultiesAsync();
            return View();
        }

        // =========================================
        // 4. CREATE - POST
        // =========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("FullName,FacultyId")] Student student)
        {
            // Sinh mã tự động
            try
            {
                student.StudentCode = await GenerateStudentCodeAsync();
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                await LoadFacultiesAsync(student.FacultyId);
                return View(student);
            }

            // Mã không được nhập từ form nên bỏ lỗi validation cũ
            ModelState.Remove(nameof(Student.StudentCode));

            if (!ModelState.IsValid)
            {
                await LoadFacultiesAsync(student.FacultyId);
                return View(student);
            }

            try
            {
                // Kiểm tra mã đã tồn tại
                bool exists = await _context.Students
                    .AnyAsync(s => s.StudentCode == student.StudentCode);

                if (exists)
                {
                    ModelState.AddModelError(
                        "",
                        "Mã sinh viên đã tồn tại. Vui lòng thử lại."
                    );

                    await LoadFacultiesAsync(student.FacultyId);
                    return View(student);
                }

                _context.Students.Add(student);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    $"Thêm sinh viên thành công! Mã: {student.StudentCode}";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    "",
                    "Không thể thêm sinh viên. Hãy kiểm tra dữ liệu và thử lại."
                );

                await LoadFacultiesAsync(student.FacultyId);
                return View(student);
            }
        }

        // =========================================
        // 5. EDIT - GET
        // =========================================
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var student = await _context.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.StudentCode == id);

            if (student == null)
                return NotFound();

            await LoadFacultiesAsync(student.FacultyId);

            return View(student);
        }

        // =========================================
        // 6. EDIT - POST
        // =========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            string id,
            [Bind("StudentCode,FullName,FacultyId")] Student student)
        {
            if (string.IsNullOrWhiteSpace(id) ||
                id != student.StudentCode)
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                await LoadFacultiesAsync(student.FacultyId);
                return View(student);
            }

            try
            {
                // Lấy bản ghi hiện tại từ database
                var existingStudent = await _context.Students
                    .FirstOrDefaultAsync(s => s.StudentCode == id);

                if (existingStudent == null)
                    return NotFound();

                // Chỉ cập nhật hai trường được phép
                existingStudent.FullName = student.FullName;
                existingStudent.FacultyId = student.FacultyId;

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Cập nhật sinh viên thành công!";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException)
            {
                bool exists = await _context.Students
                    .AnyAsync(s => s.StudentCode == id);

                if (!exists)
                    return NotFound();

                throw;
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    "",
                    "Không thể cập nhật sinh viên. Vui lòng kiểm tra lại dữ liệu."
                );

                await LoadFacultiesAsync(student.FacultyId);
                return View(student);
            }
        }

        // =========================================
        // 7. DELETE - GET
        // =========================================
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var student = await _context.Students
                .AsNoTracking()
                .Include(s => s.Faculty)
                .FirstOrDefaultAsync(s => s.StudentCode == id);

            if (student == null)
                return NotFound();

            return View(student);
        }

        // =========================================
        // 8. DELETE - POST
        // =========================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest();

            var student = await _context.Students
                .FirstOrDefaultAsync(s => s.StudentCode == id);

            if (student == null)
                return NotFound();

            try
            {
                _context.Students.Remove(student);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Xóa sinh viên thành công!";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] =
                    "Không thể xóa sinh viên. Vui lòng thử lại.";

                return RedirectToAction(nameof(Index));
            }
        }

        // =========================================
        // 9. SINH MÃ SINH VIÊN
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
                    "Đã vượt quá số lượng mã sinh viên cho tiền tố 282105."
                );
            }

            return prefix + nextSequence.ToString("D4");
        }

        // =========================================
        // 10. NẠP DANH SÁCH KHOA
        // =========================================
        private async Task LoadFacultiesAsync(
            string? selectedFaculty = null)
        {
            var faculties = await _context.Faculties
                .AsNoTracking()
                .OrderBy(f => f.FacultyName)
                .ToListAsync();

            ViewData["FacultyId"] = new SelectList(
                faculties,
                "FacultyId",
                "FacultyName",
                selectedFaculty
            );
        }
    }
}
