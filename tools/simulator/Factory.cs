using System.Collections.Concurrent;
using System.Net.Http.Json;

public record FactorySettings(string ApiUrl, string UserName, string Password);

/// <summary>
/// Sanal fabrika. Hangi makinenin hangi işi yaptığını uygulamadan öğrenir; gerçekte makineyi operatör ayarlar.
/// Ölçümler buradan geçmez, onları her cihaz MQTT ile kendisi gönderir.
/// </summary>
public class Factory(FactorySettings settings, MqttSettings mqtt, ILogger<Factory> log) : BackgroundService
{
    private record LiveMachine(int Id, string Code, string Name, string DeviceId, string Status, long? WorkOrderId, long? Counter);
    private record Live(List<LiveMachine> Machines);
    private record Order(int MachineId, double UnitProductionSeconds);
    private record Page(List<Order> Items, int TotalCount);

    private const int MeasureEverySeconds = 10;
    public ConcurrentDictionary<string, VirtualDevice> Devices { get; } = new();

    protected override Task ExecuteAsync(CancellationToken stopping) => Task.WhenAll(FollowOrdersAsync(stopping), RunMachinesAsync(stopping));

    private async Task RunMachinesAsync(CancellationToken stopping)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        var last = DateTimeOffset.UtcNow;
        for (var second = 0; await timer.WaitForNextTickAsync(stopping).AsTask().ContinueWith(t => t.IsCompletedSuccessfully && t.Result); second++)
        {
            var now = DateTimeOffset.UtcNow;
            // Bilgisayar uykudan uyandıysa makineler o süre boyunca üretmiş sayılmaz.
            var elapsed = Math.Clamp((now - last).TotalSeconds, 0, 5);
            last = now;
            foreach (var device in Devices.Values)
            {
                // Her makinenin kendi sırası vardır; 500 mesaj aynı anda değil, 10 saniyeye yayılarak gider.
                var turn = (uint)device.Machine.DeviceId.GetHashCode() % MeasureEverySeconds == second % MeasureEverySeconds;
                bool changed;
                lock (device) changed = device.Machine.Advance(elapsed);
                if (changed || turn) device.Measure(now);
            }
        }
    }

    private async Task FollowOrdersAsync(CancellationToken stopping)
    {
        using var http = new HttpClient { BaseAddress = new Uri(settings.ApiUrl) };
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                var response = await http.GetAsync("/api/live", stopping);
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    (await http.PostAsJsonAsync("/api/auth/login", new { userName = settings.UserName, password = settings.Password }, stopping)).EnsureSuccessStatusCode();
                    response = await http.GetAsync("/api/live", stopping);
                }
                var machines = (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<Live>(stopping))!.Machines;

                var orders = new Dictionary<int, double>();
                for (var page = 1; ; page++)
                {
                    var result = (await http.GetFromJsonAsync<Page>($"/api/work-orders?status=InProgress&pageSize=100&page={page}", stopping))!;
                    foreach (var order in result.Items) orders[order.MachineId] = order.UnitProductionSeconds;
                    if (result.Items.Count == 0 || page * 100 >= result.TotalCount) break;
                }

                foreach (var m in machines)
                {
                    var device = Devices.GetOrAdd(m.DeviceId, id =>
                    {
                        // Gerçek sayaç gibi: simülatör yeniden başlasa da sıfırlanmaz, kaldığı yerden sürer.
                        var added = new VirtualDevice(new Machine(id, m.Code, m.Name, m.Counter ?? Random.Shared.Next(1000, 60_000)), mqtt);
                        _ = added.RunAsync(stopping);
                        return added;
                    });
                    device.Machine.UnitSeconds = m.Status == "Active" && orders.TryGetValue(m.Id, out var seconds) ? seconds : null;
                }
            }
            catch (Exception e) when (!stopping.IsCancellationRequested)
            {
                log.LogWarning("Uygulamadan makine listesi alınamadı, yeniden denenecek: {Reason}", e.Message);
            }
            catch (OperationCanceledException) { }
            await Task.Delay(TimeSpan.FromSeconds(15), stopping).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }
}
