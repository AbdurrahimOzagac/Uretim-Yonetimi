using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MQTTnet;
using MQTTnet.Protocol;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Entities;
using WorkOrders.Api.Services;

namespace WorkOrders.Tests;

/// <summary>Cihaz mesajları tekrar, eksik veya karışık sırada gelse de sonuç aynı kalmalıdır.</summary>
[Collection("api")]
public class DeviceTests(ApiFixture api)
{
    private readonly DateTimeOffset _start = DateTimeOffset.UtcNow.AddMinutes(-30);

    private async Task<(int Id, string Device)> CreateMachineAsync()
    {
        var device = ApiFixture.NewCode("D");
        var response = await api.Admin.PostAsJsonAsync("/api/machines", new { code = ApiFixture.NewCode(), name = "Makine", deviceId = device });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return ((await response.ReadAsync<MachineResponse>()).Id, device);
    }

    private string Message(int second, long counter, string state = "calisiyor", string? fault = null, string temperature = "60.5", int version = 1) =>
        MessageAt(_start.AddSeconds(second), counter, state, fault, temperature, version);

    private static string MessageAt(DateTimeOffset at, long counter, string state = "calisiyor", string? fault = null, string temperature = "60.5", int version = 1) =>
        $$"""{"surum":{{version}},"zaman":"{{at.ToString("O", CultureInfo.InvariantCulture)}}","durum":"{{state}}","sayac":{{counter}},"arizaKodu":{{(fault is null ? "null" : $"\"{fault}\"")}},"sicaklik":{{temperature}},"akim":12.5}""";

    private Task<ReadingResult> SendAsync(string device, string message) =>
        api.Services.GetRequiredService<DeviceReadingService>().SaveAsync(device, Encoding.UTF8.GetBytes(message), CancellationToken.None);

    private async Task<LiveDetailResponse> GetAsync(int id) =>
        (await api.Admin.GetFromJsonAsync<LiveDetailResponse>($"/api/live/{id}", ApiFixture.Json))!;

    private Task<int> CountAsync(int id) => api.WithDbAsync(db => db.DeviceReadings.CountAsync(r => r.MachineId == id));

