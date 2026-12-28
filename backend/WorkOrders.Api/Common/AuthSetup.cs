using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Common;

/// <summary>Giriş ve yetki ayarları. Oturum, JavaScript'in okuyamadığı bir çerezde durur.</summary>
public static class AuthSetup
{
    public static IServiceCollection AddAppAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<CurrentUser>();
        services.AddDataProtection().SetApplicationName("work-orders").PersistKeysToDbContext<AppDbContext>();

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.AddIdentityCore<User>(options =>
            {
                // Uzunluk, zorunlu sembol kurallarından daha etkilidir ve akılda kalır şifreye izin verir.
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<IdentityRole<int>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddClaimsPrincipalFactory<AppClaimsFactory>();

        // Rol değişince veya hesap kapanınca açık oturumlara en geç bu sürede yansır.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval =
            TimeSpan.FromSeconds(configuration.GetValue("Auth:RevalidateSeconds", 60)));

        services.ConfigureApplicationCookie(options =>
        {
            // Çerezler port ayırmaz; aynı bilgisayardaki ikinci kurulum başka bir ad kullanmalıdır.
            options.Cookie.Name = configuration["Auth:CookieName"] ?? "work-orders";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            // HTTPS'i önündeki bir proxy sağlıyorsa Auth:SecureCookie=true verilmelidir.
            options.Cookie.SecurePolicy = configuration.GetValue("Auth:SecureCookie", false)
                ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            options.ExpireTimeSpan = TimeSpan.FromHours(12);
            options.SlidingExpiration = true;
            // API, giriş sayfasına yönlendirmez; doğru durum kodunu döner.
            options.Events.OnRedirectToLogin = context => SetStatus(context.Response, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => SetStatus(context.Response, StatusCodes.Status403Forbidden);
        });

        var authorization = services.AddAuthorizationBuilder()
            // Yetkisi belirtilmeyen adres açık kalmaz: en azından giriş ister.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        foreach (var permission in Enum.GetValues<Permission>())
            authorization.AddPolicy(permission.ToString(), policy => policy
                .RequireAuthenticatedUser().RequireAssertion(context => Permissions.Has(context.User, permission)));
        return services;
    }

    private static Task SetStatus(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }
}

/// <summary>Oturuma ad soyadı ve şifre değiştirme zorunluluğunu da yazar.</summary>
public class AppClaimsFactory(UserManager<User> users, RoleManager<IdentityRole<int>> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<User, IdentityRole<int>>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(User user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(CurrentUser.FullNameClaim, user.FullName));
        if (user.MustChangePassword) identity.AddClaim(new Claim(Permissions.MustChangePasswordClaim, "true"));
        return identity;
    }
}
