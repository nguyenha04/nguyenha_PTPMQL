using DemoMVC.Data;
using DemoMVC.Models.Entities;
using DemoMVC.Models.ViewModels;
using DemoMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

[Authorize]
public sealed class RolePermissionsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IActionPermissionCatalog _actionCatalog;

    public RolePermissionsController(
        ApplicationDbContext context,
        RoleManager<IdentityRole> roleManager,
        IActionPermissionCatalog actionCatalog)
    {
        _context = context;
        _roleManager = roleManager;
        _actionCatalog = actionCatalog;
    }

    public async Task<IActionResult> Index()
    {
        var roles = await _roleManager.Roles
            .OrderBy(role => role.Name)
            .ToListAsync();

        return View(roles);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var role = await _roleManager.FindByIdAsync(id);
        if (role == null)
        {
            return NotFound();
        }

        var existingKeys = await _context.RolePermissions
            .Where(permission => permission.RoleId == role.Id)
            .Select(permission => new
            {
                permission.ControllerName,
                permission.ActionName,
                permission.HttpMethod
            })
            .ToListAsync();
        var selectedKeys = existingKeys
            .Select(permission =>
                $"{permission.ControllerName}|{permission.ActionName}|{permission.HttpMethod}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return View(BuildViewModel(role, selectedKeys));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(RolePermissionVM model)
    {
        var role = await _roleManager.FindByIdAsync(model.RoleId);
        if (role == null)
        {
            return NotFound();
        }

        var availableActions = _actionCatalog.GetProtectedActions();
        var availableByKey = availableActions
            .ToDictionary(action => action.Key, StringComparer.OrdinalIgnoreCase);
        var selectedKeys = model.SelectedPermissionKeys
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var unknownKeys = selectedKeys
            .Where(key => !availableByKey.ContainsKey(key))
            .ToArray();
        if (unknownKeys.Length > 0)
        {
            ModelState.AddModelError(
                nameof(model.SelectedPermissionKeys),
                "Có quyền gửi lên không nằm trong danh sách Action hợp lệ.");
        }

        if (string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            var requiredManagementKeys = availableActions
                .Where(action => action.ControllerName is
                    "Roles" or "UserRoles" or "RolePermissions")
                .Select(action => action.Key)
                .ToArray();
            if (requiredManagementKeys.Any(key => !selectedKeys.Contains(key)))
            {
                ModelState.AddModelError(
                    nameof(model.SelectedPermissionKeys),
                    "Không thể gỡ toàn bộ quyền quản trị Role/User/Permission khỏi Admin.");
            }
        }

        if (!ModelState.IsValid)
        {
            return View(BuildViewModel(role, selectedKeys));
        }

        var currentPermissions = await _context.RolePermissions
            .Where(permission => permission.RoleId == role.Id)
            .ToListAsync();
        var currentByKey = currentPermissions.ToDictionary(
            permission =>
                $"{permission.ControllerName}|{permission.ActionName}|{permission.HttpMethod}",
            StringComparer.OrdinalIgnoreCase);

        _context.RolePermissions.RemoveRange(
            currentPermissions.Where(permission =>
                !selectedKeys.Contains(
                    $"{permission.ControllerName}|{permission.ActionName}|{permission.HttpMethod}")));

        _context.RolePermissions.AddRange(
            selectedKeys
                .Where(key => !currentByKey.ContainsKey(key))
                .Select(key => availableByKey[key])
                .Select(action => new RolePermission
                {
                    RoleId = role.Id,
                    ControllerName = action.ControllerName,
                    ActionName = action.ActionName,
                    HttpMethod = action.HttpMethod
                }));

        await _context.SaveChangesAsync();

        TempData["Success"] = $"Đã cập nhật quyền cho Role {role.Name}.";
        return RedirectToAction(nameof(Index));
    }

    private RolePermissionVM BuildViewModel(
        IdentityRole role,
        HashSet<string> selectedKeys)
    {
        var actions = _actionCatalog.GetProtectedActions();
        return new RolePermissionVM
        {
            RoleId = role.Id,
            RoleName = role.Name ?? string.Empty,
            SelectedPermissionKeys = selectedKeys.ToList(),
            Permissions = actions.Select(action => new RolePermissionOptionVM
            {
                Key = action.Key,
                ControllerName = action.ControllerName,
                ActionName = action.ActionName,
                HttpMethod = action.HttpMethod,
                Allowed = selectedKeys.Contains(action.Key)
            }).ToList()
        };
    }
}
