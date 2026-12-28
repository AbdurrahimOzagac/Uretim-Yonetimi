// Sanal IoT cihazları ve kumanda sayfası. Ana uygulamanın parçası değildir; gerçek fabrikada yerini gerçek cihazlar alır.
var builder = WebApplication.CreateBuilder(args);
string Setting(string key) => builder.Configuration[key] ?? throw new InvalidOperationException($"{key} ayarı bulunamadı.");

builder.Services.AddSingleton(new MqttSettings(Setting("Mqtt:Host"), 1883, Setting("Mqtt:UserName"), Setting("Mqtt:Password")));
builder.Services.AddSingleton(new FactorySettings(Setting("Api:Url"), Setting("Api:UserName"), Setting("Api:Password")));
builder.Services.AddSingleton<Factory>();
builder.Services.AddHostedService(services => services.GetRequiredService<Factory>());
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/devices", (Factory factory) => factory.Devices.Values.OrderBy(d => d.Machine.Code).Select(d => new
{
    d.Machine.DeviceId, d.Machine.Code, d.Machine.Name, d.Machine.State, d.Machine.FaultCode, d.Machine.Counter,
    d.Machine.Temperature, d.CableCut, d.Connected, d.Waiting, Sent = Interlocked.Read(ref d.Sent)
}));

app.MapPost("/devices/{id}/{action}", (string id, string action, Factory factory) =>
{
    if (!factory.Devices.TryGetValue(id, out var device)) return Results.NotFound();
    lock (device)
        switch (action)
        {
            case "break": device.Machine.Break(); break;
            case "repair": device.Machine.Repair(); break;
            case "disconnect": device.CableCut = true; break;
            case "connect": device.CableCut = false; break;
            default: return Results.NotFound();
        }
    // Durum değişikliği sıradaki 10 saniyeyi beklemez.
    if (action == "break") device.Measure(DateTimeOffset.UtcNow);
    return Results.NoContent();
});

app.Run();
