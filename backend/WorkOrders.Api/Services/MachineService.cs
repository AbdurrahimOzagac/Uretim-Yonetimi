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
            var pattern = SearchPattern.Contains(query.Search);
            machines = machines.Where(m => EF.Functions.ILike(m.Code, pattern, SearchPattern.Escape) || EF.Functions.ILike(m.Name, pattern, SearchPattern.Escape));
        }

        return machines.OrderBy(m => m.Code).Select(ToResponse).ToPagedResultAsync(query, ct);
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

        // FOR UPDATE satırı kilitler: biz bitirene kadar bu makinede iş emri başlatılamaz.
        // Kilit olmasaydı "aktif iş yok" dedikten hemen sonra bir iş başlayabilirdi.
        var machine = (await db.Machines
            .FromSql($"SELECT * FROM machines WHERE id = {id} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault() ?? throw NotFound();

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
