using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Data;

var builder = WebApplication.CreateBuilder(args);

// Bağlantı bilgisi koda yazılmaz; Docker Compose ortam değişkeni olarak verir.
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default ayarı bulunamadı.");

// Pool, her istekte sıfırdan DbContext oluşturmak yerine hazır olanları yeniden kullanır.
// UseSnakeCaseNamingConvention: C#'taki TargetQuantity, veritabanında target_quantity olur.
builder.Services.AddDbContextPool<AppDbContext>(options => options
    .UseNpgsql(connectionString)
    .UseSnakeCaseNamingConvention());

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Tüm hatalar aynı standart JSON biçiminde (RFC 9457 ProblemDetails) döner.
builder.Services.AddProblemDetails();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

var app = builder.Build();

// Eksik migration varsa açılışta uygular; tablolar böylece otomatik oluşur.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi("/api/openapi/{documentName}.json");
app.MapControllers();

// live: uygulama ayakta mı?   ready: veritabanına da ulaşabiliyor mu?
app.MapHealthChecks("/api/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/api/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

app.Run();
