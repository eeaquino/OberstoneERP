using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing.Entities;
using System.Text.Json;
namespace OberstoneERP.Modules.Manufacturing.Routing;

/// <summary>Frozen owner-source enumeration; never invokes operational release/bootstrap or queries a purchasing projection.</summary>
public sealed class RoutingFrozenReferenceExporter(IModuleStore<RoutingModule> store) : IFrozenReferenceExporter
{
    public string Owner=>"Manufacturing.Routing";
    public IReadOnlyCollection<Type> ContractTypes {get;}=[typeof(RoutingVersionChangedV1),typeof(RoutingVersionReleasedV1)];
    public async Task ExportAsync(FrozenExportRequest request,IFrozenReferenceWriter writer,CancellationToken cancellationToken)
    {
        if(request.Owner!=Owner||request.TenantId==Guid.Empty||request.OperationId==Guid.Empty||request.ExportId==Guid.Empty||request.GenerationId==Guid.Empty||request.ClaimNumber<=0||request.ChunkSize is <1 or >100)throw Unknown("Invalid bounded routing export request.");
        ArgumentNullException.ThrowIfNull(writer);Guid? cursor=null;
        while(true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var q=store.Query<RoutingHeader>().AsNoTracking().Where(x=>x.TenantId==request.TenantId);
            if(cursor is {} after)q=q.Where(x=>x.Id.CompareTo(after)>0);
            var page=await q.OrderBy(x=>x.Id).Take(request.ChunkSize).ToArrayAsync(cancellationToken);
            foreach(var row in page)
            {
                if(row.CompanyId==Guid.Empty||row.Id==Guid.Empty||row.RoutingFamilyId==Guid.Empty||row.ItemId==Guid.Empty||row.RevisionId==Guid.Empty||row.SiteId is null||row.SiteId==Guid.Empty||row.Version<=0||string.IsNullOrWhiteSpace(row.Code)||string.IsNullOrWhiteSpace(row.RoutingVersion)||!Enum.IsDefined(row.Status)||row.EffectiveFrom==default||row.EffectiveTo<=row.EffectiveFrom||row.MinimumLotSize<0||row.MaximumLotSize<=0||row.MaximumLotSize<row.MinimumLotSize)throw Unknown("Invalid canonical routing identity, scope/version or applicability.");
                var release=ReadRelease(row);
                await writer.WriteAsync(new RoutingVersionChangedV1{EventId=Guid.Empty,Timestamp=row.ModifiedAt!=default?row.ModifiedAt:row.CreatedAt,TenantId=row.TenantId,CompanyId=row.CompanyId,Id=row.Id,Version=row.Version,RoutingFamilyId=row.RoutingFamilyId,Code=row.Code,RoutingVersion=row.RoutingVersion,PartId=row.ItemId,RevisionId=row.RevisionId,SiteId=row.SiteId.Value,Status=row.Status.ToString(),IsActive=row.IsActive&&row.Status is not (RoutingStatus.Archived or RoutingStatus.Inactive),IsReleased=release!=null,SnapshotJson=release?.SnapshotJson,SourceEvidence=release?.SourceEvidence??[],EffectiveFrom=row.EffectiveFrom,EffectiveTo=row.EffectiveTo,MinimumLotSize=row.MinimumLotSize,MaximumLotSize=row.MaximumLotSize},$"routing/{row.Id:D}/eligibility",row.Version,cancellationToken);
                if(release!=null)await writer.WriteAsync(release,$"routing/{row.Id:D}/release",release.Version,cancellationToken);
            }
            if(page.Length<request.ChunkSize)return;cursor=page[^1].Id;
        }
    }
    private static RoutingVersionReleasedV1? ReadRelease(RoutingHeader row)
    {
        if(row.ReleasedSnapshotJson==null&&row.ReleasedEventJson==null&&!row.ApprovedAt.HasValue){if(row.Status==RoutingStatus.Active)throw Unknown("Active routing has no release source.");return null;}
        if(string.IsNullOrWhiteSpace(row.ReleasedSnapshotJson)||!row.ApprovedAt.HasValue)throw Unknown("Missing immutable routing snapshot.");
        try
        {
            using var document=JsonDocument.Parse(row.ReleasedSnapshotJson);
            var root=document.RootElement;
            if(root.GetProperty("SchemaVersion").GetInt32()!=1)throw Unknown("Unsupported routing snapshot schema.");
            var frozen=root.GetProperty("Routing").Deserialize<RoutingDto>()??throw Unknown("Missing frozen routing header.");
            var evidence=root.GetProperty("SourceEvidence").Deserialize<RoutingSourceEvidenceV1[]>()??throw Unknown("Missing routing evidence.");
            var quotes=root.GetProperty("SubcontractQuotes").Deserialize<RoutingSubcontractQuoteV1[]>()??throw Unknown("Missing frozen quote facet.");
            var ops=root.GetProperty("Operations").Deserialize<OperationDto[]>()??throw Unknown("Missing frozen operations.");
            if(frozen.Id!=row.Id||frozen.RoutingFamilyId!=row.RoutingFamilyId||frozen.Version<=0||frozen.Version>row.Version||frozen.Status!=nameof(RoutingStatus.Active)||frozen.Values.PartId!=row.ItemId||frozen.Values.RevisionId!=row.RevisionId||frozen.Values.SiteId!=row.SiteId||string.IsNullOrWhiteSpace(frozen.Values.Code)||string.IsNullOrWhiteSpace(frozen.Values.RoutingVersion)||frozen.Values.EffectiveFrom==default||frozen.Values.EffectiveTo<=frozen.Values.EffectiveFrom||frozen.Values.MaximumLotSize<=0||frozen.Values.MinimumLotSize<0||frozen.Values.MaximumLotSize<frozen.Values.MinimumLotSize||ops.Length==0||evidence.Length==0||evidence.Any(x=>x.Id==Guid.Empty||x.Version<=0||x.EventId==Guid.Empty||x.ObservedAt==default||string.IsNullOrWhiteSpace(x.Owner)||string.IsNullOrWhiteSpace(x.Kind)))throw Unknown("Invalid historical routing version/ownership/effectivity/evidence.");
            if(JsonSerializer.Serialize(ops)!=JsonSerializer.Serialize(frozen.Operations))throw Unknown("Frozen operation facets disagree.");
            if(ops.Any(x=>x.Id==Guid.Empty||x.StableOperationId==Guid.Empty||x.Version<=0||x.Values.WorkCenterId==Guid.Empty))throw Unknown("Invalid frozen operation pins.");
            foreach(var op in ops.Where(x=>x.Values.IsSubcontract))
            {
                var quote=quotes.SingleOrDefault(x=>x.OperationId==op.Id)??throw Unknown("Subcontract operation lacks exact approved quote.");
                if(quote.StableOperationId!=op.StableOperationId||quote.SupplierId==Guid.Empty||quote.SupplierServiceId!=op.Values.SupplierServiceId||quote.SupplierVersion<=0||quote.ServiceVersion<=0||quote.CurrencyId==Guid.Empty||quote.ServiceUomId==Guid.Empty||quote.UnitPrice<0||quote.ServiceQuantityPerOutputUnits<=0||quote.PricingBasis!="UnitService"||quote.EffectiveFrom==default||quote.EffectiveTo<=quote.EffectiveFrom)throw Unknown("Invalid frozen subcontract pricing/currency/UOM/source evidence.");
            }
            if(quotes.Length!=ops.Count(x=>x.Values.IsSubcontract))throw Unknown("Orphan frozen subcontract quotes.");
            var fact=row.ReleasedEventJson!=null?JsonSerializer.Deserialize<RoutingVersionReleasedV1>(row.ReleasedEventJson)??throw Unknown("Missing release envelope."):new RoutingVersionReleasedV1{EventId=Guid.Empty,Timestamp=new DateTimeOffset(DateTime.SpecifyKind(row.ApprovedAt.Value,DateTimeKind.Utc)),TenantId=row.TenantId,CompanyId=row.CompanyId,Id=row.Id,Version=frozen.Version,RoutingFamilyId=frozen.RoutingFamilyId,Code=frozen.Values.Code,RoutingVersion=frozen.Values.RoutingVersion,PartId=frozen.Values.PartId,RevisionId=frozen.Values.RevisionId,SiteId=frozen.Values.SiteId,EffectiveFrom=frozen.Values.EffectiveFrom,EffectiveTo=frozen.Values.EffectiveTo,MinimumLotSize=frozen.Values.MinimumLotSize,MaximumLotSize=frozen.Values.MaximumLotSize,SnapshotJson=row.ReleasedSnapshotJson,SourceEvidence=evidence};
            if(fact.TenantId!=row.TenantId||fact.CompanyId!=row.CompanyId||fact.Id!=frozen.Id||fact.Version!=frozen.Version||fact.RoutingFamilyId!=frozen.RoutingFamilyId||fact.PartId!=frozen.Values.PartId||fact.RevisionId!=frozen.Values.RevisionId||fact.SiteId!=frozen.Values.SiteId||fact.Code!=frozen.Values.Code||fact.RoutingVersion!=frozen.Values.RoutingVersion||fact.EffectiveFrom!=frozen.Values.EffectiveFrom||fact.EffectiveTo!=frozen.Values.EffectiveTo||fact.MinimumLotSize!=frozen.Values.MinimumLotSize||fact.MaximumLotSize!=frozen.Values.MaximumLotSize||fact.SnapshotJson!=row.ReleasedSnapshotJson||fact.SourceEvidence is null||!fact.SourceEvidence.SequenceEqual(evidence))throw Unknown("Release envelope differs from canonical frozen source.");
            return fact;
        }
        catch(Exception error)when(error is JsonException or KeyNotFoundException or InvalidOperationException && !error.Message.StartsWith("FrozenSourceUnknown:")){throw new InvalidOperationException("FrozenSourceUnknown: corrupt routing release snapshot.",error);}
    }
    private static InvalidOperationException Unknown(string message)=>new("FrozenSourceUnknown: "+message);
}
