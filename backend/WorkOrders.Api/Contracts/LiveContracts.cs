using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Contracts;

/// <param name="Receiving">API, MQTT sunucusuna bağlı mı? Değilse hiçbir makinenin bilgisi güncel değildir.</param>
/// <param name="Now">Süreler sunucu saatine göre hesaplanır; tarayıcının saati yanlış olabilir.</param>
public record LiveResponse(bool Receiving, DateTimeOffset Now, List<LiveMachineResponse> Machines);

/// <param name="Status">İnsanların kayda geçirdiği durum; cihazın ölçtüğü State ile çelişebilir.</param>
/// <param name="Connected">Cihazdan son 30 saniyede haber alındı mı?</param>
public record LiveMachineResponse(
    int Id, string Code, string Name, int? TypeId, string? Type, string? Location, string DeviceId, MachineStatus Status, long? WorkOrderId,
    bool Connected, bool ClockError, DateTimeOffset? ReceivedAt, DateTimeOffset? At, DeviceState? State, DateTimeOffset? StateSince,
    long? Counter, string? FaultCode, float? Temperature, float? Current);

/// <param name="Counted">Son 24 saatte makinenin saydığı parça; fire dahildir.</param>
public record LiveDetailResponse(DateTimeOffset Now, LiveMachineResponse Machine, long Counted, List<LivePointResponse> Points);

/// <summary>Beş dakikanın ortalaması; o sürede ölçüm gelmediyse değerler boştur.</summary>
public record LivePointResponse(DateTimeOffset At, double? Temperature, double? Current);
