using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Data;
using WorkOrders.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Bağlantı bilgisi koda yazılmaz; Docker Compose ortam değişkeni olarak verir.
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default ayarı bulunamadı.");

// Pool, her istekte sıfırdan DbContext oluşturmak yerine hazır olanları yeniden kullanır.
// UseSnakeCaseNamingConvention: C#'taki TargetQuantity, veritabanında target_quantity olur.
builder.Services.AddPooledDbContextFactory<AppDbContext>(options => options
    .UseNpgsql(connectionString)
    .UseSnakeCaseNamingConvention());
builder.Services.AddScoped(services => services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<FactoryClock>();
builder.Services.AddAppAuthentication(builder.Configuration);
builder.Services.AddScoped<AuditLog>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<MachineService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<MachineTypeService>();
builder.Services.AddScoped<ProductCategoryService>();
builder.Services.AddScoped<WorkOrderService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<LiveService>();

// Makinelerdeki IoT cihazları. MQTT sunucusu tanımlanmadıysa dinleyici hiç başlamaz.
builder.Services.AddSingleton<DeviceConnection>();
builder.Services.AddSingleton<DeviceReadingService>();
if (builder.Configuration.GetSection("Mqtt").Get<MqttSettings>() is { Host.Length: > 0 } mqtt)
{
    builder.Services.AddSingleton(mqtt);
    builder.Services.AddHostedService<DeviceReceiver>();
}

builder.Services.AddControllers().AddJsonOptions(options =>
{
    // Durumlar JSON içinde sayı değil metin olur: "Active", "Maintenance".
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    // Bozuk JSON hatasında C# tip adlarını dışarı sızdırma.
    options.AllowInputFormatterExceptionMessages = false;
});
builder.Services.AddOpenApi();

// Tüm hatalar aynı standart JSON biçiminde (RFC 9457 ProblemDetails) döner.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    var problem = context.ProblemDetails;
    if (problem.Detail is not null) return;
    problem.Detail = problem.Status switch
    {
        StatusCodes.Status401Unauthorized => "Devam etmek için giriş yapın.",
        StatusCodes.Status403Forbidden => "Bu işlem için yetkiniz yok.",
        _ => null
    };
});
builder.Services.AddExceptionHandler<AppExceptionHandler>();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

var app = builder.Build();

// Eksik migration varsa açılışta uygular; tablolar böylece otomatik oluşur.
await using (var scope = app.Services.CreateAsyncScope())
{
    var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;
    // Dolu tabloya sütun veya index eklemek, normal sorguların 30 saniyelik sınırını aşabilir.
    database.SetCommandTimeout(TimeSpan.FromMinutes(30));
    await database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().SyncShiftsAsync(scope.ServiceProvider.GetRequiredService<FactoryClock>());
    await scope.ServiceProvider.GetRequiredService<UserService>().EnsureFirstAdminAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi("/api/openapi/{documentName}.json");
app.MapControllers();

// live: uygulama ayakta mı?   ready: veritabanına da ulaşabiliyor mu?
app.MapHealthChecks("/api/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/api/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();

app.Run();
