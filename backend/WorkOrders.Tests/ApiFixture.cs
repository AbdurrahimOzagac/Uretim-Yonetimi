using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Tests;

/// <summary>
/// Testler için geçici bir PostgreSQL container'ı ve ona bağlı gerçek API'yi başlatır.
/// Test bitince ikisi de silinir; geliştirme veritabanına dokunulmaz.
/// </summary>
public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18").Build();

    /// <summary>Uygulamanın kendi açtığı ilk hesap; bütün rolleri vardır.</summary>
    public HttpClient Admin { get; private set; } = null!;

    private readonly Dictionary<Role, HttpClient> _byRole = [];
    public HttpClient As(Role role) => _byRole[role];

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        Admin = await LoginAsync("admin", Password);
        foreach (var role in Enum.GetValues<Role>())
            _byRole[role] = await CreateUserAsync($"rol-{role}", role);
    }

    public const string Password = "test-sifresi-1";

    public async Task<HttpClient> LoginAsync(string userName, string password)
    {
        var client = CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { userName, password })).EnsureSuccessStatusCode();
        return client;
    }

    /// <summary>Hesap açar, ilk girişte istenen şifre değişikliğini yapar ve girişli istemciyi döner.</summary>
    public async Task<HttpClient> CreateUserAsync(string userName, params Role[] roles)
    {
        (await Admin.PostAsJsonAsync("/api/users", new { userName, fullName = userName, roles, password = "gecici-sifre" }, Json))
            .EnsureSuccessStatusCode();
        var client = await LoginAsync(userName, "gecici-sifre");
        (await client.PutAsJsonAsync("/api/auth/password", new { currentPassword = "gecici-sifre", newPassword = Password }))
            .EnsureSuccessStatusCode();
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .ConfigureLogging(logging => logging.ClearProviders())
        .UseSetting("ConnectionStrings:Default", _database.GetConnectionString() + ";Gss Encryption Mode=Disable")
        .UseSetting("Auth:AdminPassword", Password)
        .UseSetting("Auth:RevalidateSeconds", "0");

    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Testler aynı veritabanını paylaşır; benzersiz kodlar çakışmayı önler.</summary>
    public static string NewCode(string prefix = "T") => $"{prefix}-{Guid.NewGuid():N}"[..20].ToUpperInvariant();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFixture>;

public static class HttpExtensions
{
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(ApiFixture.Json))!;
}
