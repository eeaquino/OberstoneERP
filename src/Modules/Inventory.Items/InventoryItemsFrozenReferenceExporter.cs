using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Items.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items;

/// <summary>Direct authoritative source reads; infrastructure owns the frozen transaction and fact identity.</summary>
public sealed class InventoryItemsFrozenReferenceExporter(IModuleStore<InventoryItemsModule> store) : IFrozenReferenceExporter
{
    public string Owner => "Inventory.Items";
    public IReadOnlyCollection<Type> ContractTypes { get; } = Array.AsReadOnly(new[] { typeof(PartChangedV1), typeof(RevisionReferenceChangedV1), typeof(ItemGroupChangedV1), typeof(ProductFamilyChangedV1) });

    public async Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request); ArgumentNullException.ThrowIfNull(writer);
        if (request.Owner != Owner || request.OperationId == Guid.Empty || request.ExportId == Guid.Empty || request.TenantId == Guid.Empty ||
            request.GenerationId == Guid.Empty || request.ClaimNumber <= 0 || request.ChunkSize is < 1 or > 100)
            throw new ApiException(422, "InvalidFrozenExport", "A trusted Inventory.Items frozen identity and chunk size 1..100 are required.");
        await Page(store.Query<Item>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, ct);
        await Page(store.Query<ItemRevision>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, ct);
        await Page(store.Query<ItemGroup>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, ct);
        await Page(store.Query<ProductFamily>().IgnoreQueryFilters().Where(x => x.TenantId == request.TenantId), request, writer, ct);
    }

    private async Task Page<T>(IQueryable<T> source, FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct) where T : class
    {
        Guid? after = null;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var query = source.AsNoTracking();
            if (after is Guid cursor) query = query.Where(x => EF.Property<Guid>(x, "Id").CompareTo(cursor) > 0);
            var rows = await query.OrderBy(x => EF.Property<Guid>(x, "Id")).Take(request.ChunkSize).ToListAsync(ct);
            foreach (var row in rows)
            {
                var fact = await Snapshot(row, ct);
                if (fact.Id == Guid.Empty || fact.CompanyId == Guid.Empty || fact.TenantId != request.TenantId || fact.Version <= 0 || fact.Timestamp <= DateTimeOffset.MinValue)
                    throw new InvalidOperationException("Authoritative item identity, source version and audit timestamp must be known before frozen export.");
                // Root writer installs FrozenReferenceIdentity.EventId; owner never invents readiness or publishes.
                await writer.WriteAsync(fact, $"{typeof(T).Name}/{fact.CompanyId:N}/{fact.Id:N}", fact.Version, ct);
            }
            if (rows.Count < request.ChunkSize) break;
            after = rows[^1] switch { BaseEntity e => e.Id, SetupEntity e => e.Id, _ => throw new InvalidOperationException("Unknown owned source.") };
        }
    }

    private async Task<ItemSnapshotV1> Snapshot<T>(T row, CancellationToken ct) where T : class
    {
        ItemSnapshotV1 fact;
        DateTimeOffset stamp;
        switch (row)
        {
            case Item p:
                stamp = Audit(p);
                fact = new PartChangedV1 { TenantId=p.TenantId, CompanyId=p.CompanyId, Id=p.Id, Version=p.Version, PartNumber=p.ItemNumber, Name=p.Name,
                    ItemGroupId=p.ItemGroupId, ProductFamilyId=p.ProductFamilyId, ItemType=p.ItemType.ToString(), ProductType=p.ProductType.ToString(),
                    SetupStatus=p.SetupStatus.ToString(), LifecycleStatus=p.LifecycleStatus.ToString(), LifecycleEffectiveDate=p.LifecycleEffectiveDate.HasValue?DateOnly.FromDateTime(p.LifecycleEffectiveDate.Value):null,
                    LifecycleChangeReason=p.LifecycleChangeReason, BaseUomId=p.BaseUomId, PurchaseUomId=p.PurchaseUomId, SalesUomId=p.SalesUomId, ProductionUomId=p.ProductionUomId,
                    RevisionControl=p.RevisionControl.ToString(), SerialTracking=p.SerialTracking.ToString(), LotTracking=p.LotTracking.ToString(), Capabilities=PartSetupService.Capabilities(p),
                    IsActive=p.SetupStatus!=PartSetupStatus.Archived&&!p.IsDeleted }; break;
            case ItemRevision r:
                stamp = Audit(r);
                var parent = await store.Query<Item>().IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==r.TenantId&&x.CompanyId==r.CompanyId&&x.Id==r.ItemId,ct);
                if (parent is null || parent.Version <= 0) throw new InvalidOperationException("Revision parent authoritative source version is unknown.");
                fact = new RevisionReferenceChangedV1 { TenantId=r.TenantId, CompanyId=r.CompanyId, Id=r.Id, Version=r.Version, PartId=r.ItemId, PartVersion=parent.Version,
                    RevisionCode=r.RevisionCode, Status=r.Status.ToString(), Specification=r.ChangeDescription, EffectiveFrom=r.EffectiveFrom, EffectiveTo=r.EffectiveTo,
                    IsDefault=r.IsDefault, ApprovedBy=r.ApprovedBy, ApprovedAt=r.ApprovedAt.HasValue?new DateTimeOffset(DateTime.SpecifyKind(r.ApprovedAt.Value,DateTimeKind.Utc)):null,
                    ClonedFromRevisionId=r.ClonedFromRevisionId, IsActive=r.Status!=RevisionStatus.Obsolete&&!r.IsDeleted }; break;
            case ItemGroup g:
                stamp = Audit(g);
                fact = new ItemGroupChangedV1 { TenantId=g.TenantId, CompanyId=g.CompanyId, Id=g.Id, Version=g.Version, Code=g.Code, Name=g.Name, ParentItemGroupId=g.ParentItemGroupId, IsActive=g.IsActive&&!g.IsDeleted }; break;
            case ProductFamily f:
                stamp = f.ModifiedAt;
                fact = new ProductFamilyChangedV1 { TenantId=f.TenantId, CompanyId=f.CompanyId, Id=f.Id, Version=f.Version, Code=f.Code, Name=f.Name, IsActive=f.IsActive }; break;
            default: throw new InvalidOperationException("Source is outside the closed Inventory.Items manifest.");
        }
        return fact with { EventId=Guid.Empty, Timestamp=stamp };
    }
    private static DateTimeOffset Audit(BaseEntity source) => new(DateTime.SpecifyKind(source.DeletedAt??source.ModifiedAt??source.CreatedAt,DateTimeKind.Utc));
}
