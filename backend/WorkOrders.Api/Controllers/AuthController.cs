using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Entities;
using WorkOrders.Api.Services;

namespace WorkOrders.Api.Controllers;

/// <summary>Giriş ve kendi hesabı. Giriş dışındaki adresler, rolü olmayan kullanıcıya da açıktır.</summary>
[ApiController]
[Route("api/auth")]
public class AuthController(UserManager<User> users, SignInManager<User> signIn, UserService service, CurrentUser current)
    : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        // Bütün başarısız durumlar aynı mesajı verir; hangi kullanıcı adının var olduğu anlaşılmaz.
        const string failed = "Kullanıcı adı veya şifre yanlış. Art arda 5 hatalı denemede hesap 5 dakika kilitlenir.";
        var user = await users.FindByNameAsync(request.UserName!.Trim());
        if (user is null)
        {
            service.SimulatePasswordCheck(request.Password!);
            return Problem(failed, statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await signIn.CheckPasswordSignInAsync(user, request.Password!, lockoutOnFailure: true);
        if (!result.Succeeded) return Problem(failed, statusCode: StatusCodes.Status401Unauthorized);
        if (!user.IsActive)
            return Problem("Hesabınız kapalı. Sistem yöneticinize başvurun.", statusCode: StatusCodes.Status401Unauthorized);

        await signIn.SignInAsync(user, isPersistent: false);
        return NoContent();
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<MeResponse> Me(CancellationToken ct)
    {
        var user = await service.GetAsync(current.Id, ct);
        return new MeResponse(user.Id, user.UserName, user.FullName, user.MustChangePassword, user.Roles, Permissions.Of(User));
    }

    [HttpPut("password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        // Şifre değişince diğer oturumlar kapanır, bu oturum yeni bilgilerle sürer.
        await signIn.RefreshSignInAsync(await service.ChangeOwnPasswordAsync(request, ct));
        return NoContent();
    }

    [HttpGet("activity")]
    public Task<PagedResult<AuditEntryResponse>> Activity([FromQuery] PageQuery query, CancellationToken ct) =>
        service.ListAuditAsync(new AuditQuery { UserId = current.Id, Page = query.Page, PageSize = query.PageSize }, ct);
}
