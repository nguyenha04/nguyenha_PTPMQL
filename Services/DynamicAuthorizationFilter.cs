using DemoMVC.Data;
using DemoMVC.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;

namespace DemoMVC.Services;

public sealed class DynamicAuthorizationFilter : IAsyncAuthorizationFilter
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public DynamicAuthorizationFilter(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task OnAuthorizationAsync(
        AuthorizationFilterContext context)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor action)
        {
            context.Result = new ForbidResult();
            return;
        }

        if (context.Filters.OfType<IAllowAnonymousFilter>().Any()
            || action.MethodInfo
                .GetCustomAttributes(inherit: true)
                .OfType<IAllowAnonymous>()
                .Any()
            || action.ControllerTypeInfo
                .GetCustomAttributes(inherit: true)
                .OfType<IAllowAnonymous>()
                .Any())
        {
            return;
        }

        var principal = context.HttpContext.User;
        if (principal.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }

        var user = await _userManager.GetUserAsync(principal);
        if (user == null)
        {
            context.Result = new ChallengeResult();
            return;
        }

        var roleNames = await _userManager.GetRolesAsync(user);
        if (roleNames.Count == 0)
        {
            context.Result = new ForbidResult();
            return;
        }

        var roleIds = await _context.Roles
            .Where(role => role.Name != null && roleNames.Contains(role.Name))
            .Select(role => role.Id)
            .ToListAsync();

        var controllerName = action.ControllerName;
        var actionName = action.ActionName;
        var httpMethod = context.HttpContext.Request.Method.ToUpperInvariant();

        var isAllowed = await _context.RolePermissions
            .AsNoTracking()
            .AnyAsync(permission =>
                roleIds.Contains(permission.RoleId)
                && permission.ControllerName == controllerName
                && permission.ActionName == actionName
                && (permission.HttpMethod == httpMethod
                    || permission.HttpMethod == "*"));

        if (!isAllowed)
        {
            context.Result = new ForbidResult();
        }
    }
}
