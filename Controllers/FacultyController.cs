
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using DemoMVC.Data;
using DemoMVC.Models.Entities;

namespace DemoMVC.Controllers
{
    [Authorize]
    public class FacultyController : Controller
    {
        private readonly ApplicationDbContext _context;

        public FacultyController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. READ: Hiển thị danh sách khoa
        public async Task<IActionResult> Index()
        {
            var faculties = await _context.Faculties
                .AsNoTracking()
                .OrderBy(f => f.FacultyId)
                .ToListAsync();

            return View(faculties);
        }

        // 2. CREATE: Hiển thị form thêm khoa
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public IActionResult Create()
        {
            return View();
        }

        // CREATE: Lưu khoa mới
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("FacultyId,FacultyName")] Faculty faculty)
        {
            faculty.FacultyId = faculty.FacultyId?.Trim() ?? "";
            faculty.FacultyName = faculty.FacultyName?.Trim() ?? "";

            // Kiểm tra dữ liệu sau khi loại bỏ khoảng trắng
            ModelState.Clear();
            TryValidateModel(faculty);

            if (!ModelState.IsValid)
            {
                return View(faculty);
            }

            // Kiểm tra mã khoa trùng
            bool exists = await _context.Faculties
                .AnyAsync(f => f.FacultyId == faculty.FacultyId);

            if (exists)
            {
                ModelState.AddModelError(
                    nameof(faculty.FacultyId),
                    "Mã khoa đã tồn tại."
                );

                return View(faculty);
            }

            _context.Faculties.Add(faculty);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Thêm khoa thành công.";
            return RedirectToAction(nameof(Index));
        }

        // 3. DETAILS: Xem chi tiết khoa
        [HttpGet]
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var faculty = await _context.Faculties
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.FacultyId == id);

            if (faculty == null)
            {
                return NotFound();
            }

            return View(faculty);
        }

        // 4. UPDATE: Hiển thị form sửa khoa
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var faculty = await _context.Faculties.FindAsync(id);

            if (faculty == null)
            {
                return NotFound();
            }

            return View(faculty);
        }

        // UPDATE: Lưu thông tin khoa
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            string id,
            [Bind("FacultyId,FacultyName")] Faculty faculty)
        {
            if (id != faculty.FacultyId)
            {
                return NotFound();
            }

            faculty.FacultyName = faculty.FacultyName?.Trim() ?? "";

            ModelState.Clear();
            TryValidateModel(faculty);

            if (!ModelState.IsValid)
            {
                return View(faculty);
            }

            var existingFaculty = await _context.Faculties.FindAsync(id);

            if (existingFaculty == null)
            {
                return NotFound();
            }

            // Chỉ cập nhật tên, không thay đổi mã khoa
            existingFaculty.FacultyName = faculty.FacultyName;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật khoa thành công.";
            return RedirectToAction(nameof(Index));
        }

        // 5. DELETE: Hiển thị trang xác nhận xóa
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var faculty = await _context.Faculties
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.FacultyId == id);

            if (faculty == null)
            {
                return NotFound();
            }

            return View(faculty);
        }

        // DELETE: Thực hiện xóa khoa
        [HttpPost, ActionName("Delete")]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var faculty = await _context.Faculties.FindAsync(id);

            if (faculty == null)
            {
                return NotFound();
            }

            // Kiểm tra sinh viên đang thuộc khoa
            bool hasStudents = await _context.Students
                .AnyAsync(s => s.FacultyId == id);

            if (hasStudents)
            {
                TempData["Error"] =
                    "Không thể xóa khoa vì vẫn còn sinh viên thuộc khoa này.";

                return RedirectToAction(nameof(Index));
            }

            _context.Faculties.Remove(faculty);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Xóa khoa thành công.";
            return RedirectToAction(nameof(Index));
        }
    }
}
