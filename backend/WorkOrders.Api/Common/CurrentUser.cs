using System.Security.Claims;

namespace WorkOrders.Api.Common;

/// <summary>İsteği yapan, giriş yapmış kullanıcı.</summary>
public class CurrentUser(IHttpContextAccessor accessor)
{
    public const string FullNameClaim = "full_name";

    private ClaimsPrincipal Principal => accessor.HttpContext!.User;

    public int Id => int.Parse(Principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public string Name => Principal.FindFirstValue(FullNameClaim)!;
    public bool Can(Permission permission) => Permissions.Has(Principal, permission);
}
