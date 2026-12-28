using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class MachineService(AppDbContext db, FactoryClock clock, AuditLog audit)
{
    private const int MaintenanceWarningDays = 7;
    private const int SummaryDays = 30;

    /// <summary>Bakımı geçmiş veya bir hafta içinde olan, kullanımdaki makineler.</summary>
    public static Expression<Func<Machine, bool>> IsMaintenanceDue(DateOnly today)
    {
        var limit = today.AddDays(MaintenanceWarningDays);
        return m => m.Status != MachineStatus.Passive && m.NextMaintenanceDate != null && m.NextMaintenanceDate <= limit;
    }

    private Expression<Func<Machine, MachineResponse>> ToResponse()
    {
        var limit = clock.Today.AddDays(MaintenanceWarningDays);
        return m => new MachineResponse(
            m.Id, m.Code, m.Name, m.TypeId, m.Type!.Name, m.Location, m.Model, m.SerialNumber, m.Status, m.NextMaintenanceDate,
            m.Status != MachineStatus.Passive && m.NextMaintenanceDate != null && m.NextMaintenanceDate <= limit,
            db.WorkOrders.Where(w => w.MachineId == m.Id && w.Status == WorkOrderStatus.InProgress)
                .Select(w => (long?)w.Id).FirstOrDefault(),
            m.DeviceId, m.CreatedAt);
    }

    public Task<PagedResult<MachineResponse>> ListAsync(MachineQuery query, CancellationToken ct)
    {
        var machines = db.Machines.AsNoTracking();

        if (query.Status is { } status) machines = machines.Where(m => m.Status == status);
        if (query.TypeId is { } typeId) machines = machines.Where(m => m.TypeId == typeId);
        if (query.MaintenanceDue) machines = machines.Where(IsMaintenanceDue(clock.Today));
        machines = machines.WhereContains(m => m.Code, query.Code).WhereContains(m => m.Name, query.Name);
        if (!string.IsNullOrWhiteSpace(query.Location)) machines = machines.Where(m => m.Location == query.Location);
        if (query.MaintenanceFrom is { } maintenanceFrom) machines = machines.Where(m => m.NextMaintenanceDate >= maintenanceFrom);
        if (query.MaintenanceTo is { } maintenanceTo) machines = machines.Where(m => m.NextMaintenanceDate <= maintenanceTo);
        machines = machines.WhereDay(m => m.CreatedAt, query.CreatedFrom, query.CreatedTo, clock);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchText.Contains(query.Search);
            machines = machines.Where(m => EF.Functions.Like(m.SearchText, pattern, SearchText.Escape));
        }

        // Boş tip, konum ve bakım tarihleri iki yönde de sonda kalır.
        var sorted = query.Sort switch
        {
            MachineSort.Name => machines.SortBy(m => EF.Functions.Collate(m.Name, Sorting.TurkishCollation), query.Desc),
            MachineSort.Type => machines.OrderBy(m => m.TypeId == null)
                .ThenSortBy(m => EF.Functions.Collate(m.Type!.Name, Sorting.TurkishCollation), query.Desc),
            MachineSort.Location => machines.OrderBy(m => m.Location == null)
                .ThenSortBy(m => EF.Functions.Collate(m.Location!, Sorting.TurkishCollation), query.Desc),
            MachineSort.Status => machines.SortBy(m => m.Status, query.Desc),
            MachineSort.NextMaintenanceDate => machines.OrderBy(m => m.NextMaintenanceDate == null)
                .ThenSortBy(m => m.NextMaintenanceDate, query.Desc),
            MachineSort.CreatedAt => machines.SortBy(m => m.CreatedAt, query.Desc),
            _ => machines.SortBy(m => m.Code, query.Desc)
        };
        return sorted.ThenSortBy(m => m.Id, query.Desc).ToPagedResultAsync(query, ToResponse(), ct);
    }

    /// <summary>Makinelerde kullanılan konumlar; filtre ve formdaki öneriler için.</summary>
    public Task<List<string>> ListLocationsAsync(CancellationToken ct) =>
        db.Machines.Where(m => m.Location != null).Select(m => m.Location!).Distinct().ToListAsync(ct);

    public async Task<MachineResponse> GetAsync(int id, CancellationToken ct) =>
        await db.Machines.Where(m => m.Id == id).Select(ToResponse()).SingleOrDefaultAsync(ct)
        ?? throw NotFound();

    public async Task<MachineResponse> CreateAsync(CreateMachineRequest request, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var machine = new Machine
        {
            Code = CodeFormat.Normalize(request.Code!), Name = request.Name!.Trim(), Status = request.Status, CreatedAt = now
        };
        await ApplyDetailsAsync(machine, request, ct);
        machine.StatusChanges.Add(new MachineStatusChange
        {
            Status = request.Status,
            Category = request.Status switch
            {
                MachineStatus.Active => null,
                MachineStatus.Passive => StopCategory.OutOfUse,
                _ => StopCategory.Other
            },
            StartedAt = now
        });
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Machines.Add(machine);
        await db.SaveChangesAsync(ct);
        Audit(AuditAction.Created, machine, ("name", null, machine.Name));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(machine.Id, ct);
    }

    public async Task<MachineResponse> UpdateAsync(int id, SaveMachineRequest request, CancellationToken ct)
    {
        var machine = await db.Machines.Include(m => m.Type).SingleOrDefaultAsync(m => m.Id == id, ct) ?? throw NotFound();
        var before = Details(machine);
        machine.Code = CodeFormat.Normalize(request.Code!);
        machine.Name = request.Name!.Trim();
        var device = machine.DeviceId;
        await ApplyDetailsAsync(machine, request, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Eski cihazın son ölçümü yeni cihazınmış gibi görünmesin.
        if (machine.DeviceId != device) await db.MachineLive.Where(l => l.MachineId == id).ExecuteDeleteAsync(ct);
        Audit(AuditAction.Updated, machine, before.Zip(Details(machine), (old, now) => (old.Name, old.Value, now.Value)).ToArray());
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    private static (string Name, object? Value)[] Details(Machine m) =>
    [
        ("code", m.Code), ("name", m.Name), ("type", m.Type?.Name), ("location", m.Location), ("model", m.Model),
        ("serialNumber", m.SerialNumber), ("nextMaintenanceDate", m.NextMaintenanceDate), ("deviceId", m.DeviceId)
    ];

    private async Task ApplyDetailsAsync(Machine machine, SaveMachineRequest request, CancellationToken ct)
    {
        machine.Type = request.TypeId is not { } typeId ? null
            : await db.MachineTypes.SingleOrDefaultAsync(t => t.Id == typeId, ct)
              ?? throw new InvalidFieldException(nameof(request.TypeId), "Seçilen makine tipi bulunamadı.");
        machine.Location = OptionalText.Clean(request.Location);
        machine.Model = OptionalText.Clean(request.Model);
        machine.SerialNumber = OptionalText.Clean(request.SerialNumber);
        machine.NextMaintenanceDate = request.NextMaintenanceDate;
        machine.DeviceId = string.IsNullOrWhiteSpace(request.DeviceId) ? null : CodeFormat.Normalize(request.DeviceId);
    }

    /// <summary>Durumu değiştirir. Makine durdurulursa üzerindeki iş de duraklar.</summary>
    public async Task<MachineResponse> UpdateStatusAsync(int id, UpdateMachineStatusRequest request, CancellationToken ct)
    {
        var status = request.Status!.Value;

        // Kilit sırası iş emri → makine olduğu için önce çalışan iş bulunur. Tam o arada başka bir iş
        // başlarsa kilitler bırakılıp yeniden denenir.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var runningId = status == MachineStatus.Active ? null : await db.RunningOrderIdAsync(id, ct);
            var order = runningId is { } orderId ? await db.LockWorkOrderAsync(orderId, ct) : null;
            var machine = await db.LockMachineAsync(id, ct) ?? throw NotFound();

            var category = status == MachineStatus.Active ? null : request.Category;
            var previous = await db.MachineStatusChanges.Where(c => c.MachineId == id && c.EndedAt == null)
                .Select(c => new { c.Category, c.Reason }).SingleOrDefaultAsync(ct);
            // Hiçbir şey değişmiyorsa geçmişe boş bir satır eklenmez. Duran makinenin nedeni ise düzeltilebilir.
            var reason = OptionalText.Clean(request.Reason);
            if (machine.Status == status && (status == MachineStatus.Active ||
                (previous?.Category == category && (reason is null || reason == previous?.Reason))))
                return await GetAsync(id, ct);

            if (status != MachineStatus.Active && await db.RunningOrderIdAsync(id, ct) is { } current && current != order?.Id)
            {
                await transaction.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                continue;
            }

            var now = DateTimeOffset.UtcNow;
            var pauses = status != MachineStatus.Active && order?.Status == WorkOrderStatus.InProgress;
            if (pauses) await db.PauseAsync(order!, RunEndReason.MachineStopped, now, ct);

            Audit(AuditAction.StatusChanged, machine, ("status", machine.Status, status), ("category", previous?.Category, category),
                ("reason", null, reason), ("pausedOrder", null, pauses ? order!.Id : null));
            await db.SetMachineStatusAsync(machine, status, category, reason, now, ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return await GetAsync(id, ct);
        }
        throw new ConflictException("Makinede art arda yeni işler başladı. Lütfen yeniden deneyin.");
    }

    private void Audit(AuditAction action, Machine machine, params (string, object?, object?)[] fields) =>
        audit.Add(action, AuditSubject.Machine, machine.Id, machine.Code, fields);

    public async Task<PagedResult<MachineStatusChangeResponse>> ListStatusChangesAsync(int id, StatusChangeQuery query, CancellationToken ct)
    {
        await EnsureExistsAsync(id, ct);
        var now = DateTimeOffset.UtcNow;
        var changes = db.MachineStatusChanges.AsNoTracking().Where(c => c.MachineId == id)
            .WhereDay(c => c.StartedAt, query.From, query.To, clock);
        if (query.Status is { } status) changes = changes.Where(c => c.Status == status);
        if (query.Category is { } category) changes = changes.Where(c => c.Category == category);

        // Dönemler art arda açıldığı için numara sırası başlangıç sırasıdır.
        var sorted = query.Sort == StatusChangeSort.Duration
            ? changes.SortBy(c => (c.EndedAt ?? now) - c.StartedAt, query.Desc).ThenSortBy(c => c.Id, query.Desc)
            : changes.SortBy(c => c.Id, query.Desc);
        return await sorted.ToPagedResultAsync(query,
                c => new MachineStatusChangeResponse(c.Id, c.Status, c.Category, c.Reason, c.StartedAt, c.EndedAt), ct);
    }

    public async Task<MachineStatusSummaryResponse> GetStatusSummaryAsync(int id, CancellationToken ct)
    {
        await EnsureExistsAsync(id, ct);
        var now = DateTimeOffset.UtcNow;
        var from = now.AddDays(-SummaryDays);
        var periods = await db.MachineStatusChanges.AsNoTracking()
            .Where(c => c.MachineId == id && (c.EndedAt == null || c.EndedAt > from))
            .ToListAsync(ct);

        double SecondsIn(MachineStatus status) => periods
            .Where(p => p.Status == status)
            .Sum(p => Math.Max(0, ((p.EndedAt ?? now) - (p.StartedAt > from ? p.StartedAt : from)).TotalSeconds));

        return new MachineStatusSummaryResponse(SummaryDays,
            SecondsIn(MachineStatus.Active), SecondsIn(MachineStatus.Passive), SecondsIn(MachineStatus.Maintenance));
    }

    private async Task EnsureExistsAsync(int id, CancellationToken ct)
    {
        if (!await db.Machines.AnyAsync(m => m.Id == id, ct)) throw NotFound();
    }

    private static NotFoundException NotFound() => new("Makine bulunamadı.");
}
