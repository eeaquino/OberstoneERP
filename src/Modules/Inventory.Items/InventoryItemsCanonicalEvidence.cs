using System.Security.Cryptography;
using System.Text.Json;
using Anoi.ModuleMessenger.Contracts;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Finance.ItemAccounting.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Costing.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Inventory.Items;

/// <summary>Independent source recipe. No store, handler, receipt, old cache or observed projection is consulted.</summary>
public sealed class InventoryItemsExpectedProjectionBuilder(IFrozenProjectionFactReader facts) : IOwnerExpectedProjectionBuilder
{
    public IReadOnlyList<ProjectionSourceContract> SourceContracts => Sources;
    public string Owner => "Inventory.Items";
    public static IReadOnlyList<ProjectionSourceContract> Sources { get; } = Array.AsReadOnly(new[] {
        new ProjectionSourceContract("Finance.Common",typeof(ScopeReferenceChangedV1).FullName!,"Scope"),
        new ProjectionSourceContract("Finance.Common",typeof(BootstrapReferenceChangedV1).FullName!,"Bootstrap"),
        new ProjectionSourceContract("Inventory.Common",typeof(InventoryReferenceChangedV1).FullName!,"Inventory"),
        new ProjectionSourceContract("Finance.ItemAccounting",typeof(PartAccountingReadinessChangedV1).FullName!,"AccountingReadiness"),
        new ProjectionSourceContract("Inventory.Costing",typeof(CostReadinessChangedV1).FullName!,"CostReadiness"),
        new ProjectionSourceContract("Manufacturing.Engineering",typeof(MethodReadinessChangedV1).FullName!,"MethodReadiness"),
        new ProjectionSourceContract("Manufacturing.Engineering",typeof(ManufacturingMethodReleasedV1).FullName!,"MethodRelease"),
        new ProjectionSourceContract("Manufacturing.Engineering",typeof(ManufacturingMethodObsoletedV1).FullName!,"MethodRetirement") });

