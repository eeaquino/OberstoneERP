using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed class ItemMethodReference : ProjectionEntity
{
    public Guid PartId { get; set; }
    public Guid? RevisionId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid MethodId { get; set; }
    public string Code { get; set; } = "";
    public string ProductionPolicy { get; set; } = "";
    public long ReleaseSourceVersion { get; set; }
    public long ReadinessSourceVersion { get; set; }
    public long RetirementSourceVersion { get; set; }
    public DateTimeOffset? ReleaseSourceTimestamp { get; set; }
    public DateTimeOffset? ReadinessSourceTimestamp { get; set; }
    public DateTimeOffset? RetirementSourceTimestamp { get; set; }
    public DateTimeOffset? ReleaseObservedAt { get; set; }
    public DateTimeOffset? ReadinessObservedAt { get; set; }
    public DateTimeOffset? RetirementObservedAt { get; set; }
    public bool HasReleasedSnapshot { get; set; }
    public bool IsRetired { get; set; }
    public bool IsReady { get; set; }
    public bool IsDefault { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public decimal MinimumQuantity { get; set; }
    public decimal? MaximumQuantity { get; set; }
    public Guid BomVersionId { get; set; }
    public long BomSourceVersion { get; set; }
    public Guid? RoutingVersionId { get; set; }
    public long RoutingSourceVersion { get; set; }
    public Guid OutputUomId { get; set; }
    public decimal OutputBaseQuantity { get; set; }
    public decimal OutputToPartBaseFactor { get; set; }
    public long ReleasedPartSourceVersion { get; set; }
    public long ReleasedRevisionSourceVersion { get; set; }
    public long ReadyPartSourceVersion { get; set; }
    public long ReadyRevisionSourceVersion { get; set; }
    public string ReadinessEvidenceJson { get; set; } = "[]";
    public string IssueCodes { get; set; } = "";
}
public sealed class ItemsMethodReleasedHandler(IModuleStore<InventoryItemsModule> store, IProjectionExecutionContext? execution = null):IIntegrationEventHandler<ManufacturingMethodReleasedV1>
{
    public Task HandleAsync(ManufacturingMethodReleasedV1 m,CancellationToken ct=default)=>ItemMethodReferenceWriter.Upsert(store,m,"Release",m.PartId,m.RevisionId,m.SiteId,r=>
    {
        r.HasReleasedSnapshot=true;r.OutputUomId=m.OutputUomId;r.OutputBaseQuantity=m.OutputBaseQuantity;r.OutputToPartBaseFactor=m.OutputToPartBaseFactor;r.ReleasedPartSourceVersion=m.PartSourceVersion;r.ReleasedRevisionSourceVersion=m.RevisionSourceVersion;r.MethodId=m.MethodId;r.Code=m.Code;r.ProductionPolicy=m.ProductionPolicy;r.IsDefault=m.IsDefault;r.EffectiveFrom=m.EffectiveFrom;r.EffectiveTo=m.EffectiveTo;r.MinimumQuantity=m.MinimumQuantity;r.MaximumQuantity=m.MaximumQuantity;r.BomVersionId=m.BomVersionId;r.BomSourceVersion=m.BomSourceVersion;r.RoutingVersionId=m.RoutingVersionId;r.RoutingSourceVersion=m.RoutingSourceVersion;r.ReleaseObservedAt=DateTimeOffset.UtcNow;
    },ct,execution);
}
public sealed class ItemsMethodRetiredHandler(IModuleStore<InventoryItemsModule> store, IProjectionExecutionContext? execution = null):IIntegrationEventHandler<ManufacturingMethodObsoletedV1>
{
    public Task HandleAsync(ManufacturingMethodObsoletedV1 m,CancellationToken ct=default)=>ItemMethodReferenceWriter.Upsert(store,m,"Retirement",m.PartId,m.RevisionId,null,r=>{r.IsRetired=true;r.IsActive=false;r.RetirementObservedAt=DateTimeOffset.UtcNow;},ct,execution);
}
internal static class ItemMethodReferenceWriter
{
    private static void ValidateCanonicalRelease(ManufacturingMethodReleasedV1 m)
    {
        // A seal authenticates a payload, but does not turn an incomplete legacy release into executable economics.
        if(m.MethodId==Guid.Empty||m.BomVersionId==Guid.Empty||m.BomSourceVersion<=0||m.PartSourceVersion<=0||
            m.OutputUomId==Guid.Empty||m.OutputBaseQuantity<=0||m.OutputToPartBaseFactor<=0||
            m.RevisionId.HasValue&&(m.RevisionId==Guid.Empty||m.RevisionSourceVersion<=0)||
            !m.RevisionId.HasValue&&m.RevisionSourceVersion!=0||
            m.RoutingVersionId.HasValue&&(m.RoutingVersionId==Guid.Empty||m.RoutingSourceVersion<=0)||
            !m.RoutingVersionId.HasValue&&m.RoutingSourceVersion!=0||
            m.SiteId==Guid.Empty||m.EffectiveFrom==default||m.EffectiveTo.HasValue&&m.EffectiveTo<=m.EffectiveFrom||
            m.MinimumQuantity<0||m.MaximumQuantity.HasValue&&m.MaximumQuantity<=m.MinimumQuantity||
            m.ProductionPolicy is not ("Manufactured" or "Subcontract" or "Phantom")||
            m.ProductionPolicy!="Phantom"&&!m.RoutingVersionId.HasValue||string.IsNullOrWhiteSpace(m.Code))
            throw new InvalidOperationException("A canonical equal-version method release must retain complete original economics and source bindings.");
    }

    internal static Task Upsert(IModuleStore<InventoryItemsModule> store,EngineeringEventV1 m,string effect,Guid partId,Guid? revisionId,Guid? siteId,Action<ItemMethodReference> apply,CancellationToken ct,IProjectionExecutionContext? execution = null)
    {
        if(m.TenantId==Guid.Empty||m.CompanyId==Guid.Empty||m.Id==Guid.Empty||m.EventId==Guid.Empty||m.Version<=0||partId==Guid.Empty)throw new ArgumentException("Invalid method reference identity/scope/version.");
        var scope=ItemProjectionExecution.RequireWritable(execution,m.TenantId,m.CompanyId);
        return store.WriteAsync(async token=>
        {
            var row=store.Query<ItemMethodReference>().SingleOrDefault(x=>x.Id==m.Id&&x.TenantId==m.TenantId&&x.CompanyId==m.CompanyId&&(scope==null||x.GenerationId==scope.GenerationId));
            if(row!=null&&(row.TenantId!=m.TenantId||row.CompanyId!=m.CompanyId||row.PartId!=partId))throw new InvalidOperationException("Method version cannot change scope or part identity.");
            if(row!=null)
            {
                var source=effect switch{"Release"=>row.ReleaseSourceVersion,"Readiness"=>row.ReadinessSourceVersion,_=>row.RetirementSourceVersion};
                if(source>m.Version)return false;
                var equalCorrection=source==m.Version&&ProjectionSourceGuards.AllowEqualVersionCorrection(execution,"Inventory.Items",m);
                if(source==m.Version&&!equalCorrection)return false;
                if(equalCorrection&&effect=="Release")ValidateCanonicalRelease((ManufacturingMethodReleasedV1)m);
                if(effect=="Release"&&row.HasReleasedSnapshot&&!equalCorrection)throw new InvalidOperationException("A released method snapshot is immutable; a new method version is required.");
                if(effect is "Release" or "Readiness" && row.ReleaseSourceVersion>0 && (row.RevisionId!=revisionId||row.SiteId!=siteId))throw new InvalidOperationException("Released method bindings are immutable.");
            }
            if(row==null){row=new ItemMethodReference{Id=m.Id,GenerationId=scope?.GenerationId??ProjectionGenerations.Legacy,TenantId=m.TenantId,CompanyId=m.CompanyId,PartId=partId,RevisionId=revisionId,SiteId=siteId,CreatedAt=DateTimeOffset.UtcNow,ModifiedAt=DateTimeOffset.UtcNow};store.Add(row);}else row.Version++;
            if(effect!="Retirement"&&!row.HasReleasedSnapshot){row.RevisionId=revisionId;row.SiteId=siteId;}
            apply(row);if(effect=="Release"){row.ReleaseSourceVersion=m.Version;row.ReleaseSourceTimestamp=m.Timestamp;}else if(effect=="Readiness"){row.ReadinessSourceVersion=m.Version;row.ReadinessSourceTimestamp=m.Timestamp;}else{row.RetirementSourceVersion=m.Version;row.RetirementSourceTimestamp=m.Timestamp;}
            // An obsolete version cannot be resurrected by delayed release/readiness delivery.
            if(row.IsRetired||row.RetirementSourceVersion>0){row.IsRetired=true;row.IsActive=false;}row.ModifiedAt=DateTimeOffset.UtcNow;await store.SaveChangesAsync(token);return true;
        },ct);
    }
}

