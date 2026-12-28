namespace WorkOrders.Api.Entities;

/// <summary>Cihazın ölçtüğü durum. İnsanın verdiği karar olan MachineStatus'tan ayrıdır ve onu değiştirmez.</summary>
public enum DeviceState : short
{
    Idle = 0,
    Running = 1,
    Fault = 2
}

/// <summary>
/// Makineye bağlı cihazdan gelen tek ölçüm. Makine ve zaman birlikte benzersizdir: aynı mesaj kaç kez
/// gelirse gelsin tek satır olur. Ham ölçümler yalnızca birkaç gün saklanır.
/// </summary>
public class DeviceReading
{
    public int MachineId { get; set; }

    /// <summary>Cihazın ölçtüğü an; mesajın geldiği an değildir.</summary>
    public DateTimeOffset At { get; set; }

    /// <summary>Cihaz değişince sayaç başka yerden başlar; adet hesabı cihazları karıştırmamalıdır.</summary>
    public required string DeviceId { get; set; }

    public DeviceState State { get; set; }

    /// <summary>Cihazın bugüne kadar saydığı toplam parça (fire dahil). Adet, iki ölçümün farkıdır.</summary>
    public long Counter { get; set; }

    public string? FaultCode { get; set; }
    public float Temperature { get; set; }
    public float Current { get; set; }
}

/// <summary>Makinenin en yeni ölçümü; canlı ekran milyonlarca ölçümü taramadan bunu okur.</summary>
public class MachineLive
{
    public int MachineId { get; set; }

    /// <summary>Cihazdan en son ne zaman haber alındığı.</summary>
    public DateTimeOffset ReceivedAt { get; set; }

    /// <summary>Son mesajın saati kabul edilemeyecek kadar yanlıştı; ölçümü yazılmadı.</summary>
    public bool ClockError { get; set; }

    // Saati baştan yanlış olan cihazın henüz geçerli ölçümü yoktur; aşağıdakiler o zaman boştur.
    public DateTimeOffset? At { get; set; }
    public DeviceState? State { get; set; }
    public DateTimeOffset? StateSince { get; set; }
    public long? Counter { get; set; }
    public string? FaultCode { get; set; }
    public float? Temperature { get; set; }
    public float? Current { get; set; }
}
