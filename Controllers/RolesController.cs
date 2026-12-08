using DemoMVC.Models.ViewModels;
using DemoMVC.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

[Authorize]
public sealed class RolesController : Controller
{
    private static readonly HashSet<string> SystemRoles =
        new(StringComparer.OrdinalIgnoreCase) { "Admin", "User" };

    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public RolesController(
        RoleManager<IdentityRole> roleManager,
        UserManager<ApplicationUser> userManager)
    {
        _roleManager = roleManager;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var roles = await _roleManager.Roles
            .OrderBy(role => role.Name)
            .ToListAsync();

        return View(roles);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new RoleEditVM());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RoleEditVM model)
    {
        model.Name = model.Name?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(model.Name)
            && await _roleManager.RoleExistsAsync(model.Name))
        {
            ModelState.AddModelError(nameof(model.Name), "Role này đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _roleManager.CreateAsync(new IdentityRole(model.Name));
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(model);
        }

        TempData["Success"] = "Tạo Role thành công.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var role = await _roleManager.FindByIdAsync(id);
        if (role == null)
        {
            return NotFound();
        }

        return View(new RoleEditVM
        {
            Id = role.Id,
            Name = role.Name ?? string.Empty,
            IsSystemRole = SystemRoles.Contains(role.Name ?? string.Empty)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(RoleEditVM model)
    {
        var role = await _roleManager.FindByIdAsync(model.Id ?? string.Empty);
        if (role == null)
        {
            return NotFound();
        }

        model.Name = model.Name?.Trim() ?? string.Empty;
        model.IsSystemRole = SystemRoles.Contains(role.Name ?? string.Empty);
        if (model.IsSystemRole
            && !string.Equals(role.Name, model.Name, StringComparison.Ordinal))
        {
            ModelState.AddModelError(
                nameof(model.Name),
                "Không thể đổi tên Role hệ thống Admin hoặc User.");
        }

        if (!string.IsNullOrWhiteSpace(model.Name)
            && !string.Equals(role.Name, model.Name, StringComparison.OrdinalIgnoreCase)
            && await _roleManager.RoleExistsAsync(model.Name))
        {
            ModelState.AddModelError(nameof(model.Name), "Role này đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        role.Name = model.Name;
        var result = await _roleManager.UpdateAsync(role);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(model);
        }

        TempData["Success"] = "Cập nhật Role thành công.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(string id)
    {
        var role = await _roleManager.FindByIdAsync(id);
        if (role == null)
        {
            return NotFound();
        }

        ViewData["MemberCount"] =
            (await _userManager.GetUsersInRoleAsync(role.Name ?? string.Empty)).Count;

        return View(new RoleEditVM
        {
            Id = role.Id,
            Name = role.Name ?? string.Empty,
            IsSystemRole = SystemRoles.Contains(role.Name ?? string.Empty)
        });
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var role = await _roleManager.FindByIdAsync(id);
        if (role == null)
        {
            return NotFound();
        }

        if (SystemRoles.Contains(role.Name ?? string.Empty))
        {
            TempData["Error"] = "Không thể xóa Role hệ thống Admin hoặc User.";
            return RedirectToAction(nameof(Index));
        }

        if ((await _userManager.GetUsersInRoleAsync(role.Name ?? string.Empty)).Count > 0)
        {
            TempData["Error"] = "Hãy gỡ Role khỏi mọi tài khoản trước khi xóa.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _roleManager.DeleteAsync(role);
        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(
                " ",
                result.Errors.Select(error => error.Description));
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = "Đã xóa Role.";
        return RedirectToAction(nameof(Index));
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}
