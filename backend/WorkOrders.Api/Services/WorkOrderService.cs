using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

/// <summary>
/// Durum akışı: Bekliyor → Devam ediyor → Tamamlandı. İlk iki durumdan iptal edilebilir;
/// duraklatılan iş "bekliyor"a döner ama başlama zamanı ve miktarı korunur.
/// Durum değiştiren her işlem önce iş emrini kilitler, sonra kuralları kontrol eder.
/// </summary>
public class WorkOrderService(AppDbContext db, FactoryClock clock, CurrentUser user, AuditLog audit)
{
    private static readonly TimeSpan OwnVoidLimit = TimeSpan.FromHours(12);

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
            w.Status == WorkOrderStatus.Pending && w.StartedAt != null,
            w.ShortCloseReason, w.AssignedToId, w.AssignedTo!.FullName, w.CreatedBy!.FullName,
            w.CreatedAt, w.StartedAt, w.CompletedAt, w.CancelledAt);
    }

    public Task<int> CountOverdueAsync(CancellationToken ct) => db.WorkOrders.CountAsync(IsOverdue(clock.Today), ct);

    public async Task<PagedResult<WorkOrderResponse>> ListAsync(WorkOrderQuery query, CancellationToken ct)
    {
        var orders = db.WorkOrders.AsNoTracking();

        if (query.Status is { } status) orders = orders.Where(w => w.Status == status);
        if (query.Priority is { } priority) orders = orders.Where(w => w.Priority == priority);
        orders = orders.WhereDay(w => w.CreatedAt, query.CreatedFrom, query.CreatedTo, clock);
        if (query.DueFrom is { } dueFrom) orders = orders.Where(w => w.DueDate >= dueFrom);
        if (query.DueTo is { } dueTo) orders = orders.Where(w => w.DueDate <= dueTo);
        if (query.Overdue) orders = orders.Where(IsOverdue(clock.Today));
        if (query.Paused) orders = orders.Where(w => w.Status == WorkOrderStatus.Pending && w.StartedAt != null);
        if (query.Unassigned)
            orders = orders.Where(w => w.AssignedToId == null && (w.Status == WorkOrderStatus.Pending || w.Status == WorkOrderStatus.InProgress));
        if (query.Open) orders = orders.Where(w => w.Status == WorkOrderStatus.Pending || w.Status == WorkOrderStatus.InProgress);
        if (query.AssignedToMe || query.CreatedByMe)
        {
            var userId = user.Id;
            if (query.AssignedToMe) orders = orders.Where(w => w.AssignedToId == userId);
            if (query.CreatedByMe) orders = orders.Where(w => w.CreatedById == userId);
        }
        if (query.MachineId is { } machineId) orders = orders.Where(w => w.MachineId == machineId);
        if (query.ProductId is { } productId) orders = orders.Where(w => w.ProductId == productId);
        orders = await FilterRelatedAsync(orders, query, ct);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchText.Contains(query.Search);
            var machineIds = db.Machines.Where(m => EF.Functions.Like(m.SearchText, pattern, SearchText.Escape)).Select(m => m.Id);
            var productIds = db.Products.Where(p => EF.Functions.Like(p.SearchText, pattern, SearchText.Escape)).Select(p => p.Id);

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
        return await sorted.ToPagedResultAsync(query, ToResponse(), ct, orders);
    }

    /// <summary>
    /// Makinenin, ürünün ve operatörün özelliklerine göre filtreler. Numaralar önce küçük tablolardan bulunur:
    /// veritabanı kaç kayıt seçildiğini bilince doğru index'i kullanır, iç içe sorguda milyonlarca işi tarıyordu.
    /// </summary>
    private async Task<IQueryable<WorkOrder>> FilterRelatedAsync(IQueryable<WorkOrder> orders, WorkOrderQuery query, CancellationToken ct)
    {
        var byName = !string.IsNullOrWhiteSpace(query.Machine);
        var byLocation = !string.IsNullOrWhiteSpace(query.Location);
        if (byName || byLocation || query.TypeId != null)
        {
            var machines = db.Machines.AsQueryable();
            if (byName)
            {
                var pattern = SearchText.Contains(query.Machine!);
                machines = machines.Where(m => EF.Functions.Like(m.SearchText, pattern, SearchText.Escape));
            }
            if (byLocation) machines = machines.Where(m => m.Location == query.Location);
            if (query.TypeId is { } typeId) machines = machines.Where(m => m.TypeId == typeId);
            var ids = await machines.Select(m => m.Id).ToArrayAsync(ct);
            orders = orders.Where(w => ids.Contains(w.MachineId));
        }

        var byProduct = !string.IsNullOrWhiteSpace(query.Product);
        if (byProduct || query.CategoryId != null)
        {
            var products = db.Products.AsQueryable();
            if (byProduct)
            {
                var pattern = SearchText.Contains(query.Product!);
                products = products.Where(p => EF.Functions.Like(p.SearchText, pattern, SearchText.Escape));
            }
            if (query.CategoryId is { } categoryId) products = products.Where(p => p.CategoryId == categoryId);
            var ids = await products.Select(p => p.Id).ToArrayAsync(ct);
            orders = orders.Where(w => ids.Contains(w.ProductId));
        }

        if (string.IsNullOrWhiteSpace(query.Operator)) return orders;
        var name = SearchText.Contains(query.Operator);
        var operators = await db.Users.Where(u => EF.Functions.Like(u.SearchText, name, SearchText.Escape)).Select(u => (int?)u.Id).ToArrayAsync(ct);
        return orders.Where(w => operators.Contains(w.AssignedToId));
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
            Status = WorkOrderStatus.Pending,
            CreatedById = user.Id
        };
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.WorkOrders.Add(order);
        await db.SaveChangesAsync(ct); // numara burada oluşur
        Audit(AuditAction.Created, order, ("product", null, product.StockCode), ("target", null, order.TargetQuantity));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(order.Id, ct);
    }

    public Task<WorkOrderResponse> UpdateAsync(long id, UpdateWorkOrderRequest request, CancellationToken ct) =>
        ChangeAsync(id, (order, _) =>
        {
            EnsureOpen(order, "değiştirilemez");

            // Geciken işin notu değiştirilirken eski termin olduğu gibi kalabilir.
            if (request.DueDate != order.DueDate) EnsureNotPast(request.DueDate);

            var note = OptionalText.Clean(request.Note);
            Audit(AuditAction.Updated, order,
                ("priority", order.Priority, request.Priority), ("dueDate", order.DueDate, request.DueDate), ("note", order.Note, note));
            order.Priority = request.Priority;
            order.DueDate = request.DueDate;
            order.Note = note;
            return Task.CompletedTask;
        }, ct);

    private void EnsureNotPast(DateOnly? dueDate)
    {
        if (dueDate < clock.Today)
            throw new InvalidFieldException(nameof(UpdateWorkOrderRequest.DueDate), "Termin tarihi geçmişte olamaz.");
    }

    /// <summary>İşi başlatır veya duraklatıldığı yerden sürdürür.</summary>
    public Task<WorkOrderResponse> StartAsync(long id, CancellationToken ct) =>
        ChangeAsync(id, async (order, now) =>
        {
            if (order.Status != WorkOrderStatus.Pending)
                throw new ConflictException("Yalnızca bekleyen iş emirleri başlatılabilir.");

            // Makine de kilitlenir: kontrol ettikten sonra bakıma alınamaz, başka iş başlayamaz.
            var machine = (await db.LockMachineAsync(order.MachineId, ct))!;
            if (machine.Status != MachineStatus.Active)
                throw new ConflictException("Makine aktif değil. Pasif veya bakımdaki makinede iş emri başlatılamaz.");
            if (await db.RunningOrderIdAsync(machine.Id, ct) is { } runningId)
                throw new ConflictException($"Bu makinede zaten devam eden bir iş emri var (#{runningId}).");

            order.Status = WorkOrderStatus.InProgress;
            order.StartedAt ??= now;
            db.WorkOrderRuns.Add(new WorkOrderRun { WorkOrderId = id, MachineId = machine.Id, StartedAt = now });
            Audit(AuditAction.Started, order);
        }, ct);

    public Task<WorkOrderResponse> PauseAsync(long id, CancellationToken ct) =>
        ChangeAsync(id, async (order, now) =>
        {
            EnsureRunning(order, "duraklatılabilir");
            await db.PauseAsync(order, RunEndReason.Paused, now, ct);
            Audit(AuditAction.Paused, order);
        }, ct);

    /// <summary>İşi duraklatır ve makineyi arıza nedeniyle bakıma alır.</summary>
    public Task<WorkOrderResponse> ReportFaultAsync(long id, ReportFaultRequest request, CancellationToken ct) =>
        ChangeAsync(id, async (order, now) =>
        {
            EnsureRunning(order, "için arıza bildirilebilir");
            var machine = (await db.LockMachineAsync(order.MachineId, ct))!;
            var note = request.Note!.Trim();
            await db.PauseAsync(order, RunEndReason.Fault, now, ct);
            await db.SetMachineStatusAsync(machine, MachineStatus.Maintenance, StopCategory.Breakdown, note, now, ct);
            Audit(AuditAction.FaultReported, order, ("machine", null, machine.Code), ("note", null, note));
        }, ct);

    /// <summary>Hedefe ulaşmayacak işi, yapılan kadarıyla tamamlanmış sayar.</summary>
    public Task<WorkOrderResponse> ShortCloseAsync(long id, ShortCloseRequest request, CancellationToken ct) =>
        ChangeAsync(id, async (order, now) =>
        {
            EnsureOpen(order, "eksik kapatılamaz");
            if (order.ProducedQuantity == 0)
                throw new ConflictException("Hiç sağlam ürün çıkmayan iş eksik kapatılamaz, iptal edilmelidir.");

            order.ShortCloseReason = request.Reason!.Trim();
            order.Status = WorkOrderStatus.Completed;
            order.CompletedAt = now;
            await db.EndRunAsync(id, RunEndReason.ShortClosed, now, ct);
            Audit(AuditAction.ShortClosed, order,
                ("produced", null, $"{order.ProducedQuantity}/{order.TargetQuantity}"), ("reason", null, order.ShortCloseReason));
        }, ct);

    public Task<WorkOrderResponse> CancelAsync(long id, CancellationToken ct) =>
        ChangeAsync(id, async (order, now) =>
        {
            EnsureOpen(order, "iptal edilemez");
            order.Status = WorkOrderStatus.Cancelled;
            order.CancelledAt = now;
            await db.EndRunAsync(id, RunEndReason.Cancelled, now, ct);
            Audit(AuditAction.Cancelled, order);
        }, ct);

    public Task<WorkOrderResponse> AssignAsync(long id, AssignRequest request, CancellationToken ct) =>
        ChangeAsync(id, async (order, _) =>
        {
            EnsureOpen(order, "atanamaz");
            var previous = await db.Users.Where(u => u.Id == order.AssignedToId).Select(u => u.FullName).SingleOrDefaultAsync(ct);
            string? next = null;
            if (request.UserId is { } userId)
            {
                next = await db.Producers().Where(u => u.Id == userId).Select(u => u.FullName).SingleOrDefaultAsync(ct)
                    ?? throw new InvalidFieldException(nameof(request.UserId), "Seçilen kişi üretim yapabilen, açık bir hesap değil.");
            }
            if (order.AssignedToId == request.UserId) return;
            order.AssignedToId = request.UserId;
            Audit(AuditAction.Assigned, order, ("assignedTo", previous, next));
        }, ct);

    /// <returns>İş emrinin güncel hâli ve yeni kayıt oluşup oluşmadığı (tekrarlanan istekte false).</returns>
    public async Task<(WorkOrderResponse Order, bool Created)> AddProductionAsync(
        long id, AddProductionRequest request, CancellationToken ct)
    {
        var quantity = request.Quantity!.Value;
        var created = false;
        var response = await ChangeAsync(id, async (order, now) =>
        {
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
                    return;
                }
            }

            EnsureRunning(order, "için üretim girilebilir");
            var remaining = order.TargetQuantity - order.ProducedQuantity;
            if (quantity > remaining)
                throw new ConflictException($"Üretim miktarı hedefi aşıyor. En fazla {remaining} girilebilir.");

            created = true;
            var record = new ProductionRecord
            {
                WorkOrderId = id,
                Quantity = quantity,
                ScrapQuantity = request.ScrapQuantity,
                ScrapReason = request.ScrapQuantity > 0 ? request.ScrapReason : null,
                RecordedById = user.Id,
                OperatorName = user.Name,
                RecordedAt = now,
                RequestId = request.RequestId
            };
            await db.SetShiftAsync(record, ct);
            db.ProductionRecords.Add(record);
            await db.AddToSummaryAsync(order, record, 1, ct);

            // Fire hedefe sayılmaz: hedef kadar sağlam ürün çıkana dek iş sürer.
            order.ScrapQuantity += request.ScrapQuantity;
            order.ProducedQuantity += quantity;
            if (order.ProducedQuantity == order.TargetQuantity)
            {
                order.Status = WorkOrderStatus.Completed;
                order.CompletedAt = now;
                await db.EndRunAsync(id, RunEndReason.Completed, now, ct);
            }
        }, ct);
        return (response, created);
    }

    /// <summary>
    /// Yanlış girişi geri alır. Operatör kendi girişini 12 saat içinde, amir her girişi geri alabilir.
    /// Biten işin sağlam üretimi geri alınırsa iş duraklatılmış olarak yeniden açılır.
    /// </summary>
    public Task<WorkOrderResponse> VoidProductionAsync(long id, long recordId, CancellationToken ct) =>
        ChangeAsync(id, async (order, now) =>
        {
            var record = await db.ProductionRecords.SingleOrDefaultAsync(r => r.Id == recordId && r.WorkOrderId == id, ct)
                ?? throw new NotFoundException("Üretim kaydı bulunamadı.");

            if (record.VoidedAt is not null)
                throw new ConflictException("Bu üretim kaydı zaten geri alınmış.");
            if (order.Status == WorkOrderStatus.Cancelled)
                throw new ConflictException("İptal edilen işin üretim kaydı geri alınamaz.");
            if (!user.Can(Permission.VoidAny))
            {
                if (record.RecordedById != user.Id)
                    throw new ForbiddenException("Yalnızca kendi girişinizi geri alabilirsiniz. Vardiya amirinize başvurun.");
                if (order.Status == WorkOrderStatus.Completed)
                    throw new ForbiddenException("Tamamlanan işin kaydını yalnızca vardiya amiri geri alabilir.");
                if (record.RecordedAt < now - OwnVoidLimit)
                    throw new ForbiddenException("Üzerinden 12 saat geçen girişi yalnızca vardiya amiri geri alabilir.");
            }

            record.VoidedAt = now;
            await db.AddToSummaryAsync(order, record, -1, ct);
            order.ProducedQuantity -= record.Quantity;
            order.ScrapQuantity -= record.ScrapQuantity;
            if (order.Status == WorkOrderStatus.Completed && record.Quantity > 0)
            {
                order.Status = WorkOrderStatus.Pending;
                order.CompletedAt = null;
                order.ShortCloseReason = null;
            }
            Audit(AuditAction.ProductionVoided, order,
                ("quantity", record.Quantity, null), ("scrap", record.ScrapQuantity, null), ("operator", record.OperatorName, null));
        }, ct);

    public async Task<PagedResult<ProductionRecordResponse>> ListProductionAsync(
        long id, PageQuery query, CancellationToken ct)
    {
        var status = await db.WorkOrders.Where(w => w.Id == id).Select(w => (WorkOrderStatus?)w.Status).SingleOrDefaultAsync(ct)
            ?? throw NotFound();

        var (userId, limit) = (user.Id, DateTimeOffset.UtcNow - OwnVoidLimit);
        var canVoidAny = user.Can(Permission.VoidAny) && status != WorkOrderStatus.Cancelled;
        var canVoidOwn = user.Can(Permission.Produce) && status is WorkOrderStatus.InProgress or WorkOrderStatus.Pending;
        return await db.ProductionRecords
            .Where(r => r.WorkOrderId == id)
            .OrderByDescending(r => r.Id)
            .ToPagedResultAsync(query, r => new ProductionRecordResponse(
                r.Id, r.Quantity, r.ScrapQuantity, r.ScrapReason, r.OperatorName, r.RecordedAt, r.VoidedAt,
                r.VoidedAt == null && (canVoidAny || (canVoidOwn && r.RecordedById == userId && r.RecordedAt >= limit))), ct);
    }

    public async Task<PagedResult<WorkOrderRunResponse>> ListRunsAsync(long id, PageQuery query, CancellationToken ct)
    {
        if (!await db.WorkOrders.AnyAsync(w => w.Id == id, ct)) throw NotFound();
        return await db.WorkOrderRuns
            .Where(r => r.WorkOrderId == id)
            .OrderByDescending(r => r.Id)
            .ToPagedResultAsync(query, r => new WorkOrderRunResponse(r.Id, r.StartedAt, r.EndedAt, r.EndReason), ct);
    }

    /// <summary>İş emrini kilitler, değişikliği uygular ve hepsini tek transaction içinde kaydeder.</summary>
    private async Task<WorkOrderResponse> ChangeAsync(
        long id, Func<WorkOrder, DateTimeOffset, Task> change, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await db.LockWorkOrderAsync(id, ct) ?? throw NotFound();
        await change(order, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    private static void EnsureOpen(WorkOrder order, string action)
    {
        if (order.Status is not (WorkOrderStatus.Pending or WorkOrderStatus.InProgress))
            throw new ConflictException($"Tamamlanmış veya iptal edilmiş iş emri {action}.");
    }

    private static void EnsureRunning(WorkOrder order, string action)
    {
        if (order.Status != WorkOrderStatus.InProgress)
            throw new ConflictException($"Yalnızca devam eden iş emri {action}.");
    }

    private void Audit(AuditAction action, WorkOrder order, params (string, object?, object?)[] fields) =>
        audit.Add(action, AuditSubject.WorkOrder, order.Id, $"#{order.Id}", fields);

    private static NotFoundException NotFound() => new("İş emri bulunamadı.");
}
