using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Common;
using WorkOrders.Api.Contracts;
using WorkOrders.Api.Data;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Services;

public class MachineTypeService(AppDbContext db, AuditLog audit)
    : DefinitionService<MachineType>(db, audit, AuditSubject.MachineType, "Makine tipi", "makinede")
{
    protected override Expression<Func<MachineType, DefinitionResponse>> ToResponse =>
        t => new DefinitionResponse(t.Id, t.Name, Db.Machines.Count(m => m.TypeId == t.Id));

    protected override MachineType New(string name) => new() { Name = name };
}

public class ProductCategoryService(AppDbContext db, AuditLog audit)
    : DefinitionService<ProductCategory>(db, audit, AuditSubject.ProductCategory, "Kategori", "üründe")
{
    protected override Expression<Func<ProductCategory, DefinitionResponse>> ToResponse =>
        c => new DefinitionResponse(c.Id, c.Name, Db.Products.Count(p => p.CategoryId == c.Id));

    protected override ProductCategory New(string name) => new() { Name = name };
}

/// <summary>Makine tipleri ve ürün kategorileri aynı kurallarla yönetilir: ad benzersizdir, kullanılan kayıt silinemez.</summary>
public abstract class DefinitionService<T>(AppDbContext db, AuditLog audit, AuditSubject subject, string title, string usedIn)
    where T : Definition
{
    protected AppDbContext Db => db;
    protected abstract Expression<Func<T, DefinitionResponse>> ToResponse { get; }
    protected abstract T New(string name);

    public Task<List<DefinitionResponse>> ListAsync(CancellationToken ct) =>
        db.Set<T>().OrderBy(d => EF.Functions.Collate(d.Name, Sorting.TurkishCollation)).Select(ToResponse).ToListAsync(ct);

    public async Task<DefinitionResponse> CreateAsync(SaveDefinitionRequest request, CancellationToken ct)
    {
        var definition = New(request.Name!.Trim());
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Add(definition);
        await db.SaveChangesAsync(ct);
        audit.Add(AuditAction.Created, subject, definition.Id, definition.Name);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(definition.Id, ct);
    }

    public async Task<DefinitionResponse> RenameAsync(int id, SaveDefinitionRequest request, CancellationToken ct)
    {
        var definition = await FindAsync(id, ct);
        var before = definition.Name;
        definition.Name = request.Name!.Trim();
        audit.Add(AuditAction.Updated, subject, id, definition.Name, ("name", before, definition.Name));
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var definition = await FindAsync(id, ct);
        var usage = (await GetAsync(id, ct)).UsageCount;
        if (usage > 0) throw new ConflictException($"{title} silinemez: {usage} {usedIn} kullanılıyor.");

        // Tam bu sırada kullanıma alınırsa yabancı anahtar silmeyi durdurur.
        db.Remove(definition);
        audit.Add(AuditAction.Deleted, subject, id, definition.Name);
        await db.SaveChangesAsync(ct);
    }

    private Task<DefinitionResponse> GetAsync(int id, CancellationToken ct) =>
        db.Set<T>().Where(d => d.Id == id).Select(ToResponse).SingleAsync(ct);

    private async Task<T> FindAsync(int id, CancellationToken ct) =>
        await db.Set<T>().SingleOrDefaultAsync(d => d.Id == id, ct) ?? throw new NotFoundException($"{title} bulunamadı.");
}
