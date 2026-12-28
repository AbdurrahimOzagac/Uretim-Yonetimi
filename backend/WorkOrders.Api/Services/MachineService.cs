using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class MachineService(AppDbContext db)
{
    private static readonly Expression<Func<Machine, MachineResponse>> ToResponse =
        m => new MachineResponse(m.Id, m.Code, m.Name, m.Status, m.CreatedAt);

    private static readonly Func<Machine, MachineResponse> Map = ToResponse.Compile();

    public Task<PagedResult<MachineResponse>> ListAsync(MachineQuery query, CancellationToken ct)
    {
        var machines = db.Machines.AsNoTracking();

        if (query.Status is { } status)
            machines = machines.Where(m => m.Status == status);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchText.Contains(query.Search);
            machines = machines.Where(m => EF.Functions.Like(m.SearchText, pattern, SearchText.Escape));
        }

        var sorted = query.Sort switch
        {
            MachineSort.Name => machines.SortBy(m => EF.Functions.Collate(m.Name, Sorting.TurkishCollation), query.Desc),
            MachineSort.Status => machines.SortBy(m => m.Status, query.Desc),
            MachineSort.CreatedAt => machines.SortBy(m => m.CreatedAt, query.Desc),
            _ => machines.SortBy(m => m.Code, query.Desc)
        };
        return sorted.ThenSortBy(m => m.Id, query.Desc).ToPagedResultAsync(query, ToResponse, ct);
    }

    public async Task<MachineResponse> GetAsync(int id, CancellationToken ct) =>
        await db.Machines.Where(m => m.Id == id).Select(ToResponse).SingleOrDefaultAsync(ct)
        ?? throw NotFound();

    public async Task<MachineResponse> CreateAsync(CreateMachineRequest request, CancellationToken ct)
    {
        var machine = new Machine
        {
            Code = CodeFormat.Normalize(request.Code!),
            Name = request.Name!.Trim(),
            Status = request.Status
        };
        db.Machines.Add(machine);
        await db.SaveChangesAsync(ct);
        return Map(machine);
    }

    public async Task<MachineResponse> UpdateStatusAsync(int id, MachineStatus status, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Makine kilitliyken bu makinede iş emri başlatılamaz. Kilit olmasaydı
        // "aktif iş yok" dedikten hemen sonra bir iş başlayabilirdi.
        var machine = await db.LockMachineAsync(id, ct) ?? throw NotFound();

        if (status != MachineStatus.Active &&
            await db.WorkOrders.AnyAsync(w => w.MachineId == id && w.Status == WorkOrderStatus.InProgress, ct))
        {
            throw new ConflictException(
                "Bu makinede devam eden bir iş emri var. Makine pasife veya bakıma alınmadan önce iş tamamlanmalı ya da iptal edilmelidir.");
        }

        machine.Status = status;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Map(machine);
    }

    private static NotFoundException NotFound() => new("Makine bulunamadı.");
}