    public async Task<CanonicalProjectionEvidence> BuildAsync(ProjectionFactDataset dataset,CancellationToken ct=default)
    {
        dataset.Validate();ct.ThrowIfCancellationRequested();
        if(dataset.Binding.ConsumerOwner!=Owner||dataset.Sources.Count!=Sources.Count||!dataset.Sources.OrderBy(x=>x.SourceAlias,StringComparer.Ordinal).SequenceEqual(Sources.OrderBy(x=>x.SourceAlias,StringComparer.Ordinal)))
            throw new InvalidOperationException("Inventory.Items requires its exact closed eight-contract publisher manifest.");
        var inputs=new List<Input>();
        await Read<ScopeReferenceChangedV1>("Scope");await Read<BootstrapReferenceChangedV1>("Bootstrap");await Read<InventoryReferenceChangedV1>("Inventory");
        await Read<PartAccountingReadinessChangedV1>("AccountingReadiness",true);await Read<CostReadinessChangedV1>("CostReadiness",true);
        await Read<MethodReadinessChangedV1>("MethodReadiness",true);await Read<ManufacturingMethodReleasedV1>("MethodRelease");await Read<ManufacturingMethodObsoletedV1>("MethodRetirement");
        var states=new Dictionary<(string Kind,Guid Company,Guid Id),State>();
        foreach(var input in inputs.OrderBy(x=>x.Origin).ThenBy(x=>x.Position).ThenBy(x=>x.Alias,StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();var m=input.Fact;var company=Property<Guid>(m,"CompanyId");var id=Property<Guid>(m,"Id");var version=Property<long>(m,"Version");
            if(m.EventId==Guid.Empty||Property<Guid>(m,"TenantId")!=dataset.Binding.TenantId||id==Guid.Empty||version<1||m.Timestamp==default)throw new InvalidOperationException("Publisher identity/source audit does not bind to Items dataset.");
            if(m is PartAccountingReadinessChangedV1 a&&(a.SiteId.HasValue||a.WarehouseId.HasValue)||m is CostReadinessChangedV1 c&&(c.SiteId.HasValue||c.WarehouseId.HasValue))continue;
            var method=m is EngineeringEventV1;var kind=method?"Method":"Reference";var facet=method?input.Alias:"Source";
            if(company==Guid.Empty&&(method||m is not BootstrapReferenceChangedV1&&m is not InventoryReferenceChangedV1 {Kind:"Uom" or "Conversion"}))throw new InvalidOperationException("Invalid publisher company scope.");
            var key=(kind,company,id);if(!states.TryGetValue(key,out var state)){state=new(kind=="Method"?ItemsCanonicalFields.Method():ItemsCanonicalFields.Reference());states.Add(key,state);}
            var incoming=Snapshot(m);var fingerprint=ItemsCanonicalFields.Json(incoming);
            var equal=false;
            if(state.Clocks.TryGetValue(facet,out var old))
            {
                if(version<old.Version)continue;
                if(version==old.Version)
                {
                    equal=true;var same=old.Timestamp==m.Timestamp&&old.Fingerprint==fingerprint;
                    if(!same&&input.Origin<=old.Origin)throw new InvalidOperationException("Conflicting same-version source facet.");
                    if(input.Origin==ProjectionFactOrigin.PostFreezeDelta){if(!same)throw new InvalidOperationException("Unsealed equal delta conflict.");continue;}
                }
            }
            if(method)
            {
                var part=Property<Guid>(m,"PartId");if(part==Guid.Empty)throw new InvalidOperationException("Unknown method part binding.");
                if(state.Clocks.Count>0&&(Guid)state.Fields["PartId"]! !=part)throw new InvalidOperationException("Method part binding cannot change.");
                if(m is ManufacturingMethodReleasedV1 release)
                {
                    ValidateRelease(release);
                    if(state.Clocks.ContainsKey("MethodRelease")&&!equal)throw new InvalidOperationException("Released method economics are immutable.");
                }
                if(m is ManufacturingMethodReleasedV1 or MethodReadinessChangedV1)
                {
                    var revision=Property<Guid?>(m,"RevisionId");var site=Property<Guid?>(m,"SiteId");
                    if(state.Clocks.ContainsKey("MethodRelease")&&(!Equals(state.Fields["RevisionId"],revision)||!Equals(state.Fields["SiteId"],site)))throw new InvalidOperationException("Released revision/site binding cannot move.");
                    if(!state.Clocks.ContainsKey("MethodRelease")){state.Fields["RevisionId"]=revision;state.Fields["SiteId"]=site;}
                }
            }
            else if(state.Clocks.Count>0&&!Equals(state.Fields["Kind"],incoming["Kind"]))throw new InvalidOperationException("Reference facet identity cannot change.");
            foreach(var pair in incoming)state.Fields[pair.Key]=pair.Value;
            state.Clocks[facet]=new(version,m.Timestamp,input.Origin,fingerprint);
            if(method)
            {
                var clock=facet switch{"MethodRelease"=>"Release","MethodReadiness"=>"Readiness",_=>"Retirement"};state.Fields[clock+"SourceVersion"]=version;state.Fields[clock+"SourceTimestamp"]=m.Timestamp;
                if(state.Clocks.ContainsKey("MethodRetirement")){state.Fields["IsRetired"]=true;state.Fields["IsActive"]=false;}
            }
        }
        return ProjectionCanonicalEvidence.Summarize(dataset.Binding,states.Select(pair=>{
            var clock=pair.Value.Clocks.Values.OrderBy(x=>x.Version).ThenBy(x=>x.Timestamp).Last();
            return new CanonicalProjectionRow(new(Owner,pair.Key.Kind,dataset.Binding.TenantId,pair.Key.Company,pair.Key.Id),clock.Version,clock.Timestamp,ItemsCanonicalFields.Json(pair.Value.Fields));}),ct);

        async Task Read<T>(string alias,bool derived=false)where T:class,IIntegrationEvent
        {
            var phase=ProjectionFactOrigin.AuthoritativeFrozen;long position=-1;
            await foreach(var entry in facts.ReadAsync<T>(dataset,ct).WithCancellation(ct))
            {
                ct.ThrowIfCancellationRequested();
                if(!Enum.IsDefined(entry.Origin)||entry.Origin<phase||entry.SourceAlias!=alias||entry.Position<0||entry.Origin==phase&&entry.Position<=position||
                    (entry.Origin==ProjectionFactOrigin.PostFreezeDelta?entry.SealId!=Guid.Empty||entry.Position<=dataset.FrozenHead||entry.Position>dataset.Binding.Head:entry.SealId==Guid.Empty)||
                    derived&&entry.Origin==ProjectionFactOrigin.AuthoritativeFrozen||!RebuildProofs.IsDigest(entry.PayloadDigest)||entry.PayloadDigest!=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(entry.Fact))))
                    throw new InvalidOperationException("Unsealed, raw-old-readiness, unordered, unbounded or conflicting source evidence.");
                phase=entry.Origin;position=entry.Position;inputs.Add(new(entry.Fact,entry.Origin,entry.Position,alias));
            }
        }
    }
    private sealed record Input(IIntegrationEvent Fact,ProjectionFactOrigin Origin,long Position,string Alias);
    private sealed record Clock(long Version,DateTimeOffset Timestamp,ProjectionFactOrigin Origin,string Fingerprint);
    private sealed class State(Dictionary<string,object?> fields){internal Dictionary<string,object?> Fields=fields;internal Dictionary<string,Clock> Clocks=[];}
    private static T Property<T>(object value,string name)=>(T)value.GetType().GetProperty(name)!.GetValue(value)!;
    private static Dictionary<string,object?> Snapshot(IIntegrationEvent m)=>m switch
    {
        ScopeReferenceChangedV1 x=>new(){["Kind"]=x.Kind,["Code"]=x.Code,["Name"]=x.Name,["IsActive"]=x.IsActive&&!x.IsDeleted,["ParentId"]=x.Kind=="Site"?x.CompanyId:null,["CurrencyId"]=x.CurrencyId},
        BootstrapReferenceChangedV1 x when x.Kind is "Currency" or "Tenant"&&x.CompanyId==Guid.Empty=>new(){["Kind"]=x.Kind,["Code"]=x.Code,["Name"]=x.Name,["IsActive"]=x.IsActive&&!x.IsDeleted,["DecimalPlaces"]=x.DecimalPlaces},
        InventoryReferenceChangedV1 x=>new(){["Kind"]=x.Kind,["Code"]=x.Code,["Name"]=x.Name,["IsActive"]=x.IsActive&&!x.IsDeleted,["ParentId"]=x.WarehouseId??x.SiteId,["SiteId"]=x.SiteId,["FromUomId"]=x.TargetUomId,["ToUomId"]=x.BaseUomId,["PartId"]=x.ItemId,["Factor"]=x.ConversionFactor>0?1m/x.ConversionFactor:null,["UomClass"]=x.UomClass,["DecimalPlaces"]=x.DecimalPlaces,["BinType"]=x.BinType,["MaxItemQuantity"]=x.MaxItemQuantity},
        PartAccountingReadinessChangedV1 x=>new(){["Kind"]="Accounting",["IsActive"]=true,["IsReady"]=x.IsReady,["PartSourceVersion"]=x.PartSourceVersion,["PartTypeSourceVersion"]=x.PartTypeSourceVersion,["Code"]=x.ItemType??"",["Name"]=x.ProductType??"",["CompanySourceVersion"]=x.CompanySourceVersion,["CurrencyId"]=x.BaseCurrencyId,["CurrencySourceVersion"]=x.BaseCurrencySourceVersion,["RequiredRolesJson"]=JsonSerializer.Serialize(x.RequiredRoles),["EffectiveFrom"]=x.EffectiveDate,["EffectiveTo"]=x.EffectiveDate.AddDays(1),["Detail"]=string.Join(',',x.IssueCodes)},
        CostReadinessChangedV1 x=>new(){["Kind"]="Costing",["PartId"]=x.PartId,["IsActive"]=x.IsActive,["IsReady"]=x.IsReady,["PartSourceVersion"]=x.PartSourceVersion,["EffectiveFrom"]=x.EffectiveFrom,["EffectiveTo"]=x.EffectiveTo,["Code"]=x.CostingMethod,["Detail"]=string.Join(',',x.Issues)},
        MethodReadinessChangedV1 x=>new(){["PartId"]=x.PartId,["IsReady"]=x.IsReady,["ReadyPartSourceVersion"]=x.PartSourceVersion,["ReadyRevisionSourceVersion"]=x.RevisionSourceVersion,["ReadinessEvidenceJson"]=JsonSerializer.Serialize(x.Evidence),["IssueCodes"]=string.Join(',',x.IssueCodes)},
        ManufacturingMethodReleasedV1 x=>new(){["PartId"]=x.PartId,["HasReleasedSnapshot"]=true,["OutputUomId"]=x.OutputUomId,["OutputBaseQuantity"]=x.OutputBaseQuantity,["OutputToPartBaseFactor"]=x.OutputToPartBaseFactor,["ReleasedPartSourceVersion"]=x.PartSourceVersion,["ReleasedRevisionSourceVersion"]=x.RevisionSourceVersion,["MethodId"]=x.MethodId,["Code"]=x.Code,["ProductionPolicy"]=x.ProductionPolicy,["IsDefault"]=x.IsDefault,["EffectiveFrom"]=x.EffectiveFrom,["EffectiveTo"]=x.EffectiveTo,["MinimumQuantity"]=x.MinimumQuantity,["MaximumQuantity"]=x.MaximumQuantity,["BomVersionId"]=x.BomVersionId,["BomSourceVersion"]=x.BomSourceVersion,["RoutingVersionId"]=x.RoutingVersionId,["RoutingSourceVersion"]=x.RoutingSourceVersion},
        ManufacturingMethodObsoletedV1 x=>new(){["PartId"]=x.PartId,["IsRetired"]=true,["IsActive"]=false},
        _=>throw new InvalidOperationException("Unknown typed Inventory.Items source.")
    };
    private static void ValidateRelease(ManufacturingMethodReleasedV1 m)
    {
        if(m.MethodId==Guid.Empty||m.BomVersionId==Guid.Empty||m.BomSourceVersion<=0||m.PartSourceVersion<=0||m.OutputUomId==Guid.Empty||m.OutputBaseQuantity<=0||m.OutputToPartBaseFactor<=0||
            m.RevisionId.HasValue&&(m.RevisionId==Guid.Empty||m.RevisionSourceVersion<=0)||!m.RevisionId.HasValue&&m.RevisionSourceVersion!=0||
            m.RoutingVersionId.HasValue&&(m.RoutingVersionId==Guid.Empty||m.RoutingSourceVersion<=0)||!m.RoutingVersionId.HasValue&&m.RoutingSourceVersion!=0||
            m.SiteId==Guid.Empty||m.EffectiveFrom==default||m.EffectiveTo.HasValue&&m.EffectiveTo<=m.EffectiveFrom||m.MinimumQuantity<0||m.MaximumQuantity.HasValue&&m.MaximumQuantity<=m.MinimumQuantity||
            m.ProductionPolicy is not ("Manufactured" or "Subcontract" or "Phantom")||m.ProductionPolicy!="Phantom"&&!m.RoutingVersionId.HasValue||string.IsNullOrWhiteSpace(m.Code))
            throw new InvalidOperationException("Canonical original release economics/source bindings are unknown.");
    }
}

