using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Inventory.Common;
using OberstoneERP.Modules.Inventory.Common.Setup;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Purchasing.Common;
using OberstoneERP.Modules.Purchasing.Common.Setup;
using OberstoneERP.Modules.Manufacturing.Common;
using OberstoneERP.Modules.Manufacturing.Common.Setup;
using System.Security.Cryptography;
using System.Text.Json;

// Unit-level binding checks only. This immutable stub does NOT verify a persisted seal or install a root claim.
// The actual root coordinator/wrapper integration remains the independent parent gate.
static class SourceGuardChecks
{
    public static async Task<int> Run(OwnersDb db, Guid tenant, Guid company, Guid generation)
    {
        var checks = 0;
        void Check(bool value, string label) { if (!value) throw new Exception(label); checks++; }
        var time = new DateTimeOffset(2025, 3, 4, 5, 6, 7, TimeSpan.Zero);
        var scope = new ScopeReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Id = Guid.NewGuid(), Kind = "Site", Code = "TRUE", Name = "Canonical site", Version = 7, IsActive = false, IsDeleted = true, TimeZoneId = "UTC", Timestamp = time };
        var co = scope with { EventId = Guid.NewGuid(), Id = company, Kind = "Company" };
        var uom = new InventoryReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = Guid.Empty, Id = Guid.NewGuid(), Kind = "Uom", Code = "TRUE", Name = "Canonical Uom", Version = 7, IsActive = false, IsDeleted = true, UomClass = 2, DecimalPlaces = 4, Timestamp = time };
        var currency = new BootstrapReferenceChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = Guid.Empty, Id = Guid.NewGuid(), Kind = "Currency", Code = "TRUE", Name = "Canonical currency", Version = 7, IsActive = false, IsDeleted = true, Symbol = "$", DecimalPlaces = 2, Timestamp = time };
        var part = new PartChangedV1 { EventId = Guid.NewGuid(), TenantId = tenant, CompanyId = company, Id = Guid.NewGuid(), BaseUomId = uom.Id, PartNumber = "TRUE", Name = "Part", ItemType = "Stock", ProductType = "Manufactured", SetupStatus = "Ready", LifecycleStatus = "Active", RevisionControl = "None", SerialTracking = "None", LotTracking = "None", Version = 7, IsActive = false, Timestamp = time };
        await Case<InventoryCommonModule, InventoryScopeReference, ScopeReferenceChangedV1>("Inventory.Common", scope, scope.Id, company, () => new() { Kind = "Site", Code = "BAD" }, (s, c) => new InventoryScopeReferenceHandler(s, c), r => r.Code == scope.Code && r.Name == scope.Name && r.IsDeleted && r.TimeZoneId == "UTC");
        await Case<InventoryCommonModule, InventoryPartReference, PartChangedV1>("Inventory.Common", part, part.Id, company, () => new() { PartNumber = "BAD", BaseUomId = Guid.NewGuid(), SetupStatus = "Draft" }, (s, c) => new InventoryPartReferenceHandler(s, c), r => r.PartNumber == part.PartNumber && r.BaseUomId == part.BaseUomId && r.SetupStatus == part.SetupStatus);
        await Case<PurchasingCommonModule, PurchasingCatalogReference, ScopeReferenceChangedV1>("Purchasing.Common", co, co.Id, company, () => new() { Kind = "Company", Code = "BAD" }, (s, c) => new PurchasingScopeReferenceHandler(s, c), r => r.Code == co.Code && r.Name == co.Name && r.IsDeleted);
        await Case<PurchasingCommonModule, PurchasingCatalogReference, BootstrapReferenceChangedV1>("Purchasing.Common", currency, currency.Id, Guid.Empty, () => new() { Kind = "Currency", Code = "BAD" }, (s, c) => new PurchasingCurrencyReferenceHandler(s, c), r => r.Code == currency.Code && r.Name == currency.Name && r.IsDeleted);
        await Case<PurchasingCommonModule, PurchasingCatalogReference, InventoryReferenceChangedV1>("Purchasing.Common", uom, uom.Id, Guid.Empty, () => new() { Kind = "Uom", Code = "BAD" }, (s, c) => new PurchasingUomReferenceHandler(s, c), r => r.Code == uom.Code && r.Name == uom.Name && r.IsDeleted);
        await Case<ManufacturingCommonModule, ManufacturingScopeReference, ScopeReferenceChangedV1>("Manufacturing.Common", scope, scope.Id, company, () => new() { Kind = "Site", Code = "BAD" }, (s, c) => new ManufacturingScopeReferenceHandler(s, c), r => r.Code == scope.Code && r.Name == scope.Name && r.IsDeleted && r.TimeZoneId == "UTC");
        await Case<ManufacturingCommonModule, ManufacturingUomReference, InventoryReferenceChangedV1>("Manufacturing.Common", uom, uom.Id, Guid.Empty, () => new() { Code = "BAD", UomClass = 0, DecimalPlaces = 0 }, (s, c) => new ManufacturingUomReferenceHandler(s, c), r => r.Code == uom.Code && r.Name == uom.Name && r.IsDeleted && r.UomClass == 2 && r.DecimalPlaces == 4);
        await Case<ManufacturingCommonModule, ManufacturingCurrencyReference, BootstrapReferenceChangedV1>("Manufacturing.Common", currency, currency.Id, Guid.Empty, () => new() { Code = "BAD", Symbol = "BAD", DecimalPlaces = 0 }, (s, c) => new ManufacturingCurrencyReferenceHandler(s, c), r => r.Code == currency.Code && r.Name == currency.Name && r.IsDeleted && r.Symbol == "$" && r.DecimalPlaces == 2);
        return checks;

        async Task Case<TModule, TRow, TEvent>(string owner, TEvent message, Guid id, Guid messageCompany,
            Func<TRow> seed, Func<TestStore<TModule>, IProjectionExecutionContext?, IIntegrationEventHandler<TEvent>> factory, Func<TRow, bool> canonical)
            where TModule : class where TRow : ProjectionEntity where TEvent : IIntegrationEvent
        {
            var row = seed(); row.Id = id; row.TenantId = tenant; row.CompanyId = messageCompany; row.GenerationId = generation; row.Version = 7; row.IsActive = true;
            db.Add(row); await db.SaveChangesAsync();
            var store = new TestStore<TModule>(db, tenant, company, generation);
            var type = message.GetType();
            var publisher = type.Assembly.GetName().Name!;
            var sourceOwner = publisher.EndsWith(".Contracts", StringComparison.Ordinal) ? publisher[..^10] : publisher;
            var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(message, type)));
            var import = new ProjectionImportProvenance(Guid.NewGuid(), sourceOwner, 0, message.EventId, type.FullName!, hash, ProjectionImportKind.AuthoritativeFrozen);
            var good = new ProjectionExecutionScope(owner, tenant, messageCompany, generation, ProjectionExecutionKind.StandbyReplay, Guid.NewGuid(), 1, false, import);
            ProjectionExecutionScope[] invalid = [
                good with { Kind = ProjectionExecutionKind.CurrentEvent },
                good with { Kind = ProjectionExecutionKind.FrozenExport },
                good with { Kind = ProjectionExecutionKind.DerivedExportReconciliation },
                good with { Import = null },
                good with { Owner = "Other.Consumer" },
                good with { TenantId = Guid.NewGuid() },
                good with { CompanyId = messageCompany == Guid.Empty ? company : Guid.Empty },
                good with { GenerationId = Guid.Empty },
                good with { GenerationId = ProjectionGenerations.Legacy },
                good with { OperationId = Guid.Empty },
                good with { ClaimNumber = 0 },
                good with { AllCompanies = true },
                good with { Import = import with { ExportId = Guid.Empty } },
                good with { Import = import with { FactOrdinal = -1 } },
                good with { Import = import with { FactEventId = Guid.NewGuid() } },
                good with { Import = import with { ContractName = type.AssemblyQualifiedName! } },
                good with { Import = import with { CanonicalPayloadHash = new string('0', 64) } },
                good with { Import = import with { SourceOwner = "Wrong.Publisher" } },
                good with { Import = import with { Kind = (ProjectionImportKind)99 } }
            ];
            await factory(store, null).HandleAsync(message);
            Check(store.Saves == 0 && row.IsActive, owner + "/" + type.Name + " live/null context remains strict");
            await factory(store, new StubContext(null)).HandleAsync(message);
            Check(store.Saves == 0 && row.IsActive, owner + "/" + type.Name + " absent current scope remains strict");
            foreach (var scope in invalid)
            {
                Check(!ProjectionSourceGuards.AllowEqualVersionCorrection(new StubContext(scope), owner, message), owner + "/" + type.Name + " rejects unbound provenance");
                await factory(store, new StubContext(scope)).HandleAsync(message);
                Check(store.Saves == 0 && row.IsActive && row.Version == 7, owner + "/" + type.Name + " no equal effects for malformed scope");
            }
            foreach (var kind in new[] { ProjectionImportKind.AuthoritativeFrozen, ProjectionImportKind.DerivedReconciliation })
            {
                row.IsActive = true; row.ModifiedAt = DateTimeOffset.MinValue;
                await db.SaveChangesAsync();
                var trustedBinding = good with { Import = import with { Kind = kind } };
                Check(ProjectionSourceGuards.AllowEqualVersionCorrection(new StubContext(trustedBinding), owner, message), owner + "/" + type.Name + " accepts exact immutable binding " + kind);
                var saves = store.Saves;
                await factory(store, new StubContext(trustedBinding)).HandleAsync(message);
                Check(store.Saves == saves + 1 && row.Version == 7 && !row.IsActive && row.ModifiedAt == time && canonical(row), owner + "/" + type.Name + " canonical same-version correction " + kind);
            }
            row.Version = 8; row.IsActive = true; await db.SaveChangesAsync();
            var before = store.Saves;
            await factory(store, new StubContext(good)).HandleAsync(message);
            Check(store.Saves == before && row.Version == 8 && row.IsActive, owner + "/" + type.Name + " provenance never imports lower source version");
            Check(store.Publishes == 0 && store.Adds == 0, owner + "/" + type.Name + " corrections have reference-only effects");
        }
    }
    private sealed record StubContext(ProjectionExecutionScope? Current) : IProjectionExecutionContext;
}
