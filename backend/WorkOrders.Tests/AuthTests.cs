using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Entities;

namespace WorkOrders.Tests;

[Collection("api")]
public class AuthTests(ApiFixture api)
{
    private static string NewUserName() => $"u{Guid.NewGuid():N}"[..12];

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string userName, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { userName, password });

    private async Task<UserResponse> FindUserAsync(string userName) =>
        (await api.Admin.GetFromJsonAsync<PagedResult<UserResponse>>($"/api/users?search={userName}", ApiFixture.Json))!
            .Items.Single(u => u.UserName == userName);

    [Fact]
    public async Task Users_AreFilteredAndSorted()
    {
        var name = NewUserName();
        await api.CreateUserAsync($"{name}-a", Role.Operator);
        await api.CreateUserAsync($"{name}-b", Role.Planner);
        async Task<string> FindAsync(string filter) => string.Concat(
            (await api.Admin.GetFromJsonAsync<PagedResult<UserResponse>>($"/api/users?search={name}&{filter}", ApiFixture.Json))!.Items.Select(u => u.UserName[^1]));
        Assert.Equal("ab", await FindAsync(""));
        Assert.Equal("ba", await FindAsync("sort=FullName&desc=true"));
        Assert.Equal("ab", await FindAsync("sort=CreatedAt&createdFrom=2020-01-01"));
        Assert.Equal("", await FindAsync("createdTo=2020-01-01"));
        Assert.Equal("b", await FindAsync("userName=-B"));
        Assert.Equal("a", await FindAsync($"fullName={name}-a"));

        async Task<int> AuditAsync(string filter) =>
            (await api.Admin.GetFromJsonAsync<PagedResult<AuditEntryResponse>>($"/api/audit?label={name}-a&{filter}", ApiFixture.Json))!.TotalCount;
        Assert.Equal(1, await AuditAsync("action=Created&userName=YÖNETİCİ&from=2020-01-01"));
        Assert.Equal(1, await AuditAsync("action=PasswordChanged"));
        Assert.Equal(0, await AuditAsync("action=Created&userName=yok-boyle"));
        Assert.Equal(0, await AuditAsync("to=2020-01-01"));
    }

    // Beklenen tablo koddan değil plandan yazılmıştır; Permissions.cs yanlışlıkla değişirse test yakalar.
    // Kayıtlar yoktur: izin varsa yanıt 403 dışında bir şeydir, hiçbir şey değişmez.
    [Theory]
    [InlineData("GET", "/api/work-orders", "Operator,ShiftLead,Planner,Maintenance,Management,Admin")]
    [InlineData("GET", "/api/machines", "Operator,ShiftLead,Planner,Maintenance,Management,Admin")]
    [InlineData("GET", "/api/machines/locations", "Operator,ShiftLead,Planner,Maintenance,Management,Admin")]
    [InlineData("GET", "/api/products", "Operator,ShiftLead,Planner,Maintenance,Management,Admin")]
    [InlineData("POST", "/api/work-orders/0/start", "Operator,ShiftLead")]
    [InlineData("POST", "/api/work-orders/0/pause", "Operator,ShiftLead")]
    [InlineData("POST", "/api/work-orders/0/report-fault", "Operator,ShiftLead")]
    [InlineData("POST", "/api/work-orders/0/production-records", "Operator,ShiftLead")]
    [InlineData("POST", "/api/work-orders/0/production-records/0/void", "Operator,ShiftLead")]
    [InlineData("POST", "/api/work-orders/0/short-close", "ShiftLead")]
    [InlineData("PUT", "/api/work-orders/0/assignment", "ShiftLead,Planner")]
    [InlineData("GET", "/api/users/operators", "ShiftLead,Planner")]
    [InlineData("POST", "/api/work-orders", "Planner")]
    [InlineData("PUT", "/api/work-orders/0", "Planner")]
    [InlineData("POST", "/api/work-orders/0/cancel", "Planner")]
    [InlineData("POST", "/api/products", "Planner")]
    [InlineData("PUT", "/api/products/0", "Planner")]
    [InlineData("PUT", "/api/machines/0/status", "ShiftLead,Maintenance")]
    [InlineData("POST", "/api/machines", "Maintenance")]
    [InlineData("PUT", "/api/machines/0", "Maintenance")]
    [InlineData("GET", "/api/machine-types", "Operator,ShiftLead,Planner,Maintenance,Management,Admin")]
    [InlineData("POST", "/api/machine-types", "Maintenance")]
    [InlineData("PUT", "/api/machine-types/0", "Maintenance")]
    [InlineData("DELETE", "/api/machine-types/0", "Maintenance")]
    [InlineData("GET", "/api/product-categories", "Operator,ShiftLead,Planner,Maintenance,Management,Admin")]
    [InlineData("POST", "/api/product-categories", "Planner")]
    [InlineData("PUT", "/api/product-categories/0", "Planner")]
    [InlineData("DELETE", "/api/product-categories/0", "Planner")]
    [InlineData("GET", "/api/live", "ShiftLead,Planner,Maintenance,Management")]
    [InlineData("GET", "/api/live/0", "ShiftLead,Planner,Maintenance,Management")]
    [InlineData("GET", "/api/dashboard", "ShiftLead,Planner,Maintenance,Management")]
    [InlineData("GET", "/api/dashboard/machines", "ShiftLead,Planner,Maintenance,Management")]
    [InlineData("GET", "/api/reports", "ShiftLead,Planner,Maintenance,Management")]
    [InlineData("GET", "/api/reports/shifts", "ShiftLead,Planner,Maintenance,Management")]
    [InlineData("GET", "/api/reports/operators", "ShiftLead,Management")]
    [InlineData("GET", "/api/audit", "Management,Admin")]
    [InlineData("GET", "/api/users", "Admin")]
    [InlineData("POST", "/api/users", "Admin")]
    [InlineData("PUT", "/api/users/0", "Admin")]
    [InlineData("PUT", "/api/users/0/password", "Admin")]
    public async Task Endpoint_IsOpenOnlyToExpectedRoles(string method, string url, string roles)
    {
        var allowed = roles.Split(',').Select(Enum.Parse<Role>).ToHashSet();
        foreach (var role in Enum.GetValues<Role>())
        {
            var request = new HttpRequestMessage(new HttpMethod(method), url);
            if (method != "GET") request.Content = JsonContent.Create(new { });
            var status = (await api.As(role).SendAsync(request)).StatusCode;
            Assert.True(allowed.Contains(role) == (status != HttpStatusCode.Forbidden), $"{role} {method} {url}: {status}");
            Assert.NotEqual(HttpStatusCode.Unauthorized, status);
        }

        var anonymous = new HttpRequestMessage(new HttpMethod(method), url);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().SendAsync(anonymous)).StatusCode);
    }

    [Fact]
    public void EveryEndpoint_RequiresPermissionUnlessListed()
    {
        string[] open = ["api/auth/login", "/api/health/live", "/api/health/ready"];
        string[] signedInOnly = ["api/auth/logout", "api/auth/me", "api/auth/password", "api/auth/activity", "/api/openapi/{documentName}.json"];

        var endpoints = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        Assert.True(endpoints.Count > 30);
        foreach (var endpoint in endpoints)
        {
            var route = endpoint.RoutePattern.RawText!;
            Assert.Equal(open.Contains(route), endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null);
            var isProtected = endpoint.Metadata.GetMetadata<RequirePermissionAttribute>() is not null;
            Assert.True(isProtected || open.Contains(route) || signedInOnly.Contains(route), $"Korumasız adres: {route}");
        }
    }

    [Fact]
    public async Task FirstAdmin_HasEveryRoleAndPermission()
    {
        var me = await api.Admin.GetFromJsonAsync<MeResponse>("/api/auth/me", ApiFixture.Json);
        Assert.Equal(Enum.GetNames<Role>(), me!.Roles);
        Assert.Equal(Enum.GetValues<Permission>(), me.Permissions);
        Assert.False(me.MustChangePassword);
    }

    [Fact]
    public async Task Login_FailuresLookTheSameAndLockTheAccount()
    {
        var userName = NewUserName();
        await api.CreateUserAsync(userName, Role.Operator);
        var client = api.CreateClient();

        var unknown = await LoginAsync(client, NewUserName(), "yanlis-sifre");
        var wrong = await LoginAsync(client, userName, "yanlis-sifre");
        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (unknown.StatusCode, wrong.StatusCode));
        Assert.Equal((await unknown.ReadAsync<ProblemDetails>()).Detail, (await wrong.ReadAsync<ProblemDetails>()).Detail);

        for (var i = 0; i < 4; i++) await LoginAsync(client, userName, "yanlis-sifre");
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, userName, ApiFixture.Password)).StatusCode);

        // Yöneticinin verdiği yeni şifre kilidi de açar.
        var user = await FindUserAsync(userName);
        await api.Admin.PutAsJsonAsync($"/api/users/{user.Id}/password", new { password = "yeni-gecici-1" });
        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(client, userName, "yeni-gecici-1")).StatusCode);
    }

    [Fact]
    public async Task Login_SetsHardenedCookie()
    {
        var response = await LoginAsync(api.CreateClient(), "admin", ApiFixture.Password);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
    }

    [Fact]
    public async Task NewUser_CanDoNothingUntilPasswordIsChanged()
    {
        var userName = NewUserName();
        await api.Admin.PostAsJsonAsync("/api/users", new { userName, fullName = "Yeni Usta", roles = new[] { "Operator" }, password = "gecici-sifre" });
        var client = await api.LoginAsync(userName, "gecici-sifre");

        var me = await client.GetFromJsonAsync<MeResponse>("/api/auth/me", ApiFixture.Json);
        Assert.True(me!.MustChangePassword);
        Assert.Empty(me.Permissions);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/work-orders")).StatusCode);

        Task<HttpResponseMessage> ChangeAsync(string currentPassword, string newPassword) =>
            client.PutAsJsonAsync("/api/auth/password", new { currentPassword, newPassword });
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync("yanlis-sifre", "yepyeni-sifre")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync("gecici-sifre", "kisa")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync("gecici-sifre", "gecici-sifre")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync("gecici-sifre", "yepyeni-sifre")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/work-orders")).StatusCode);
    }

    [Fact]
    public async Task RoleChangeOrClosing_EndsOpenSessions()
    {
        var userName = NewUserName();
        var client = await api.CreateUserAsync(userName, Role.Operator);
        var user = await FindUserAsync(userName);
        Task<HttpResponseMessage> UpdateAsync(bool isActive, params string[] roles) =>
            api.Admin.PutAsJsonAsync($"/api/users/{user.Id}", new { fullName = "Usta", isActive, roles });

        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(true, "Planner")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/work-orders")).StatusCode);

        client = await api.LoginAsync(userName, ApiFixture.Password);
        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(false, "Planner")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/work-orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, userName, ApiFixture.Password)).StatusCode);

        // Rolsüz kullanıcı girer ama hiçbir şey göremez.
        await UpdateAsync(true);
        client = await api.LoginAsync(userName, ApiFixture.Password);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/work-orders")).StatusCode);
    }

    [Fact]
    public async Task Admins_CannotChangeOwnRolesOrRemoveTheLastAdmin()
    {
        var own = await FindUserAsync("admin");
        foreach (var body in new object[] { new { fullName = "Yönetici", roles = new[] { "Admin" } }, new { fullName = "Yönetici", roles = Enum.GetNames<Role>(), isActive = false } })
            Assert.Equal(HttpStatusCode.Conflict, (await api.Admin.PutAsJsonAsync($"/api/users/{own.Id}", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await api.Admin.PutAsJsonAsync($"/api/users/{own.Id}/password", new { password = "baska-sifre" })).StatusCode);

        // İki yönetici aynı anda birbirini kaldırmaya çalışır; en az biri kalmalıdır.
        var (nameA, nameB) = (NewUserName(), NewUserName());
        var (a, b) = (await api.CreateUserAsync(nameA, Role.Admin), await api.CreateUserAsync(nameB, Role.Admin));
        var (idA, idB) = ((await FindUserAsync(nameA)).Id, (await FindUserAsync(nameB)).Id);
        var others = await api.WithDbAsync(db => db.Users.Where(u => u.Id != idA && u.Id != idB && u.IsActive).Select(u => u.Id).ToListAsync());
        await api.WithDbAsync(db => db.Users.Where(u => others.Contains(u.Id)).ExecuteUpdateAsync(u => u.SetProperty(x => x.IsActive, false)));
        try
        {
            var responses = await Task.WhenAll(
                a.PutAsJsonAsync($"/api/users/{idB}", new { fullName = "B", roles = Array.Empty<string>() }),
                b.PutAsJsonAsync($"/api/users/{idA}", new { fullName = "A", roles = Array.Empty<string>() }));
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Equal(1, await api.WithDbAsync(db => db.UserRoles.CountAsync(ur => (ur.UserId == idA || ur.UserId == idB) &&
                db.Roles.Any(r => r.Id == ur.RoleId && r.Name == "Admin"))));
        }
        finally
        {
            await api.WithDbAsync(db => db.Users.Where(u => others.Contains(u.Id)).ExecuteUpdateAsync(u => u.SetProperty(x => x.IsActive, true)));
        }
    }

    [Fact]
    public async Task CreateUser_ValidatesInput()
    {
        var userName = NewUserName();
        object Body(string name, string password = "gecici-sifre", string role = "Operator") =>
            new { userName = name, fullName = "Usta", roles = new[] { role }, password };
        foreach (var body in new[] { Body(""), Body("ayşe yılmaz"), Body(userName, "kisa"), Body(userName, role: "Patron") })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.Admin.PostAsJsonAsync("/api/users", body)).StatusCode);

        // Büyük/küçük harf farkı yeni hesap sayılmaz; aynı anda gelen iki istekten biri kabul edilir.
        var responses = await Task.WhenAll(
            api.Admin.PostAsJsonAsync("/api/users", Body(userName)), api.Admin.PostAsJsonAsync("/api/users", Body(userName.ToUpperInvariant())));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Audit_RecordsWhoChangedWhatWithoutSecrets()
    {
        var userName = NewUserName();
        await api.CreateUserAsync(userName, Role.Operator);
        var user = await FindUserAsync(userName);
        await api.Admin.PutAsJsonAsync($"/api/users/{user.Id}", new { fullName = userName, roles = new[] { "Planner" } });

        var entries = await api.As(Role.Management).GetFromJsonAsync<PagedResult<AuditEntryResponse>>("/api/audit?subject=User&pageSize=100", ApiFixture.Json);
        var mine = entries!.Items.Where(e => e.SubjectId == user.Id).ToList();
        Assert.Equal([AuditAction.Updated, AuditAction.PasswordChanged, AuditAction.Created], mine.Select(e => e.Action));
        Assert.Equal("Yönetici", mine[0].UserName);
        var roles = mine[0].Changes!.Value.GetProperty("roles");
        Assert.Equal(("Operator", "Planner"), (roles.GetProperty("old").GetString(), roles.GetProperty("new").GetString()));

        var all = await api.WithDbAsync(db => db.AuditEntries.Where(a => a.Changes != null).Select(a => a.Changes!).ToListAsync());
        Assert.DoesNotContain(all, c => c.Contains("gecici-sifre") || c.Contains("assword"));
    }
}