/// <summary>Own rows only; reports semantic evidence, never log progress or a rebuild capability.</summary>
public sealed class InventoryItemsActualProjectionReader(IModuleStore<InventoryItemsModule> store,IProjectionExecutionContext execution):IOwnerActualProjectionReader
{
    public string Owner=>"Inventory.Items";
    public async Task<CanonicalProjectionEvidence> ReadAsync(ProjectionDatasetBinding binding,CancellationToken ct=default)
    {
        binding.Validate();ct.ThrowIfCancellationRequested();var scope=execution.Current;
        if(binding.ConsumerOwner!=Owner||scope==null||scope.Owner!=Owner||!scope.ReadOnly||!scope.FixedGeneration||!scope.AllCompanies||scope.CompanyId!=Guid.Empty||scope.GenerationId!=binding.GenerationId||scope.TenantId!=binding.TenantId||scope.OperationId!=binding.OperationId||scope.ClaimNumber!=binding.ClaimNumber)
            throw new InvalidOperationException("Items actual evidence requires ROOT readonly fixed-new-generation/all-company binding.");
        var rows=new List<CanonicalProjectionRow>();
        await Read<ItemReference>(r=>new(new(Owner,"Reference",r.TenantId,r.CompanyId,r.Id),r.SourceVersion,r.ObservedAt,ItemsCanonicalFields.Json(ItemsCanonicalFields.Copy(r,ItemsCanonicalFields.Reference()))));
        await Read<ItemMethodReference>(r=>{
            var clocks=new[]{(r.ReleaseSourceVersion,r.ReleaseSourceTimestamp),(r.ReadinessSourceVersion,r.ReadinessSourceTimestamp),(r.RetirementSourceVersion,r.RetirementSourceTimestamp)};
            if(clocks.Any(x=>x.Item1>0&&(x.Item2==null||x.Item2==default(DateTimeOffset))))throw new InvalidOperationException("Stored method source audit is unknown.");
            var clock=clocks.OrderBy(x=>x.Item1).ThenBy(x=>x.Item2).Last();
            return new(new(Owner,"Method",r.TenantId,r.CompanyId,r.Id),clock.Item1,clock.Item2??default,ItemsCanonicalFields.Json(ItemsCanonicalFields.Copy(r,ItemsCanonicalFields.Method())));
        });
        return ProjectionCanonicalEvidence.Summarize(binding,rows,ct);
        async Task Read<T>(Func<T,CanonicalProjectionRow> map)where T:ProjectionEntity
        {
            Guid? company=null;Guid? id=null;
            while(true)
            {
                ct.ThrowIfCancellationRequested();var query=store.Query<T>().AsNoTracking().Where(x=>x.TenantId==binding.TenantId&&x.GenerationId==binding.GenerationId);
                if(company is Guid co){var last=id!.Value;query=query.Where(x=>x.CompanyId.CompareTo(co)>0||x.CompanyId==co&&x.Id.CompareTo(last)>0);}
                var page=await query.OrderBy(x=>x.CompanyId).ThenBy(x=>x.Id).Take(100).ToListAsync(ct);
                foreach(var row in page){ct.ThrowIfCancellationRequested();rows.Add(map(row));}if(page.Count<100)break;company=page[^1].CompanyId;id=page[^1].Id;
            }
        }
    }
}