    [Fact]
    public async Task RepeatedShuffledAndConcurrentMessages_GiveTheSameResult()
    {
        string[] messages = [.. Enumerable.Range(0, 60).Select(i => Message(i * 10, 1000 + i * 3, i < 40 ? "calisiyor" : "bosta"))];
        var (inOrder, first) = await CreateMachineAsync();
        foreach (var message in messages) Assert.Equal(ReadingResult.Saved, await SendAsync(first, message));

        var (shuffled, second) = await CreateMachineAsync();
        var mixed = messages.Concat(messages).Concat(messages).ToArray();
        new Random(7).Shuffle(mixed);
        await Parallel.ForEachAsync(mixed, new ParallelOptions { MaxDegreeOfParallelism = 12 }, async (m, _) => await SendAsync(second, m));

        foreach (var id in new[] { inOrder, shuffled })
        {
            var live = await GetAsync(id);
            Assert.Equal(60, await CountAsync(id));
            Assert.Equal(177, live.Counted);
            Assert.Equal((DeviceState.Idle, 1177L), (live.Machine.State, live.Machine.Counter));
            Assert.Equal(_start.AddSeconds(590), live.Machine.At!.Value, TimeSpan.FromMilliseconds(1));
        }
        Assert.Equal(_start.AddSeconds(400), (await GetAsync(inOrder)).Machine.StateSince!.Value, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task LostMessages_DoNotLoseParts_AndLateOnesDoNotChangeTheLiveState()
    {
        var (id, device) = await CreateMachineAsync();
        await SendAsync(device, Message(0, 100));
        await SendAsync(device, Message(300, 130, "ariza", "SIKISMA"));
        Assert.Equal(30, (await GetAsync(id)).Counted);

        Assert.Equal(ReadingResult.Saved, await SendAsync(device, Message(100, 110)));
        var live = await GetAsync(id);
        Assert.Equal(30, live.Counted);
        Assert.Equal((DeviceState.Fault, "SIKISMA", 130L), (live.Machine.State, live.Machine.FaultCode, live.Machine.Counter));
    }

    [Fact]
    public async Task CounterReset_CountsFromZeroAndNeverGoesNegative()
    {
        var (id, device) = await CreateMachineAsync();
        long[] counters = [5000, 5010, 4, 9];
        for (var i = 0; i < counters.Length; i++) await SendAsync(device, Message(i * 10, counters[i]));
        Assert.Equal(10 + 4 + 5, (await GetAsync(id)).Counted);
    }

    [Fact]
    public async Task ReplacedDevice_StartsFreshWithoutInventingParts()
    {
        var (id, device) = await CreateMachineAsync();
        await SendAsync(device, Message(0, 10));
        await SendAsync(device, Message(10, 15));

        var replacement = ApiFixture.NewCode("D");
        var machine = (await api.Admin.GetFromJsonAsync<MachineResponse>($"/api/machines/{id}", ApiFixture.Json))!;
        (await api.Admin.PutAsJsonAsync($"/api/machines/{id}", new { machine.Code, machine.Name, deviceId = replacement.ToLowerInvariant() })).EnsureSuccessStatusCode();
        Assert.Null((await GetAsync(id)).Machine.State);

        await SendAsync(replacement, Message(20, 90_000));
        await SendAsync(replacement, Message(30, 90_002));
        Assert.Equal(5 + 2, (await GetAsync(id)).Counted);
        Assert.Equal(ReadingResult.UnknownDevice, await SendAsync(device, Message(40, 20)));
    }

    [Fact]
    public async Task WrongClock_IsRejectedShownAndHealsItself()
    {
        var (id, device) = await CreateMachineAsync();
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(ReadingResult.WrongClock, await SendAsync(device, MessageAt(now.AddYears(-20), 5)));
        var live = (await GetAsync(id)).Machine;
        Assert.True(live is { ClockError: true, Connected: true, State: null });

        await SendAsync(device, MessageAt(now.AddMinutes(-2), 10));
        Assert.False((await GetAsync(id)).Machine.ClockError);
        Assert.Equal(ReadingResult.WrongClock, await SendAsync(device, MessageAt(now.AddHours(1), 20)));
        await SendAsync(device, MessageAt(now, 25));
        var healed = await GetAsync(id);
        Assert.Equal((false, 15L, 2), (healed.Machine.ClockError, healed.Counted, await CountAsync(id)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{\"surum\":1}")]
    [InlineData("bozuk")]
    public async Task Garbage_IsRejected(string payload)
    {
        var (_, device) = await CreateMachineAsync();
        Assert.Equal(ReadingResult.Invalid, await SendAsync(device, payload));
    }

    [Fact]
    public async Task InvalidValues_AreRejected()
    {
        var (id, device) = await CreateMachineAsync();
        string[] bad =
        [
            Message(0, -1), Message(0, 1, "ucuyor"), Message(0, 1, version: 2), Message(0, 1, temperature: "1e999"), Message(0, 1, temperature: "null"),
            Message(0, 1, "ariza", "\\u0000"), Message(0, 1, "ariza", new string('A', 21))
        ];
        foreach (var message in bad) Assert.Equal(ReadingResult.Invalid, await SendAsync(device, message));
        Assert.Equal(0, await CountAsync(id));
        Assert.Equal(ReadingResult.UnknownDevice, await SendAsync("YOK-1", Message(0, 1)));
    }

    [Fact]
    public async Task DeviceId_IsUniqueAndOptional()
    {
        var (id, device) = await CreateMachineAsync();
        var duplicate = await api.Admin.PostAsJsonAsync("/api/machines", new { code = ApiFixture.NewCode(), name = "M", deviceId = device.ToLowerInvariant() });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains("cihaz", (await duplicate.ReadAsync<ProblemDetails>()).Detail);

        for (var i = 0; i < 2; i++)
        {
            var response = await api.Admin.PostAsJsonAsync("/api/machines", new { code = ApiFixture.NewCode(), name = "M", deviceId = "" });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var plain = await response.ReadAsync<MachineResponse>();
            Assert.Null(plain.DeviceId);
            Assert.Equal(HttpStatusCode.NotFound, (await api.Admin.GetAsync($"/api/live/{plain.Id}")).StatusCode);
        }
        var all = (await api.Admin.GetFromJsonAsync<LiveResponse>("/api/live", ApiFixture.Json))!;
        Assert.False(all.Receiving); // testlerde MQTT tanımlı değildir
        Assert.False(all.Machines.Single(m => m.Id == id).Connected);
    }

    [Fact]
    public async Task ExpiredReadings_AreDeletedAndOthersStay()
    {
        var (id, device) = await CreateMachineAsync();
        await SendAsync(device, Message(0, 1));
        await api.WithDbAsync(db => db.Database.ExecuteSqlAsync($"""
            INSERT INTO device_readings (machine_id, at, device_id, state, counter, temperature, current)
            SELECT {id}, now() - interval '8 days' - i * interval '1 second', {device}, 1, i, 1, 1 FROM generate_series(1, 60000) i
            """));
        await api.Services.GetRequiredService<DeviceReadingService>().DeleteExpiredAsync(CancellationToken.None);
        Assert.Equal(1, await CountAsync(id));
    }

    [Fact]
    public async Task Receiver_GetsMessagesSentWhileItWasDown_AndCountsDuplicatesOnce()
    {
        await using var broker = new ContainerBuilder("eclipse-mosquitto:2.1.4-alpine")
            .WithPortBinding(1883, true)
            .WithResourceMapping(Encoding.UTF8.GetBytes("listener 1883\nallow_anonymous true\nmax_queued_messages 200000\n"), "/mosquitto/config/mosquitto.conf")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(1883)).Build();
        await broker.StartAsync();
        WebApplicationFactory<Program> StartApp() => api.WithWebHostBuilder(b => b
            .UseSetting("Mqtt:Host", broker.Hostname).UseSetting("Mqtt:Port", broker.GetMappedPublicPort(1883).ToString()));

        var (id, device) = await CreateMachineAsync();
        using var sender = new MqttClientFactory().CreateMqttClient();
        await sender.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer(broker.Hostname, broker.GetMappedPublicPort(1883)).Build());
        Task Publish(string message) => sender.PublishAsync(new MqttApplicationMessageBuilder().WithTopic($"fabrika/cihaz/{device}/olcum")
            .WithPayload(message).WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce).Build());

        await using (var app = StartApp())
        {
            await WaitAsync(() => Task.FromResult(app.Services.GetRequiredService<DeviceConnection>().IsOpen));
            await Publish(Message(0, 100));
            await Publish("bozuk"); // arkasındakileri durdurmamalı
            await Publish(Message(1, 101));
            await WaitAsync(async () => await CountAsync(id) == 2);
        }
        // Uygulama kapalı: 1500 mesaj, her biri iki kez. Mosquitto'nun varsayılan sınırı 1000'dir.
        for (var i = 2; i < 1502; i++) for (var twice = 0; twice < 2; twice++) await Publish(Message(i, 100 + i));
        await using (var app = StartApp())
        {
            _ = app.Services; // uygulama ilk erişimde başlar
            await WaitAsync(async () => await CountAsync(id) == 1502);
            await Task.Delay(500);
        }
        Assert.Equal((1502, 1501L), (await CountAsync(id), (await GetAsync(id)).Counted));
    }

    private static async Task WaitAsync(Func<Task<bool>> done)
    {
        for (var i = 0; i < 300 && !await done(); i++) await Task.Delay(100);
        Assert.True(await done(), "30 saniyede beklenen duruma gelinmedi.");
    }
}
