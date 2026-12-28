using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Common;

public enum Permission
{
    View,
    Produce,
    VoidAny,
    ShortClose,
    AssignOperators,
    Plan,
    StopMachines,
    ManageMachines,
    ViewReports,
    CompareOperators,
    ViewAudit,
    ManageUsers,
    Monitor
}

/// <summary>Hangi rol neyi yapabilir sorusunun tek cevabı. Arayüz de yetkileri buradan alır (GET /api/auth/me).</summary>
public static class Permissions
{
    /// <summary>Şifresini değiştirmesi gereken kullanıcı, değiştirene kadar hiçbir yetkiyi kullanamaz.</summary>
    public const string MustChangePasswordClaim = "must_change_password";

    private static readonly Dictionary<Role, Permission[]> ByRole = new()
    {
        [Role.Operator] = [Permission.View, Permission.Produce],
        [Role.ShiftLead] =
        [
            Permission.View, Permission.Produce, Permission.VoidAny, Permission.ShortClose, Permission.AssignOperators,
            Permission.StopMachines, Permission.ViewReports, Permission.CompareOperators, Permission.Monitor
        ],
        [Role.Planner] = [Permission.View, Permission.Plan, Permission.AssignOperators, Permission.ViewReports, Permission.Monitor],
        [Role.Maintenance] = [Permission.View, Permission.StopMachines, Permission.ManageMachines, Permission.ViewReports, Permission.Monitor],
        [Role.Management] = [Permission.View, Permission.ViewReports, Permission.CompareOperators, Permission.ViewAudit, Permission.Monitor],
        [Role.Admin] = [Permission.View, Permission.ViewAudit, Permission.ManageUsers]
    };

    /// <summary>Üretim girebilen, yani iş atanabilen roller.</summary>
    public static readonly string[] ProducerRoles =
        ByRole.Where(r => r.Value.Contains(Permission.Produce)).Select(r => r.Key.ToString()).ToArray();

    public static IReadOnlyList<Permission> Of(ClaimsPrincipal user) =>
        user.HasClaim(c => c.Type == MustChangePasswordClaim)
            ? []
            : ByRole.Where(r => user.IsInRole(r.Key.ToString())).SelectMany(r => r.Value).Distinct().Order().ToList();

    public static bool Has(ClaimsPrincipal user, Permission permission) => Of(user).Contains(permission);
}

/// <summary>Adresi yalnızca bu yetkisi olanlara açar.</summary>
public class RequirePermissionAttribute(Permission permission) : AuthorizeAttribute(permission.ToString())
{
    public Permission Permission { get; } = permission;
}
