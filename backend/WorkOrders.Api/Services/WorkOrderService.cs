using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

/// <summary>
/// Durum akışı: Bekliyor → Devam ediyor → Tamamlandı. İlk iki durumdan iptal edilebilir.
/// Durum değiştiren her işlem önce iş emrini kilitler, sonra kuralları kontrol eder.
/// </summary>
public class WorkOrderService(AppDbContext db, FactoryClock clock)
{
    private static Expression<Func<WorkOrder, bool>> IsOverdue(DateOnly today) => w =>
        w.DueDate < today && (w.Status == WorkOrderStatus.Pending || w.Status == WorkOrderStatus.InProgress);

    private Expression<Func<WorkOrder, WorkOrderResponse>> ToResponse()
    {
        var today = clock.Today;
        return w => new WorkOrderResponse(
            w.Id,
            w.MachineId, w.Machine.Code, w.Machine.Name,
            w.ProductId, w.Product.StockCode, w.Product.Name, w.Product.Unit, w.UnitProductionSeconds,
            w.Priority, w.DueDate,
            w.DueDate != null && w.DueDate < today && (w.Status == WorkOrderStatus.Pending || w.Status == WorkOrderStatus.InProgress),
            w.Note,
            w.TargetQuantity, w.ProducedQuantity, w.ScrapQuantity, w.Status,
            w.CreatedAt, w.StartedAt, w.CompletedAt, w.CancelledAt);
    }

    public Task<int> CountOverdueAsync(CancellationToken ct) => db.WorkOrders.CountAsync(IsOverdue(clock.Today), ct);

    public Task<PagedResult<WorkOrderResponse>> ListAsync(WorkOrderQuery query, CancellationToken ct)
    {
        var orders = db.WorkOrders.AsNoTracking();

        if (query.Status is { } status) orders = orders.Where(w => w.Status == status);
        if (query.Priority is { } priority) orders = orders.Where(w => w.Priority == priority);
        if (query.Overdue) orders = orders.Where(IsOverdue(clock.Today));
        if (query.MachineId is { } machineId) orders = orders.Where(w => w.MachineId == machineId);
        if (query.ProductId is { } productId) orders = orders.Where(w => w.ProductId == productId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchText.Contains(query.Search);
            var machineIds = db.Machines
                .Where(m => EF.Functions.Like(m.SearchText, pattern, SearchText.Escape)).Select(m => m.Id);
            var productIds = db.Products
                .Where(p => EF.Functions.Like(p.SearchText, pattern, SearchText.Escape)).Select(p => p.Id);

            // "123" veya "#123" yazılırsa iş emri numarası olarak da aranır.
            orders = long.TryParse(query.Search.Trim().TrimStart('#'), out var id)
                ? orders.Where(w => w.Id == id || machineIds.Contains(w.MachineId) || productIds.Contains(w.ProductId))
                : orders.Where(w => machineIds.Contains(w.MachineId) || productIds.Contains(w.ProductId));
        }

        var sorted = query.Sort switch
        {
            WorkOrderSort.Machine => orders.SortBy(w => w.Machine.Code, query.Desc).ThenSortBy(w => w.Id, query.Desc),
            WorkOrderSort.Product => orders.SortBy(w => w.Product.StockCode, query.Desc).ThenSortBy(w => w.Id, query.Desc),
            // Artan sırada en acil iş en üsttedir.
            WorkOrderSort.Priority => orders.SortBy(w =>
                w.Priority == WorkOrderPriority.Urgent ? 0 :
                w.Priority == WorkOrderPriority.High ? 1 :
                w.Priority == WorkOrderPriority.Normal ? 2 : 3, query.Desc).ThenSortBy(w => w.Id, query.Desc),
            // Termini olmayan işler iki yönde de sonda kalır.
            WorkOrderSort.DueDate => orders.OrderBy(w => w.DueDate == null)
                .ThenSortBy(w => w.DueDate, query.Desc).ThenSortBy(w => w.Id, query.Desc),
            // Alfabetik değil, iş akışındaki sıra: bekliyor, devam ediyor, tamamlandı, iptal edildi.
            WorkOrderSort.Status => orders.SortBy(w =>
                w.Status == WorkOrderStatus.Pending ? 0 :
                w.Status == WorkOrderStatus.InProgress ? 1 :
                w.Status == WorkOrderStatus.Completed ? 2 : 3, query.Desc).ThenSortBy(w => w.Id, query.Desc),
            WorkOrderSort.Progress => orders.SortBy(w => (double)w.ProducedQuantity / w.TargetQuantity, query.Desc)
                .ThenSortBy(w => w.Id, query.Desc),
            // Numara oluşturulma sırasıyla arttığı için tarih sıralaması da onu kullanır (hazır index).
            _ => orders.SortBy(w => w.Id, query.Desc)
        };
        return sorted.ToPagedResultAsync(query, ToResponse(), ct);
    }

