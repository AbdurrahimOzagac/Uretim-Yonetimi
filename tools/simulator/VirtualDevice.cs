using System.Text.Json;
using System.Threading.Channels;
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;

public record MqttSettings(string Host, int Port, string UserName, string Password);

/// <summary>
/// Makineye takılı IoT cihazı. Gerçek bir ağ geçidi gibi, bağlantı yokken ölçümleri biriktirir ve bağlanınca
/// sırayla gönderir. Teslim edildiğinden emin olamadığı mesajı yeniden gönderir; alıcı onu ikinci kez saymaz.
/// </summary>
public class VirtualDevice(Machine machine, MqttSettings settings)
{
    // 24 saatlik ölçüm sığar; dolarsa en eskiler atılır, adet sayaçta kaldığı için kaybolmaz.
    private readonly Channel<string> _outbox = Channel.CreateBounded<string>(
        new BoundedChannelOptions(9000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public Machine Machine => machine;
    public volatile bool CableCut;
    public volatile bool Connected;
    public int Waiting => _outbox.Reader.Count;
    public long Sent;

    public void Measure(DateTimeOffset now) => _outbox.Writer.TryWrite(JsonSerializer.Serialize(new
    {
        surum = 1,
        zaman = now,
        durum = machine.State,
        sayac = machine.Counter,
        arizaKodu = machine.FaultCode,
        sicaklik = machine.Temperature,
        akim = machine.Current
    }));

    public async Task RunAsync(CancellationToken stopping)
    {
        using var client = new MqttClientFactory().CreateMqttClient();
        client.DisconnectedAsync += _ => { Connected = false; return Task.CompletedTask; };
        var options = new MqttClientOptionsBuilder()
            .WithTcpServer(settings.Host, settings.Port).WithCredentials(settings.UserName, settings.Password)
            .WithClientId(machine.DeviceId).WithProtocolVersion(MqttProtocolVersion.V500).Build();
        string? pending = null;

        while (!stopping.IsCancellationRequested)
        {
            try
            {
                if (CableCut)
                {
                    if (client.IsConnected) await client.DisconnectAsync(cancellationToken: stopping);
                    await Task.Delay(500, stopping);
                    continue;
                }
                if (!client.IsConnected)
                {
                    await client.ConnectAsync(options, stopping);
                    Connected = true;
                }
                if (pending is null && !_outbox.Reader.TryRead(out pending))
                {
                    await Task.Delay(200, stopping);
                    continue;
                }
                var result = await client.PublishAsync(new MqttApplicationMessageBuilder()
                    .WithTopic($"fabrika/cihaz/{machine.DeviceId}/olcum").WithPayload(pending)
                    .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce).Build(), stopping);
                if (!result.IsSuccess && result.ReasonCode != MqttClientPublishReasonCode.NoMatchingSubscribers)
                    throw new InvalidOperationException($"Mesaj kabul edilmedi: {result.ReasonCode}");
                pending = null;
                Interlocked.Increment(ref Sent);
            }
            catch (Exception) when (!stopping.IsCancellationRequested)
            {
                // Bütün cihazlar aynı anda yeniden bağlanmaya çalışmasın diye bekleme süreleri farklıdır.
                await Task.Delay(Random.Shared.Next(2000, 6000), stopping).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
            catch (OperationCanceledException) { }
        }
    }
}
