using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using Npgsql;

namespace WorkOrders.Api.Services;

/// <summary>Host boşsa cihaz bağlantısı kapalıdır; uygulamanın geri kalanı aynen çalışır.</summary>
public class MqttSettings
{
    public string? Host { get; set; }
    public int Port { get; set; } = 1883;
    public string? UserName { get; set; }
    public string? Password { get; set; }

    /// <summary>MQTT sunucusu bekleyen mesajları bu adla saklar; aynı sunucuya bağlanan her kurulumda farklı olmalıdır.</summary>
    public string ClientId { get; set; } = "uretim-api";
}

/// <summary>MQTT bağlantısının şu anki hâli; canlı ekran bunu gösterir.</summary>
public class DeviceConnection
{
    public volatile bool IsOpen;
}

/// <summary>
/// Cihaz mesajlarını MQTT sunucusundan alır. Mesaj ancak veritabanına yazıldıktan sonra onaylanır:
/// arada uygulama kapanırsa sunucu mesajı yeniden gönderir, ikinci kez yazılmasını veritabanı engeller.
/// </summary>
public class DeviceReceiver(MqttSettings settings, DeviceConnection connection, DeviceReadingService readings, TimeProvider time, ILogger<DeviceReceiver> log)
    : BackgroundService
{
    public const string Topic = "fabrika/cihaz/+/olcum";
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);
    private DateTimeOffset _nextCleanup;
    private DateTimeOffset _nextWarning;

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        using var client = new MqttClientFactory().CreateMqttClient();
        client.ApplicationMessageReceivedAsync += e => HandleAsync(e, stopping);
        client.DisconnectedAsync += _ => { connection.IsOpen = false; return Task.CompletedTask; };

        var options = new MqttClientOptionsBuilder()
            .WithTcpServer(settings.Host, settings.Port).WithCredentials(settings.UserName, settings.Password)
            .WithClientId(settings.ClientId).WithProtocolVersion(MqttProtocolVersion.V500)
            // Uygulama kapalıyken gelen mesajları sunucu bir gün bekletir.
            .WithCleanStart(false).WithSessionExpiryInterval(86_400).Build();

        while (!stopping.IsCancellationRequested)
        {
            try
            {
                if (!client.IsConnected)
                {
                    await client.ConnectAsync(options, stopping);
                    var result = await client.SubscribeAsync(Topic, MqttQualityOfServiceLevel.AtLeastOnce, stopping);
                    if (result.Items.Any(i => i.ResultCode != MqttClientSubscribeResultCode.GrantedQoS1))
                        throw new InvalidOperationException($"MQTT sunucusu {Topic} konusuna izin vermedi.");
                    connection.IsOpen = true;
                    log.LogInformation("MQTT sunucusuna bağlanıldı.");
                }
                if (time.GetUtcNow() >= _nextCleanup)
                {
                    await readings.DeleteExpiredAsync(stopping);
                    _nextCleanup = time.GetUtcNow().AddHours(1);
                }
            }
            catch (Exception e) when (!stopping.IsCancellationRequested)
            {
                Warn("Cihaz bağlantısı kurulamadı, yeniden denenecek: {Reason}", e.Message);
                if (client.IsConnected && !connection.IsOpen) await client.TryDisconnectAsync();
            }
            catch (OperationCanceledException) { break; }
            await Task.Delay(RetryDelay, stopping).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
        if (client.IsConnected) await client.TryDisconnectAsync();
    }

    // Mesajlar sırayla işlenir: bu metot bitmeden sıradaki gelmez.
    private async Task HandleAsync(MqttApplicationMessageReceivedEventArgs e, CancellationToken stopping)
    {
        e.AutoAcknowledge = false;
        var device = e.ApplicationMessage.Topic.Split('/')[2];
        var payload = System.Buffers.BuffersExtensions.ToArray(e.ApplicationMessage.Payload);
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                var result = await readings.SaveAsync(device, payload, stopping);
                if (result is not (ReadingResult.Saved or ReadingResult.Duplicate))
                    Warn("Cihaz mesajı kabul edilmedi. Cihaz: {Device}, neden: {Reason}", device, result);
                break;
            }
            catch (PostgresException error) when (!error.IsTransient)
            {
                // Tekrarlamak sonucu değiştirmez; atlanmazsa arkasındaki bütün mesajları durdururdu.
                log.LogError(error, "Cihaz mesajı yazılamadı ve atlandı. Cihaz: {Device}", device);
                break;
            }
            catch (Exception error) when (!stopping.IsCancellationRequested)
            {
                // Sunucu onaysız mesajı bağlantı açıkken yeniden göndermez; veritabanı dönene kadar biz deneriz.
                Warn("Veritabanına yazılamadı, yeniden denenecek: {Reason}", error.Message);
                await Task.Delay(RetryDelay, stopping).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
            catch (OperationCanceledException) { return; }
        }
        if (stopping.IsCancellationRequested) return;
        try { await e.AcknowledgeAsync(stopping); }
        // Tam onaylarken bağlantı koptuysa mesaj yeniden gelir ve ikinci kez yazılmaz.
        catch (Exception) { }
    }

    /// <summary>Yüzlerce cihaz aynı anda sorun çıkarsa log dolmasın diye dakikada en çok bir uyarı yazar.</summary>
    private void Warn(string message, params object?[] args)
    {
        var now = time.GetUtcNow();
        if (now < _nextWarning) return;
        _nextWarning = now.AddMinutes(1);
#pragma warning disable CA2254 // şablonlar yukarıda sabittir
        log.LogWarning(message, args);
#pragma warning restore CA2254
    }
}
