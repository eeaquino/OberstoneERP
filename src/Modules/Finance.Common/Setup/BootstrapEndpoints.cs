namespace OberstoneERP.Modules.Finance.Common.Setup;
public sealed class TenantList(ScopeCatalogService s):ScopeListEndpoint(s){protected override string Catalog=>"tenants";}
public sealed class TenantOptions(ScopeCatalogService s):ScopeListEndpoint(s){protected override string Catalog=>"tenants";protected override bool IsOptions=>true;}
public sealed class TenantDetail(ScopeCatalogService s):ScopeDetailEndpoint(s){protected override string Catalog=>"tenants";}
public sealed class TenantHydrate(ScopeCatalogService s):ScopeHydrateEndpoint(s){protected override string Catalog=>"tenants";}
public sealed class TenantMetadata(ScopeCatalogService s):ScopeMetadataEndpoint(s){protected override string Catalog=>"tenants";}
public sealed class TenantCreate(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"tenants";protected override bool Create=>true;}
public sealed class TenantUpdate(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"tenants";}
public sealed class TenantArchive(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"tenants";protected override bool Archive=>true;}
public sealed class CurrencyList(ScopeCatalogService s):ScopeListEndpoint(s){protected override string Catalog=>"currencies";}
public sealed class CurrencyOptions(ScopeCatalogService s):ScopeListEndpoint(s){protected override string Catalog=>"currencies";protected override bool IsOptions=>true;}
public sealed class CurrencyDetail(ScopeCatalogService s):ScopeDetailEndpoint(s){protected override string Catalog=>"currencies";}
public sealed class CurrencyHydrate(ScopeCatalogService s):ScopeHydrateEndpoint(s){protected override string Catalog=>"currencies";}
public sealed class CurrencyMetadata(ScopeCatalogService s):ScopeMetadataEndpoint(s){protected override string Catalog=>"currencies";}
public sealed class CurrencyCreate(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"currencies";protected override bool Create=>true;}
public sealed class CurrencyUpdate(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"currencies";}
public sealed class CurrencyArchive(ScopeCatalogService s):ScopeSaveEndpoint(s){protected override string Catalog=>"currencies";protected override bool Archive=>true;}
