using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Entities;
using System.Text.Json;

namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials;

/// <summary>Authoritative owner reads only; coordinator supplies its frozen transaction and trusted tenant-wide store scope.</summary>
public sealed class BomFrozenReferenceExporter(IModuleStore<BillOfMaterialsModule> store) : IFrozenReferenceExporter
{
    public string Owner => "Manufacturing.BillOfMaterials";
    public IReadOnlyCollection<Type> ContractTypes { get; } = [typeof(BomVersionChangedV1), typeof(BomVersionReleasedV1)];
    public async Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken cancellationToken)
    {
        if (request.Owner != Owner || request.TenantId == Guid.Empty || request.ExportId == Guid.Empty || request.OperationId == Guid.Empty || request.GenerationId == Guid.Empty || request.ClaimNumber <= 0 || request.ChunkSize is < 1 or > 100)
            throw new InvalidOperationException("Invalid bounded BOM frozen export request.");
        ArgumentNullException.ThrowIfNull(writer);
        Guid? cursor = null;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var query = store.Query<BillOfMaterial>().AsNoTracking().Where(x => x.TenantId == request.TenantId);
            if (cursor is { } after) query = query.Where(x => x.Id.CompareTo(after) > 0);
            var page = await query.OrderBy(x => x.Id).Take(request.ChunkSize).ToArrayAsync(cancellationToken);
            foreach (var row in page)
            {
                Validate(row, request.TenantId);
                var release = ReadRelease(row);
                await writer.WriteAsync(new BomVersionChangedV1
                {
                    Timestamp=new DateTimeOffset(DateTime.SpecifyKind(row.ModifiedAt??row.CreatedAt,DateTimeKind.Utc)),TenantId=row.TenantId,CompanyId=row.CompanyId,Id=row.Id,Version=row.Version,BomFamilyId=row.BomFamilyId,
                    PartId=row.AssemblyItemId,PartRevisionId=row.PartRevisionId,SiteId=row.SiteId,VersionLabel=row.VersionLabel,
                    EffectiveFrom=row.EffectiveFrom,EffectiveTo=row.EffectiveTo,Status=row.Status.ToString(),IsActive=row.IsActive&&!row.IsDeleted&&row.Status is not (BOMStatus.Archived or BOMStatus.Inactive)
                }, $"bom/{row.Id:D}/eligibility", row.Version, cancellationToken);
                if (release is not null) await writer.WriteAsync(release, $"bom/{row.Id:D}/release", release.Version, cancellationToken);
            }
            if (page.Length < request.ChunkSize) return;
            cursor=page[^1].Id;
        }
    }
    private static void Validate(BillOfMaterial row, Guid tenant)
    {
        if(row.TenantId!=tenant||row.CompanyId==Guid.Empty||row.Id==Guid.Empty||row.BomFamilyId==Guid.Empty||row.AssemblyItemId==Guid.Empty||row.Version<=0||string.IsNullOrWhiteSpace(row.Code)||string.IsNullOrWhiteSpace(row.VersionLabel)||!Enum.IsDefined(row.Status)||row.EffectiveFrom==default||row.EffectiveTo<=row.EffectiveFrom)
            throw Unknown("Invalid canonical BOM master identity, scope, version or applicability.");
    }
    private static BomVersionReleasedV1? ReadRelease(BillOfMaterial row)
    {
        var hasRelease=row.ReleasedAt.HasValue||row.ApprovedAt.HasValue||row.ReleasedSnapshotJson!=null||row.ReleasedEventJson!=null||row.ReleasedSourceVersion.HasValue;
        if(!hasRelease) { if(row.Status==BOMStatus.Active) throw Unknown("Active BOM lacks genuine release history."); return null; }
        if(string.IsNullOrWhiteSpace(row.ReleasedSnapshotJson)||string.IsNullOrWhiteSpace(row.ReleasedSourceVersionsJson)||string.IsNullOrWhiteSpace(row.ReleasedEventJson)||row.ReleasedSourceVersion is null or <=0)
            throw Unknown("Released BOM lacks canonical historical release version/envelope; reviewed backfill is required.");
        try
        {
            var fact=JsonSerializer.Deserialize<BomVersionReleasedV1>(row.ReleasedEventJson)??throw Unknown("Missing release envelope.");
            var snap=JsonSerializer.Deserialize<BomSnapshotV1>(row.ReleasedSnapshotJson)??throw Unknown("Missing executable snapshot.");
            var pins=JsonSerializer.Deserialize<BomSourceVersionV1[]>(row.ReleasedSourceVersionsJson)??throw Unknown("Missing captured evidence.");
            if(fact.TenantId!=row.TenantId||fact.CompanyId!=row.CompanyId||fact.Id!=row.Id||fact.BomFamilyId!=row.BomFamilyId||fact.PartId!=row.AssemblyItemId||fact.PartRevisionId!=row.PartRevisionId||fact.SiteId!=row.SiteId||fact.Version!=row.ReleasedSourceVersion||fact.Version>row.Version||fact.Version<=0||fact.EventId==Guid.Empty||fact.Timestamp==default||fact.SnapshotJson!=row.ReleasedSnapshotJson||fact.SourceVersions is null||!fact.SourceVersions.SequenceEqual(pins)) throw Unknown("Release envelope ownership/version/payload differs from saved source.");
            if(snap.Id!=fact.Id||snap.BomFamilyId!=fact.BomFamilyId||snap.PartId!=fact.PartId||snap.PartRevisionId!=fact.PartRevisionId||snap.SiteId!=fact.SiteId||snap.VersionLabel!=fact.VersionLabel||string.IsNullOrWhiteSpace(snap.Code)||snap.EffectiveFrom!=fact.EffectiveFrom||snap.EffectiveTo!=fact.EffectiveTo||snap.EffectiveFrom==default||snap.EffectiveTo<=snap.EffectiveFrom||snap.BaseQuantity<=0||snap.BaseUomId==Guid.Empty||snap.YieldPercentage<=0||snap.Components is null||snap.Components.Count==0||pins.Length==0||pins.Any(x=>x.Id==Guid.Empty||x.Version<=0||string.IsNullOrWhiteSpace(x.Kind))) throw Unknown("Invalid executable BOM identity, output or source evidence.");
            if(snap.Components.Any(x=>x.Id==Guid.Empty||x.PartId==Guid.Empty||x.UomId==Guid.Empty||x.Quantity<=0||x.Alternatives is null||x.SubAssemblyUomFactor<=0))throw Unknown("Corrupt executable BOM components.");
            return fact;
        }
        catch(JsonException error){throw new InvalidOperationException("FrozenSourceUnknown: corrupt saved BOM release JSON.",error);}
    }
    private static InvalidOperationException Unknown(string reason)=>new("FrozenSourceUnknown: "+reason);
}
