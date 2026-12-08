using DemoMVC.Models.Entities;
using DemoMVC.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

[Authorize]
public sealed class UserRolesController : Controller
{
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public UserRolesController(
        RoleManager<IdentityRole> roleManager,
        UserManager<ApplicationUser> userManager)
    {
        _roleManager = roleManager;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var users = await _userManager.Users
            .OrderBy(user => user.Email)
            .ToListAsync();
        var roles = await _roleManager.Roles
            .OrderBy(role => role.Name)
            .ToListAsync();
        var models = new List<UserRoleVM>(users.Count);

        foreach (var user in users)
        {
            var userRoles = await _userManager.GetRolesAsync(user);
            models.Add(new UserRoleVM
            {
                UserId = user.Id,
                Email = user.Email ?? user.UserName ?? string.Empty,
                FullName = user.FullName,
                Roles = roles.Select(role => new UserRoleOptionVM
                {
                    RoleId = role.Id,
                    RoleName = role.Name ?? string.Empty,
                    Selected = userRoles.Contains(role.Name ?? string.Empty)
                }).ToList()
            });
        }

        return View(models);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        return View(await BuildViewModelAsync(user));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UserRoleVM model)
    {
        var user = await _userManager.FindByIdAsync(model.UserId);
        if (user == null)
        {
            return NotFound();
        }

        var roles = await _roleManager.Roles.ToListAsync();
        var selectedRoleIds = model.SelectedRoleIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.Ordinal);
        if (selectedRoleIds.Except(roles.Select(role => role.Id)).Any())
        {
            ModelState.AddModelError(
                nameof(model.SelectedRoleIds),
                "Danh sách Role không hợp lệ.");
        }

        var selectedRoleNames = roles
            .Where(role => selectedRoleIds.Contains(role.Id))
            .Select(role => role.Name ?? string.Empty)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var currentRoleNames = (await _userManager.GetRolesAsync(user))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var isEditingSelf = _userManager.GetUserId(User) == user.Id;

        if (isEditingSelf
            && currentRoleNames.Contains("Admin")
            && !selectedRoleNames.Contains("Admin"))
        {
            ModelState.AddModelError(
                nameof(model.SelectedRoleIds),
                "Không thể tự gỡ Role Admin khỏi tài khoản đang đăng nhập.");
        }

        if (currentRoleNames.Contains("Admin")
            && !selectedRoleNames.Contains("Admin")
            && (await _userManager.GetUsersInRoleAsync("Admin")).Count <= 1)
        {
            ModelState.AddModelError(
                nameof(model.SelectedRoleIds),
                "Không thể gỡ Role Admin cuối cùng.");
        }

        if (!ModelState.IsValid)
        {
            model = await BuildViewModelAsync(user, selectedRoleIds);
            return View(model);
        }

        var rolesToAdd = selectedRoleNames
            .Except(currentRoleNames, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var rolesToRemove = currentRoleNames
            .Except(selectedRoleNames, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var addResult = await _userManager.AddToRolesAsync(user, rolesToAdd);
        if (!addResult.Succeeded)
        {
            AddIdentityErrors(addResult);
            return View(await BuildViewModelAsync(user, selectedRoleIds));
        }

        var removeResult = await _userManager.RemoveFromRolesAsync(user, rolesToRemove);
        if (!removeResult.Succeeded)
        {
            AddIdentityErrors(removeResult);
            return View(await BuildViewModelAsync(user));
        }

        TempData["Success"] = "Cập nhật Role cho tài khoản thành công.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<UserRoleVM> BuildViewModelAsync(
        ApplicationUser user,
        HashSet<string>? selectedRoleIds = null)
    {
        var roles = await _roleManager.Roles
            .OrderBy(role => role.Name)
            .ToListAsync();
        var currentRoleNames = (await _userManager.GetRolesAsync(user))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        selectedRoleIds ??= roles
            .Where(role => currentRoleNames.Contains(role.Name ?? string.Empty))
            .Select(role => role.Id)
            .ToHashSet(StringComparer.Ordinal);

        return new UserRoleVM
        {
            UserId = user.Id,
            Email = user.Email ?? user.UserName ?? string.Empty,
            FullName = user.FullName,
            SelectedRoleIds = selectedRoleIds.ToList(),
            Roles = roles.Select(role => new UserRoleOptionVM
            {
                RoleId = role.Id,
                RoleName = role.Name ?? string.Empty,
                Selected = selectedRoleIds.Contains(role.Id)
            }).ToList()
        };
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}
