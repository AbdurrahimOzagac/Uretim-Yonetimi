namespace WorkOrders.Api.Entities;

// Raporlar milyonlarca ham kayıt yerine bu günlük özetleri okur. Özetler, asıl kayıtla aynı transaction
// içinde güncellenir (Data/Summaries.cs); bozulursa SELECT rebuild_summaries() hepsini yeniden kurar.
// Shift 0, vardiya saatleri dışı demektir.

public class ProductionDaily
{
    public DateOnly Day { get; set; }
    public short Shift { get; set; }
    public int MachineId { get; set; }
    public int ProductId { get; set; }

    /// <summary>0: hesaplardan önceki, kimin girdiği bilinmeyen kayıtlar.</summary>
    public int UserId { get; set; }

    public long Quantity { get; set; }
    public long ScrapQuantity { get; set; }

    /// <summary>Üretilenlerin (fire dahil) standart süresi; iş emrindeki birim süreyle hesaplanır.</summary>
    public decimal IdealSeconds { get; set; }
}

public class ScrapDaily
{
    public DateOnly Day { get; set; }
    public short Shift { get; set; }
    public int MachineId { get; set; }
    public ScrapReason Reason { get; set; }
    public long Quantity { get; set; }
}

/// <summary>Makinenin vardiya saatleri içinde çalıştığı ve durduğu süre. Yalnızca biten aralıklar yazılır.</summary>
public class MachineTimeDaily
{
    public const string Run = "Run";

    public DateOnly Day { get; set; }
    public short Shift { get; set; }
    public int MachineId { get; set; }

    /// <summary>"Run" veya duruşun nedeni (StopCategory).</summary>
    public required string Kind { get; set; }

    public double Seconds { get; set; }
}

/// <summary>Ayardaki vardiyalar. SQL hesapları kullanabilsin diye açılışta buraya kopyalanır.</summary>
public class Shift
{
    public short No { get; set; }
    public required string Name { get; set; }
    public TimeOnly StartTime { get; set; }

    /// <summary>Başlangıçtan küçük veya eşitse vardiya ertesi gün biter.</summary>
    public TimeOnly EndTime { get; set; }
}

public class FactorySettings
{
    public int Id { get; set; }
    public required string TimeZone { get; set; }

    /// <summary>1 pazartesi, 7 pazar.</summary>
    public required int[] WorkingDays { get; set; }
}