internal static class ItemsCanonicalFields
{
    internal static Dictionary<string,object?> Reference()=>new(){["Kind"]="",["Code"]="",["Name"]="",["IsActive"]=true,["ParentId"]=null,["CurrencyId"]=null,["SiteId"]=null,["FromUomId"]=null,["ToUomId"]=null,["PartId"]=null,["RevisionId"]=null,["RevisionSourceVersion"]=0L,["Factor"]=null,["IsReady"]=false,["PartSourceVersion"]=0L,["PartTypeSourceVersion"]=0L,["CompanySourceVersion"]=0L,["CurrencySourceVersion"]=0L,["RequiredRolesJson"]="[]",["Detail"]=null,["EffectiveFrom"]=null,["EffectiveTo"]=null,["UomClass"]=null,["DecimalPlaces"]=null,["BinType"]=null,["MaxItemQuantity"]=null};
    internal static Dictionary<string,object?> Method()=>new(){["PartId"]=Guid.Empty,["RevisionId"]=null,["SiteId"]=null,["MethodId"]=Guid.Empty,["Code"]="",["ProductionPolicy"]="",["ReleaseSourceVersion"]=0L,["ReadinessSourceVersion"]=0L,["RetirementSourceVersion"]=0L,["ReleaseSourceTimestamp"]=null,["ReadinessSourceTimestamp"]=null,["RetirementSourceTimestamp"]=null,["HasReleasedSnapshot"]=false,["IsRetired"]=false,["IsReady"]=false,["IsActive"]=true,["IsDefault"]=false,["EffectiveFrom"]=default(DateOnly),["EffectiveTo"]=null,["MinimumQuantity"]=0m,["MaximumQuantity"]=null,["BomVersionId"]=Guid.Empty,["BomSourceVersion"]=0L,["RoutingVersionId"]=null,["RoutingSourceVersion"]=0L,["OutputUomId"]=Guid.Empty,["OutputBaseQuantity"]=0m,["OutputToPartBaseFactor"]=0m,["ReleasedPartSourceVersion"]=0L,["ReleasedRevisionSourceVersion"]=0L,["ReadyPartSourceVersion"]=0L,["ReadyRevisionSourceVersion"]=0L,["ReadinessEvidenceJson"]="[]",["IssueCodes"]=""};
    internal static Dictionary<string,object?> Copy(object row,Dictionary<string,object?> fields){foreach(var name in fields.Keys.ToArray())fields[name]=row.GetType().GetProperty(name)!.GetValue(row);return fields;}
    internal static string Json(Dictionary<string,object?> fields)
    {
        var normalized=new Dictionary<string,object?>(fields);
        // SQLite may round-trip decimal 2 as 2.0. Canonical economics compare values, not provider scale.
        foreach(var key in normalized.Keys.ToArray())if(normalized[key] is decimal amount)normalized[key]=decimal.Parse(amount.ToString("G29",System.Globalization.CultureInfo.InvariantCulture),System.Globalization.CultureInfo.InvariantCulture);
        foreach(var key in new[]{"RequiredRolesJson","ReadinessEvidenceJson"})if(normalized.TryGetValue(key,out var value))
        {using var doc=JsonDocument.Parse((string)value!);if(doc.RootElement.ValueKind!=JsonValueKind.Array)throw new InvalidOperationException("Canonical roles/evidence must be an array.");normalized[key]=doc.RootElement.Clone();}
        return ProjectionCanonicalEvidence.StableJson(normalized);
    }
}
