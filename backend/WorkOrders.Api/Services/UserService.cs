using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class UserService(
    AppDbContext db, UserManager<User> users, IPasswordHasher<User> hasher, CurrentUser current, AuditLog audit,
    IConfiguration configuration, FactoryClock clock, ILogger<UserService> logger)
{
    private static readonly Lazy<string> DummyHash = new(() => new PasswordHasher<User>().HashPassword(null!, Guid.NewGuid().ToString()));

    private Expression<Func<User, UserResponse>> ToResponse() => u => new UserResponse(
        u.Id, u.UserName!, u.FullName, u.IsActive, u.MustChangePassword,
        db.UserRoles.Where(ur => ur.UserId == u.Id).Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r)
            .OrderBy(r => r.Id).Select(r => r.Name!).ToList(),
        u.CreatedAt);

    /// <summary>
    /// Hiç kullanıcı yoksa ilk hesabı açar. Kimse kendi rolünü değiştiremediği için bu hesap bütün
    /// rollerle başlar; yoksa uygulamanın geri kalanına giremezdi.
    /// </summary>
    public async Task EnsureFirstAdminAsync()
    {
        if (await db.Users.AnyAsync()) return;
        var password = configuration["Auth:AdminPassword"];
        if (string.IsNullOrEmpty(password))
        {
            logger.LogError("Hiç kullanıcı yok ve ADMIN_PASSWORD verilmemiş; kimse giriş yapamaz.");
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        var admin = new User { UserName = "admin", FullName = "Yönetici", CreatedAt = DateTimeOffset.UtcNow };
        Ensure(await users.CreateAsync(admin, password));
        Ensure(await users.AddToRolesAsync(admin, Enum.GetNames<Role>()));
        await transaction.CommitAsync();

        static void Ensure(IdentityResult result)
        {
            if (!result.Succeeded)
                throw new InvalidOperationException("İlk hesap açılamadı. ADMIN_PASSWORD en az 8 karakter olmalıdır.");
        }
    }

    /// <summary>Kullanıcı yoksa da şifre özeti hesaplanır; yanıt süresi hangi hesapların var olduğunu ele vermez.</summary>
    public void SimulatePasswordCheck(string password) => hasher.VerifyHashedPassword(null!, DummyHash.Value, password);

    public Task<PagedResult<UserResponse>> ListAsync(UserQuery query, CancellationToken ct)
    {
        var list = db.Users.AsNoTracking();
        if (query.IsActive is { } active) list = list.Where(u => u.IsActive == active);
        list = Filter(list, query.Role, query.Search)
            .WhereContains(u => u.FullName, query.FullName).WhereContains(u => u.UserName, query.UserName)
            .WhereDay(u => u.CreatedAt, query.CreatedFrom, query.CreatedTo, clock);
        var sorted = query.Sort switch
        {
            UserSort.FullName => list.SortBy(u => EF.Functions.Collate(u.FullName, Sorting.TurkishCollation), query.Desc),
            UserSort.IsActive => list.SortBy(u => u.IsActive, query.Desc),
            UserSort.CreatedAt => list.SortBy(u => u.CreatedAt, query.Desc),
            _ => list.SortBy(u => u.UserName, query.Desc)
        };
        return sorted.ThenSortBy(u => u.Id, query.Desc).ToPagedResultAsync(query, ToResponse(), ct);
    }

    private IQueryable<User> Filter(IQueryable<User> list, Role? role, string? search)
    {
        if (role is { } wanted)
        {
            var name = wanted.ToString();
            list = list.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == name)));
        }
        if (string.IsNullOrWhiteSpace(search)) return list;
        var pattern = SearchText.Contains(search);
        return list.Where(u => EF.Functions.Like(u.SearchText, pattern, SearchText.Escape));
    }

    public async Task<PagedResult<OperatorResponse>> ListOperatorsAsync(OperatorQuery query, CancellationToken ct)
    {
        var open = db.WorkOrders.Where(w => w.Status == WorkOrderStatus.Pending || w.Status == WorkOrderStatus.InProgress);
        var list = Filter(db.Producers().AsNoTracking(), query.Role, query.Search);
        if (query.Idle) list = list.Where(u => !open.Any(w => w.AssignedToId == u.Id));

        var page = await list.OrderBy(u => EF.Functions.Collate(u.FullName, Sorting.TurkishCollation)).ThenBy(u => u.Id)
            .ToPagedResultAsync(query, u => new OperatorResponse(u.Id, u.FullName, 0), ct);

        // Açık işler tek seferde sayılır; kişi başına saymak o kişinin yıllar boyu yaptığı bütün işleri okurdu.
        var ids = page.Items.Select(o => (int?)o.Id).ToList();
        var counts = await open.Where(w => ids.Contains(w.AssignedToId)).GroupBy(w => w.AssignedToId!.Value)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        return page with { Items = page.Items.Select(o => o with { OpenOrders = counts.GetValueOrDefault(o.Id) }).ToList() };
    }

    public async Task<UserResponse> GetAsync(int id, CancellationToken ct) =>
        await db.Users.Where(u => u.Id == id).Select(ToResponse()).SingleOrDefaultAsync(ct) ?? throw NotFound();

    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        var user = new User
        {
            UserName = request.UserName!.Trim(),
            FullName = request.FullName!.Trim(),
            IsActive = request.IsActive,
            MustChangePassword = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        var roles = RoleNames(request.Roles);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        Ensure(await users.CreateAsync(user, request.Password!));
        Ensure(await users.AddToRolesAsync(user, roles));
        Audit(AuditAction.Created, user, ("fullName", null, user.FullName), ("roles", null, string.Join(", ", roles)));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(user.Id, ct);
    }

    public async Task<UserResponse> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // İki yönetici aynı anda birbirinin rolünü kaldırırsa ortada yönetici kalmazdı; bu işlemler sıraya girer.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext('users'))", ct);

        var user = await users.FindByIdAsync(id.ToString()) ?? throw NotFound();
        var oldRoles = RoleNames((await users.GetRolesAsync(user)).Select(Enum.Parse<Role>));
        var newRoles = RoleNames(request.Roles);
        var rolesChanged = !oldRoles.SequenceEqual(newRoles);

        if (id == current.Id && (rolesChanged || !request.IsActive))
            throw new ConflictException("Kendi rollerinizi değiştiremez ve hesabınızı kapatamazsınız.");

        var admin = nameof(Role.Admin);
        if (user.IsActive && oldRoles.Contains(admin) && (!request.IsActive || !newRoles.Contains(admin)) &&
            (await users.GetUsersInRoleAsync(admin)).Count(u => u.IsActive) <= 1)
            throw new ConflictException("Son sistem yöneticisi kaldırılamaz.");

        Audit(AuditAction.Updated, user, ("fullName", user.FullName, request.FullName!.Trim()),
            ("isActive", user.IsActive, request.IsActive), ("roles", string.Join(", ", oldRoles), string.Join(", ", newRoles)));

        var accessChanged = rolesChanged || user.IsActive != request.IsActive;
        user.FullName = request.FullName.Trim();
        user.IsActive = request.IsActive;
        Ensure(await users.RemoveFromRolesAsync(user, oldRoles.Except(newRoles)));
        Ensure(await users.AddToRolesAsync(user, newRoles.Except(oldRoles)));
        // Damga değişince açık oturumlar geçersiz olur ve yeni yetkilerle yeniden giriş ister.
        Ensure(accessChanged ? await users.UpdateSecurityStampAsync(user) : await users.UpdateAsync(user));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Unutulan şifre yerine geçici şifre verir; kullanıcı ilk girişte değiştirir.</summary>
    public async Task ResetPasswordAsync(int id, ResetPasswordRequest request, CancellationToken ct)
    {
        if (id == current.Id) throw new ConflictException("Kendi şifrenizi Hesabım sayfasından değiştirin.");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var user = await users.FindByIdAsync(id.ToString()) ?? throw NotFound();
        user.PasswordHash = hasher.HashPassword(user, request.Password!);
        user.MustChangePassword = true;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        Audit(AuditAction.PasswordReset, user);
        Ensure(await users.UpdateSecurityStampAsync(user));
        await transaction.CommitAsync(ct);
    }

    /// <returns>Oturumu yenilenecek kullanıcı.</returns>
    public async Task<User> ChangeOwnPasswordAsync(ChangePasswordRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var user = await users.FindByIdAsync(current.Id.ToString()) ?? throw NotFound();
        if (!await users.CheckPasswordAsync(user, request.CurrentPassword!))
            throw new InvalidFieldException(nameof(request.CurrentPassword), "Mevcut şifre yanlış.");
        if (request.NewPassword == request.CurrentPassword)
            throw new InvalidFieldException(nameof(request.NewPassword), "Yeni şifre eskisinden farklı olmalıdır.");

        user.MustChangePassword = false;
        Audit(AuditAction.PasswordChanged, user);
        Ensure(await users.ChangePasswordAsync(user, request.CurrentPassword!, request.NewPassword!));
        await transaction.CommitAsync(ct);
        return user;
    }

    public async Task<PagedResult<AuditEntryResponse>> ListAuditAsync(AuditQuery query, CancellationToken ct)
    {
        var entries = db.AuditEntries.AsNoTracking();
        if (query.Subject is { } subject) entries = entries.Where(a => a.Subject == subject);
        if (query.UserId is { } userId) entries = entries.Where(a => a.UserId == userId);
        if (query.Action is { } action) entries = entries.Where(a => a.Action == action);
        entries = entries.WhereContains(a => a.UserName, query.UserName).WhereContains(a => a.SubjectLabel, query.Label)
            .WhereDay(a => a.At, query.From, query.To, clock);
        var page = await entries.OrderByDescending(a => a.Id).ToPagedResultAsync(query, a => a, ct);
        return new PagedResult<AuditEntryResponse>(
            page.Items.Select(a => new AuditEntryResponse(a.Id, a.At, a.UserId, a.UserName, a.Action, a.Subject, a.SubjectId,
                a.SubjectLabel, a.Changes is null ? null : JsonSerializer.Deserialize<JsonElement>(a.Changes))).ToList(),
            page.Page, page.PageSize, page.TotalCount, page.HasMore);
    }

    private static List<string> RoleNames(IEnumerable<Role> roles) => roles.Distinct().Order().Select(r => r.ToString()).ToList();

    private void Audit(AuditAction action, User user, params (string, object?, object?)[] fields) =>
        audit.Add(action, AuditSubject.User, user.Id, user.UserName!, fields);

    private static void Ensure(IdentityResult result)
    {
        if (result.Succeeded) return;
        var error = result.Errors.First();
        throw error.Code switch
        {
            nameof(IdentityErrorDescriber.DuplicateUserName) => new ConflictException("Bu kullanıcı adı zaten kullanılıyor."),
            nameof(IdentityErrorDescriber.ConcurrencyFailure) => new ConflictException("Hesap az önce değişti. Sayfayı yenileyip tekrar deneyin."),
            _ => new ConflictException(error.Description)
        };
    }

    private static NotFoundException NotFound() => new("Kullanıcı bulunamadı.");
}
