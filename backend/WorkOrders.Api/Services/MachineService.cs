using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class MachineService(AppDbContext db, FactoryClock clock)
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
            m.Id, m.Code, m.Name, m.Type, m.Location, m.Model, m.SerialNumber, m.Status, m.NextMaintenanceDate,
            m.Status != MachineStatus.Passive && m.NextMaintenanceDate != null && m.NextMaintenanceDate <= limit,
            db.WorkOrders.Where(w => w.MachineId == m.Id && w.Status == WorkOrderStatus.InProgress)
                .Select(w => (long?)w.Id).FirstOrDefault(),
            m.CreatedAt);
    }

    public Task<PagedResult<MachineResponse>> ListAsync(MachineQuery query, CancellationToken ct)
    {
        var machines = db.Machines.AsNoTracking();

        if (query.Status is { } status) machines = machines.Where(m => m.Status == status);
        if (query.Type is { } type) machines = machines.Where(m => m.Type == type);
        if (query.MaintenanceDue) machines = machines.Where(IsMaintenanceDue(clock.Today));

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchText.Contains(query.Search);
            machines = machines.Where(m => EF.Functions.Like(m.SearchText, pattern, SearchText.Escape));
        }

        // Boş konum ve bakım tarihleri iki yönde de sonda kalır.
        var sorted = query.Sort switch
        {
            MachineSort.Name => machines.SortBy(m => EF.Functions.Collate(m.Name, Sorting.TurkishCollation), query.Desc),
            MachineSort.Type => machines.SortBy(m => m.Type, query.Desc),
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
        ApplyDetails(machine, request);
        machine.StatusChanges.Add(new MachineStatusChange { Status = request.Status, StartedAt = now });
        db.Machines.Add(machine);
        await db.SaveChangesAsync(ct);
        return await GetAsync(machine.Id, ct);
    }

    public async Task<MachineResponse> UpdateAsync(int id, SaveMachineRequest request, CancellationToken ct)
    {
        var machine = await db.Machines.SingleOrDefaultAsync(m => m.Id == id, ct) ?? throw NotFound();
        machine.Code = CodeFormat.Normalize(request.Code!);
        machine.Name = request.Name!.Trim();
        ApplyDetails(machine, request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private static void ApplyDetails(Machine machine, SaveMachineRequest request)
    {
        machine.Type = request.Type;
        machine.Location = OptionalText.Clean(request.Location);
        machine.Model = OptionalText.Clean(request.Model);
        machine.SerialNumber = OptionalText.Clean(request.SerialNumber);
        machine.NextMaintenanceDate = request.NextMaintenanceDate;
    }

    public async Task<MachineResponse> UpdateStatusAsync(int id, UpdateMachineStatusRequest request, CancellationToken ct)
    {
        var status = request.Status!.Value;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Makine kilitliyken bu makinede iş emri başlatılamaz. Kilit olmasaydı
        // "aktif iş yok" dedikten hemen sonra bir iş başlayabilirdi.
        var machine = await db.LockMachineAsync(id, ct) ?? throw NotFound();

        // Zaten o durumdaysa geçmişe boş bir satır eklenmez.
        if (machine.Status == status) return await GetAsync(id, ct);

        if (status != MachineStatus.Active &&
            await db.WorkOrders.AnyAsync(w => w.MachineId == id && w.Status == WorkOrderStatus.InProgress, ct))
        {
            throw new ConflictException(
                "Bu makinede devam eden bir iş emri var. Makine pasife veya bakıma alınmadan önce iş tamamlanmalı ya da iptal edilmelidir.");
        }

        var now = DateTimeOffset.UtcNow;
        await db.MachineStatusChanges
            .Where(c => c.MachineId == id && c.EndedAt == null)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.EndedAt, now), ct);

        machine.Status = status;
        db.MachineStatusChanges.Add(new MachineStatusChange
        {
            MachineId = id, Status = status, Reason = OptionalText.Clean(request.Reason), StartedAt = now
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<PagedResult<MachineStatusChangeResponse>> ListStatusChangesAsync(int id, PageQuery query, CancellationToken ct)
    {
        await EnsureExistsAsync(id, ct);
        return await db.MachineStatusChanges
            .Where(c => c.MachineId == id)
            .OrderByDescending(c => c.Id)
            .ToPagedResultAsync(query,
                c => new MachineStatusChangeResponse(c.Id, c.Status, c.Reason, c.StartedAt, c.EndedAt), ct);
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
