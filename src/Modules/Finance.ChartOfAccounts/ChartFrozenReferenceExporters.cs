using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Contracts;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Setup;

namespace OberstoneERP.Modules.Finance.ChartOfAccounts;

/// <summary>
/// Authoritative owner definition wave. Reads all persisted accounts and their own type/group authority,
/// never old Currency/Scope consumer evidence. V1 carries retirement as IsActive=false, not IsDeleted.
/// Currency readiness is reconciled separately against the trusted new epoch before cutover.
/// The coordinator owns the durable source gate and serializable snapshot; this exporter never writes.
/// </summary>
public sealed class ChartFrozenReferenceExporter(IModuleStore<FinanceChartOfAccountsModule> store) : IFrozenReferenceExporter
{
    public string Owner => ChartFrozenFacts.Owner;
    public IReadOnlyCollection<Type> ContractTypes { get; } = Array.AsReadOnly(new[] { typeof(AccountReferenceChangedV1) });
    public Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct) =>
        ChartFrozenFacts.Export(store, request, writer, null, ct);
}

/// <summary>Pure second wave: own definitions plus rebuilt reference eligibility, with no business invalidation.</summary>
public sealed class ChartFrozenDerivedReferenceExporter(IModuleStore<FinanceChartOfAccountsModule> store,
    IProjectionExecutionContext execution) : IFrozenDerivedReferenceExporter
{
    public IReadOnlyCollection<FrozenProjectionReadDependency> ReadDependencies { get; } = Array.AsReadOnly(new[]
    {
        new FrozenProjectionReadDependency("Finance.Common", typeof(OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1).FullName!, ProjectionImportKind.AuthoritativeFrozen)
    });
    public string Owner => ChartFrozenFacts.Owner;
    public IReadOnlyCollection<Type> ContractTypes { get; } = Array.AsReadOnly(new[] { typeof(AccountReferenceChangedV1) });
    public Task ExportAsync(FrozenExportRequest request, IFrozenReferenceWriter writer, CancellationToken ct)
    {
        ChartFrozenFacts.ValidateRequest(request);
        var scope = execution.Current;
        if (scope is null || scope.Kind != ProjectionExecutionKind.DerivedExportReconciliation || !scope.FixedGeneration ||
            !scope.ReadOnly || !scope.AllCompanies || scope.Owner != Owner || scope.TenantId != request.TenantId ||
            scope.GenerationId != request.GenerationId || scope.OperationId != request.OperationId || scope.ClaimNumber != request.ClaimNumber)
            throw ChartFrozenFacts.Unknown("Derived account export requires the trusted tenant-wide new-epoch read-only scope.");
        return ChartFrozenFacts.Export(store, request, writer, scope.GenerationId, ct);
    }
}