    public async Task<WorkOrderResponse> GetAsync(long id, CancellationToken ct) =>
        await db.WorkOrders.Where(w => w.Id == id).Select(ToResponse()).SingleOrDefaultAsync(ct)
        ?? throw NotFound();

    // Makine pasif veya bakımda olsa da iş planlanabilir; kontrol başlatırken yapılır.
    public async Task<WorkOrderResponse> CreateAsync(CreateWorkOrderRequest request, CancellationToken ct)
    {
        EnsureNotPast(request.DueDate);
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == request.ProductId, ct)
            ?? throw new InvalidFieldException(nameof(request.ProductId), "Seçilen ürün bulunamadı.");
        if (!product.IsActive)
            throw new InvalidFieldException(nameof(request.ProductId), "Bu ürün pasif, yeni iş emri açılamaz.");

        var order = new WorkOrder
        {
            MachineId = request.MachineId!.Value,
            ProductId = product.Id,
            UnitProductionSeconds = product.UnitProductionSeconds,
            Priority = request.Priority,
            DueDate = request.DueDate,
            Note = OptionalText.Clean(request.Note),
            TargetQuantity = request.TargetQuantity!.Value,
            Status = WorkOrderStatus.Pending
        };
        db.WorkOrders.Add(order);
        await db.SaveChangesAsync(ct);
        return await GetAsync(order.Id, ct);
    }

    public async Task<WorkOrderResponse> UpdateAsync(long id, UpdateWorkOrderRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await db.LockWorkOrderAsync(id, ct) ?? throw NotFound();

        if (order.Status is not (WorkOrderStatus.Pending or WorkOrderStatus.InProgress))
            throw new ConflictException("Tamamlanmış veya iptal edilmiş iş emri değiştirilemez.");

        // Geciken işin notu değiştirilirken eski termin olduğu gibi kalabilir.
        if (request.DueDate != order.DueDate) EnsureNotPast(request.DueDate);

        order.Priority = request.Priority;
        order.DueDate = request.DueDate;
        order.Note = OptionalText.Clean(request.Note);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    private void EnsureNotPast(DateOnly? dueDate)
    {
        if (dueDate < clock.Today)
            throw new InvalidFieldException(nameof(UpdateWorkOrderRequest.DueDate), "Termin tarihi geçmişte olamaz.");
    }

    public async Task<WorkOrderResponse> StartAsync(long id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await db.LockWorkOrderAsync(id, ct) ?? throw NotFound();

        if (order.Status != WorkOrderStatus.Pending)
            throw new ConflictException("Yalnızca bekleyen iş emirleri başlatılabilir.");

        // Makine de kilitlenir: kontrol ettikten sonra bakıma alınamaz, başka iş başlayamaz.
        var machine = (await db.LockMachineAsync(order.MachineId, ct))!;
        if (machine.Status != MachineStatus.Active)
            throw new ConflictException("Makine aktif değil. Pasif veya bakımdaki makinede iş emri başlatılamaz.");

        var runningId = await db.WorkOrders
            .Where(w => w.MachineId == machine.Id && w.Status == WorkOrderStatus.InProgress)
            .Select(w => (long?)w.Id)
            .SingleOrDefaultAsync(ct);
        if (runningId is not null)
            throw new ConflictException($"Bu makinede zaten devam eden bir iş emri var (#{runningId}).");

        order.Status = WorkOrderStatus.InProgress;
        order.StartedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<WorkOrderResponse> CancelAsync(long id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await db.LockWorkOrderAsync(id, ct) ?? throw NotFound();

        if (order.Status is not (WorkOrderStatus.Pending or WorkOrderStatus.InProgress))
            throw new ConflictException("Tamamlanmış veya iptal edilmiş iş emri iptal edilemez.");

        order.Status = WorkOrderStatus.Cancelled;
        order.CancelledAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <returns>İş emrinin güncel hâli ve yeni kayıt oluşup oluşmadığı (tekrarlanan istekte false).</returns>
    public async Task<(WorkOrderResponse Order, bool Created)> AddProductionAsync(
        long id, AddProductionRequest request, CancellationToken ct)
    {
        var quantity = request.Quantity!.Value;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await db.LockWorkOrderAsync(id, ct) ?? throw NotFound();

        // Durum kontrolünden önce bakılır: ilk istek işi tamamlamış olsa bile tekrarı başarılı sayılmalı.
        if (request.RequestId is { } requestId)
        {
            var previous = await db.ProductionRecords.AsNoTracking()
                .SingleOrDefaultAsync(r => r.RequestId == requestId, ct);
            if (previous is not null)
            {
                if (previous.WorkOrderId != id || previous.Quantity != quantity || previous.ScrapQuantity != request.ScrapQuantity)
                    throw new ConflictException("Bu istek numarası farklı bir üretim kaydı için kullanılmış.");
                if (previous.VoidedAt is not null)
                    throw new ConflictException("Bu giriş kaydedilmiş, sonra geri alınmış. Yeniden saymak için bir kez daha kaydedin.");
                return (await GetAsync(id, ct), false);
            }
        }

        if (order.Status != WorkOrderStatus.InProgress)
            throw new ConflictException("Yalnızca devam eden iş emirlerine üretim girilebilir.");

        var remaining = order.TargetQuantity - order.ProducedQuantity;
        if (quantity > remaining)
            throw new ConflictException($"Üretim miktarı hedefi aşıyor. En fazla {remaining} girilebilir.");

        var now = DateTimeOffset.UtcNow;
        db.ProductionRecords.Add(new ProductionRecord
        {
            WorkOrderId = id,
            Quantity = quantity,
            ScrapQuantity = request.ScrapQuantity,
            ScrapReason = request.ScrapQuantity > 0 ? request.ScrapReason : null,
            OperatorName = OptionalText.Clean(request.OperatorName),
            RecordedAt = now,
            RequestId = request.RequestId
        });

        // Fire hedefe sayılmaz: hedef kadar sağlam ürün çıkana dek iş sürer.
        order.ScrapQuantity += request.ScrapQuantity;
        order.ProducedQuantity += quantity;
        if (order.ProducedQuantity == order.TargetQuantity)
        {
            order.Status = WorkOrderStatus.Completed;
            order.CompletedAt = now;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (await GetAsync(id, ct), true);
    }

    /// <summary>Yanlış girişi geri alır. Biten işte yapılamaz: makine başka bir işe geçmiş olabilir.</summary>
    public async Task<WorkOrderResponse> VoidProductionAsync(long id, long recordId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await db.LockWorkOrderAsync(id, ct) ?? throw NotFound();
        var record = await db.ProductionRecords.SingleOrDefaultAsync(r => r.Id == recordId && r.WorkOrderId == id, ct)
            ?? throw new NotFoundException("Üretim kaydı bulunamadı.");

        if (order.Status != WorkOrderStatus.InProgress)
            throw new ConflictException("Yalnızca devam eden iş emrinin üretim kaydı geri alınabilir.");
        if (record.VoidedAt is not null)
            throw new ConflictException("Bu üretim kaydı zaten geri alınmış.");

        record.VoidedAt = DateTimeOffset.UtcNow;
        order.ProducedQuantity -= record.Quantity;
        order.ScrapQuantity -= record.ScrapQuantity;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<PagedResult<ProductionRecordResponse>> ListProductionAsync(
        long id, PageQuery query, CancellationToken ct)
    {
        if (!await db.WorkOrders.AnyAsync(w => w.Id == id, ct)) throw NotFound();

        return await db.ProductionRecords
            .Where(r => r.WorkOrderId == id)
            .OrderByDescending(r => r.Id)
            .ToPagedResultAsync(query, r => new ProductionRecordResponse(
                r.Id, r.Quantity, r.ScrapQuantity, r.ScrapReason, r.OperatorName, r.RecordedAt, r.VoidedAt), ct);
    }

    private static NotFoundException NotFound() => new("İş emri bulunamadı.");
}
