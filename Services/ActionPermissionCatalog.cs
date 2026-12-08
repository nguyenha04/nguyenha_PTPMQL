using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace DemoMVC.Services;

public sealed record ActionPermissionDescriptor(
    string ControllerName,
    string ActionName,
    string HttpMethod)
{
    public string Key => $"{ControllerName}|{ActionName}|{HttpMethod}";
}

public interface IActionPermissionCatalog
{
    IReadOnlyList<ActionPermissionDescriptor> GetProtectedActions();
}

public sealed class ActionPermissionCatalog : IActionPermissionCatalog
{
    private readonly IActionDescriptorCollectionProvider _actionDescriptors;

    public ActionPermissionCatalog(
        IActionDescriptorCollectionProvider actionDescriptors)
    {
        _actionDescriptors = actionDescriptors;
    }

    public IReadOnlyList<ActionPermissionDescriptor> GetProtectedActions()
    {
        return _actionDescriptors.ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .Where(action => !AllowsAnonymous(action))
            .SelectMany(GetPermissions)
            .DistinctBy(permission => permission.Key, StringComparer.OrdinalIgnoreCase)
            .OrderBy(permission => permission.ControllerName)
            .ThenBy(permission => permission.ActionName)
            .ThenBy(permission => permission.HttpMethod)
            .ToArray();
    }

    private static bool AllowsAnonymous(
        ControllerActionDescriptor action)
    {
        return action.MethodInfo
                   .GetCustomAttributes(inherit: true)
                   .OfType<IAllowAnonymous>()
                   .Any()
               || action.ControllerTypeInfo
                   .GetCustomAttributes(inherit: true)
                   .OfType<IAllowAnonymous>()
                   .Any();
    }

    private static IEnumerable<ActionPermissionDescriptor> GetPermissions(
        ControllerActionDescriptor action)
    {
        var httpMethods = action.ActionConstraints?
            .OfType<HttpMethodActionConstraint>()
            .SelectMany(constraint => constraint.HttpMethods)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (httpMethods == null || httpMethods.Length == 0)
        {
            yield return new ActionPermissionDescriptor(
                action.ControllerName,
                action.ActionName,
                "*");
            yield break;
        }

        foreach (var httpMethod in httpMethods)
        {
            yield return new ActionPermissionDescriptor(
                action.ControllerName,
                action.ActionName,
                httpMethod.ToUpperInvariant());
        }
    }
}