internal static class ChartFrozenFacts
{
    internal const string Owner = "Finance.ChartOfAccounts";
    internal static void ValidateRequest(FrozenExportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Owner != Owner || request.OperationId == Guid.Empty || request.ExportId == Guid.Empty ||
            request.TenantId == Guid.Empty || request.GenerationId == Guid.Empty || request.ClaimNumber <= 0 || request.ChunkSize is < 1 or > 100)
            throw Unknown("A correctly owned frozen identity and chunk size 1..100 are required.");
    }

    internal static async Task Export(IModuleStore<FinanceChartOfAccountsModule> store, FrozenExportRequest request,
        IFrozenReferenceWriter writer, Guid? derivedGeneration, CancellationToken ct)
    {
        ValidateRequest(request); ArgumentNullException.ThrowIfNull(writer);
        Guid? after = null;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var query = store.Query<Account>().IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == request.TenantId);
            if (after is Guid cursor) query = query.Where(x => x.Id.CompareTo(cursor) > 0);
            var page = await query.OrderBy(x => x.Id).Take(request.ChunkSize).ToArrayAsync(ct);
            foreach (var account in page)
            {
                ct.ThrowIfCancellationRequested();
                var fact = await Definition(store, account, request.TenantId, ct);
                if (derivedGeneration is Guid generation)
                {
                    var ready = await CurrencyReady(store, account.TenantId, account.CurrencyId, generation, ct);
                    fact = fact with { IsActive = fact.IsActive && ready };
                }
                await writer.WriteAsync(fact, $"Account/{account.CompanyId:N}/{account.Id:N}", account.Version, ct);
            }
            if (page.Length < request.ChunkSize) return;
            after = page[^1].Id;
        }
    }

    private static async Task<AccountReferenceChangedV1> Definition(IModuleStore<FinanceChartOfAccountsModule> store,
        Account account, Guid tenant, CancellationToken ct)
    {
        ValidateMaster(account, tenant);
        if (account.CompanyId == Guid.Empty || account.AccountTypeId == Guid.Empty || account.AccountGroupId == Guid.Empty ||
            account.CurrencyId == Guid.Empty || string.IsNullOrWhiteSpace(account.AccountNumber) || string.IsNullOrWhiteSpace(account.Name) ||
            (account.OpenedDate.HasValue && account.ClosedDate.HasValue && account.ClosedDate <= account.OpenedDate) ||
            (account.ControlAccountType.HasValue && !Enum.IsDefined(account.ControlAccountType.Value)))
            throw Unknown("Authoritative account scope, source pins, code/name, effectivity or control type is invalid.");
        var type = await store.Query<AccountType>().IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == account.AccountTypeId, ct)
            ?? throw Unknown("The authoritative account type source pin is missing.");
        ValidateMaster(type, tenant);
        if (!Enum.IsDefined(type.Category) || !Enum.IsDefined(type.NormalBalance) || string.IsNullOrWhiteSpace(type.Code) || string.IsNullOrWhiteSpace(type.Name))
            throw Unknown("Authoritative account type classification is unknown.");
        AccountGroup? group = null;
        if (account.AccountGroupId is Guid groupId)
        {
            group = await store.Query<AccountGroup>().IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(x => x.TenantId == tenant && x.CompanyId == account.CompanyId && x.Id == groupId, ct)
                ?? throw Unknown("The authoritative company-local account group source pin is missing.");
            ValidateMaster(group, tenant);
            if (string.IsNullOrWhiteSpace(group.Code) || string.IsNullOrWhiteSpace(group.Name) || group.ParentAccountGroupId == Guid.Empty)
                throw Unknown("Authoritative account group definition is invalid.");
        }
        if (string.IsNullOrWhiteSpace(account.AllowedRolesJson)) throw Unknown("Missing canonical allowed roles.");
        string[] roles;
        try { roles = JsonSerializer.Deserialize<string[]>(account.AllowedRolesJson) ?? throw Unknown("Missing canonical allowed roles."); }
        catch (JsonException) { throw Unknown("Malformed canonical allowed roles."); }
        if (roles.Distinct().Count() != roles.Length || roles.Any(x => !ChartSetupService.Roles.Contains(x)))
            throw Unknown("Unknown or duplicate canonical allowed roles.");
        return new AccountReferenceChangedV1
        {
            EventId = Guid.Empty, Timestamp = Audit(account), TenantId = account.TenantId, CompanyId = account.CompanyId,
            Id = account.Id, Version = account.Version, Code = account.AccountNumber, Name = account.Name,
            AccountTypeId = account.AccountTypeId, AccountGroupId = account.AccountGroupId, CurrencyId = account.CurrencyId,
            OpenedDate = account.OpenedDate.HasValue ? DateOnly.FromDateTime(account.OpenedDate.Value) : null,
            ClosedDate = account.ClosedDate.HasValue ? DateOnly.FromDateTime(account.ClosedDate.Value) : null,
            IsActive = account.IsActive && !account.IsDeleted && type.IsActive && !type.IsDeleted && (group is null || group.IsActive && !group.IsDeleted),
            IsPostingAllowed = account.IsPostingAllowed, IsControlAccount = account.IsControlAccount,
            AllowedRoles = roles.Where(x => ChartSetupService.CategoryAllowsRole(x, type.Category)).ToArray(),
            RequiresCostCenter = account.RequiresCostCenter, RequiresProfitCenter = account.RequiresProfitCenter
        };
    }

    private static async Task<bool> CurrencyReady(IModuleStore<FinanceChartOfAccountsModule> store, Guid tenant, Guid? currency, Guid generation, CancellationToken ct)
    {
        if (!currency.HasValue) return true;
        var row = await store.Query<ChartCurrencyReference>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == tenant && x.CompanyId == Guid.Empty && x.GenerationId == generation && x.Id == currency.Value, ct);
        if (row is null) return false;
        if (row.Version <= 0) throw Unknown("The rebuilt currency reference has no valid source version.");
        return row.IsActive;
    }

    private static void ValidateMaster(BaseEntity row, Guid tenant)
    {
        if (row.TenantId != tenant || row.Id == Guid.Empty || row.Version <= 0)
            throw Unknown("Authoritative master identity, tenant or source version is unknown.");
        _ = Audit(row);
    }
    private static DateTimeOffset Audit(BaseEntity row)
    {
        var stamp = row.DeletedAt ?? row.ModifiedAt ?? row.CreatedAt;
        if (stamp == default) throw Unknown("Authoritative audit timestamp is unknown; backfill is required.");
        var utc = stamp.Kind == DateTimeKind.Local ? stamp.ToUniversalTime() : DateTime.SpecifyKind(stamp, DateTimeKind.Utc);
        return new DateTimeOffset(utc);
    }
    internal static InvalidOperationException Unknown(string message) => new("FrozenSourceUnknown: " + message);
}
