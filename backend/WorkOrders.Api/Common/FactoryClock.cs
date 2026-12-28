using System.Globalization;

namespace WorkOrders.Api.Common;

public record ShiftSetting(short No, string Name, TimeOnly Start, TimeOnly End);

/// <summary>
/// Fabrikanın saat dilimi, vardiyaları ve çalışma günleri (Factory ayarları). Sunucu UTC çalışır; "bugün"
/// ise fabrikanın saatine göredir. Hatalı ayarda uygulama açılmaz, çünkü raporlar sessizce yanlış olurdu.
/// </summary>
public class FactoryClock
{
    // Burada durur, appsettings.json'da değil: .NET listeleri sıra numarasına göre birleştirir. Orada olsaydı
    // beş gün verilen ayarda altıncı gün varsayılandan kalırdı.
    private static readonly ShiftSetting[] DefaultShifts =
    [
        new(1, "Gündüz", new(8, 0), new(16, 0)),
        new(2, "Akşam", new(16, 0), new(0, 0)),
        new(3, "Gece", new(0, 0), new(8, 0))
    ];
    private static readonly int[] DefaultWorkingDays = [1, 2, 3, 4, 5, 6];

    private readonly TimeProvider _time;
    private readonly TimeZoneInfo _zone;

    public FactoryClock(IConfiguration configuration, TimeProvider time)
    {
        _time = time;
        TimeZoneId = configuration["Factory:TimeZone"] ?? "Europe/Istanbul";
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZoneId, out var zone))
            throw new InvalidOperationException($"Factory:TimeZone tanınmıyor: {TimeZoneId}");
        _zone = zone;

        Shifts = configuration.GetSection("Factory:Shifts").GetChildren().Select((section, index) => new ShiftSetting(
            (short)(index + 1), section["Name"] ?? $"{index + 1}. vardiya", ReadTime(section, "Start"), ReadTime(section, "End"))).ToList();
        WorkingDays = configuration.GetSection("Factory:WorkingDays").GetChildren()
            .Select(section => int.TryParse(section.Value, out var day) && day is >= 1 and <= 7
                ? day : throw new InvalidOperationException("Factory:WorkingDays 1 (pazartesi) ile 7 (pazar) arasında olmalıdır."))
            .Distinct().Order().ToArray();
        if (Shifts.Count == 0) Shifts = DefaultShifts;
        if (WorkingDays.Length == 0) WorkingDays = DefaultWorkingDays;
        EnsureNoOverlap();
    }

    public string TimeZoneId { get; }
    public IReadOnlyList<ShiftSetting> Shifts { get; }
    public int[] WorkingDays { get; }

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_time.GetUtcNow(), _zone).DateTime);

    /// <summary>Yerel günün başladığı an (UTC).</summary>
    public DateTimeOffset StartOf(DateOnly day)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, _zone.GetUtcOffset(local)).ToUniversalTime();
    }

    private static TimeOnly ReadTime(IConfigurationSection shift, string name) =>
        TimeOnly.TryParseExact(shift[name], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time : throw new InvalidOperationException($"Vardiya saati HH:mm biçiminde olmalıdır: {shift.Path}:{name} = {shift[name]}");

    /// <summary>Çakışan vardiyada aynı üretim iki kez sayılırdı. Her dakikanın en çok bir vardiyası olabilir.</summary>
    private void EnsureNoOverlap()
    {
        var taken = new bool[24 * 60];
        foreach (var shift in Shifts)
        {
            var minute = shift.Start.Hour * 60 + shift.Start.Minute;
            var length = (shift.End.Hour * 60 + shift.End.Minute - minute + 24 * 60) % (24 * 60);
            for (var i = 0; i < (length == 0 ? 24 * 60 : length); i++, minute = (minute + 1) % (24 * 60))
            {
                if (taken[minute]) throw new InvalidOperationException($"Vardiyalar çakışıyor: {shift.Name}");
                taken[minute] = true;
            }
        }
    }
}
