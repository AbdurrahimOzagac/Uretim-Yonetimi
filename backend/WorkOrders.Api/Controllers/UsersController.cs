using Microsoft.AspNetCore.Mvc;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Services;

namespace WorkOrders.Api.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController(UserService users) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permission.ManageUsers)]
    public Task<PagedResult<UserResponse>> List([FromQuery] UserQuery query, CancellationToken ct) => users.ListAsync(query, ct);

    /// <summary>İş atanabilecek kişiler: üretim girebilen, açık hesaplar.</summary>
    [HttpGet("operators")]
    [RequirePermission(Permission.AssignOperators)]
    public Task<PagedResult<OperatorResponse>> ListOperators([FromQuery] OperatorQuery query, CancellationToken ct) =>
        users.ListOperatorsAsync(query, ct);

    [HttpPost]
    [RequirePermission(Permission.ManageUsers)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> Create(CreateUserRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await users.CreateAsync(request, ct));

    [HttpPut("{id:int}")]
    [RequirePermission(Permission.ManageUsers)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<UserResponse> Update(int id, UpdateUserRequest request, CancellationToken ct) => users.UpdateAsync(id, request, ct);

    [HttpPut("{id:int}/password")]
    [RequirePermission(Permission.ManageUsers)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(int id, ResetPasswordRequest request, CancellationToken ct)
    {
        await users.ResetPasswordAsync(id, request, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/audit")]
[RequirePermission(Permission.ViewAudit)]
public class AuditController(UserService users) : ControllerBase
{
    /// <summary>Kim neyi ne zaman değiştirdi; en yeni en üstte.</summary>
    [HttpGet]
    public Task<PagedResult<AuditEntryResponse>> List([FromQuery] AuditQuery query, CancellationToken ct) =>
        users.ListAuditAsync(query, ct);
}
