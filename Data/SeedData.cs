using DemoMVC.Models.Entities;
using DemoMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Data;

public static class SeedData
{
    private static readonly string[] DefaultRoles = ["Admin", "User"];

    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var serviceProvider = scope.ServiceProvider;
        var configuration = serviceProvider.GetRequiredService<IConfiguration>();
        var dbContext = serviceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var actionCatalog = serviceProvider.GetRequiredService<IActionPermissionCatalog>();

        foreach (var roleName in DefaultRoles)
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var roleResult = await roleManager.CreateAsync(new IdentityRole(roleName));
            EnsureSucceeded(roleResult, $"creating role '{roleName}'");
        }

        var email = configuration["SeedAdmin:Email"]?.Trim();
        var password = configuration["SeedAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "SeedAdmin:Email and SeedAdmin:Password must be configured using User Secrets or environment variables.");
        }

        var admin = await userManager.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = configuration["SeedAdmin:FullName"] ?? "System Administrator",
                EmailConfirmed = true
            };

            var createResult = await userManager.CreateAsync(admin, password);
            EnsureSucceeded(createResult, "creating the configured Admin account");
        }
        else if (!admin.EmailConfirmed)
        {
            admin.EmailConfirmed = true;
            var updateResult = await userManager.UpdateAsync(admin);
            EnsureSucceeded(updateResult, "confirming the configured Admin account");
        }

        if (!await userManager.IsInRoleAsync(admin, "Admin"))
        {
            var roleResult = await userManager.AddToRoleAsync(admin, "Admin");
            EnsureSucceeded(roleResult, "assigning the Admin role");
        }

        await InitializeDefaultPermissionsAsync(
            dbContext,
            roleManager,
            actionCatalog);
    }

    private static async Task InitializeDefaultPermissionsAsync(
        ApplicationDbContext dbContext,
        RoleManager<IdentityRole> roleManager,
        IActionPermissionCatalog actionCatalog)
    {
        const string seedKey = "Lesson14DefaultsV1";
        var adminRole = await roleManager.FindByNameAsync("Admin")
            ?? throw new InvalidOperationException("The Admin role was not seeded.");
        var userRole = await roleManager.FindByNameAsync("User")
            ?? throw new InvalidOperationException("The User role was not seeded.");
        var actions = actionCatalog.GetProtectedActions();
        var isInitialSeed = !await dbContext.PermissionSeedStates
            .AnyAsync(state => state.Key == seedKey);

        var existingAdminKeys = await dbContext.RolePermissions
            .Where(permission => permission.RoleId == adminRole.Id)
            .Select(permission => new
            {
                permission.ControllerName,
                permission.ActionName,
                permission.HttpMethod
            })
            .ToListAsync();
        var existingAdminKeySet = existingAdminKeys
            .Select(permission =>
                $"{permission.ControllerName}|{permission.ActionName}|{permission.HttpMethod}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        dbContext.RolePermissions.AddRange(
            actions
                .Where(action => !existingAdminKeySet.Contains(action.Key))
                .Select(action => new RolePermission
                {
                    RoleId = adminRole.Id,
                    ControllerName = action.ControllerName,
                    ActionName = action.ActionName,
                    HttpMethod = action.HttpMethod
                }));

        if (!isInitialSeed)
        {
            await dbContext.SaveChangesAsync();
            return;
        }

        var defaultUserActions = actions
            .Where(action =>
                (action.ControllerName == "Student"
                 && action.HttpMethod == "GET"
                 && action.ActionName is "Index" or "GetStudents" or "GetFaculties")
                || (action.ControllerName == "Faculty"
                    && action.ActionName is "Index" or "Details"
                    && action.HttpMethod is "GET" or "*")
                || (action.ControllerName == "Account"
                    && action.ActionName == "Logout"
                    && action.HttpMethod == "POST"))
            .ToArray();

        var requiredUserActions = new[]
        {
            ("Student", "Index"),
            ("Student", "GetStudents"),
            ("Student", "GetFaculties"),
            ("Faculty", "Index"),
            ("Faculty", "Details"),
            ("Account", "Logout")
        };
        var missingActions = requiredUserActions
            .Where(required => !defaultUserActions.Any(action =>
                action.ControllerName == required.Item1
                && action.ActionName == required.Item2))
            .ToArray();
        if (missingActions.Length > 0)
        {
            throw new InvalidOperationException(
                "Could not initialize default User permissions for: "
                + string.Join(", ", missingActions.Select(action =>
                    $"{action.Item1}/{action.Item2}")));
        }

        dbContext.RolePermissions.AddRange(
            defaultUserActions.Select(action => new RolePermission
            {
                RoleId = userRole.Id,
                ControllerName = action.ControllerName,
                ActionName = action.ActionName,
                HttpMethod = action.HttpMethod
            }));

        dbContext.PermissionSeedStates.Add(new PermissionSeedState
        {
            Key = seedKey
        });

        await dbContext.SaveChangesAsync();
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"Identity failed while {operation}: {errors}");
        }
    }
}
