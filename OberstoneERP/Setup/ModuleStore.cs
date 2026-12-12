using System.Reflection;
using Anoi.ModuleMessenger.Contracts;
using Anoi.ModuleMessenger.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Setup;

namespace OberstoneERP.Infrastructure.Setup;

/// <summary>Infrastructure adapter; domain modules can access only entities from their own assembly.</summary>
public sealed class ModuleStore<TModule>(OberstoneDbContext db, IEventPublisher publisher, IHttpContextAccessor http,
    ProjectionEpochRuntime? projections = null) : IModuleStore<TModule> where TModule : class
{
    private int _writeDepth;
    private static void EnsureOwned(Type type)
    {
        if (type.Assembly != typeof(TModule).Assembly)
            throw new InvalidOperationException($"Module {typeof(TModule).Name} cannot access entity {type.FullName} owned by another module.");
    }
    public IQueryable<T> Query<T>() where T : class
    {
        EnsureOwned(typeof(T));
        IQueryable<T> query = db.Set<T>();
        var execution = projections?.Current;
        if (execution is not null)
        {
            if (execution.Owner != typeof(TModule).Assembly.GetName().Name) throw new InvalidOperationException("Execution scope belongs to another owner.");
            var entity = db.Model.FindEntityType(typeof(T)) ?? throw new InvalidOperationException("Unknown module entity.");
            if (entity.FindProperty("TenantId") is not null) query = query.Where(x => EF.Property<Guid>(x, "TenantId") == execution.TenantId);
            if (!execution.AllCompanies && entity.FindProperty("CompanyId") is not null)
                query = query.Where(x => EF.Property<Guid>(x, "CompanyId") == execution.CompanyId || EF.Property<Guid>(x, "CompanyId") == Guid.Empty);
        }
        if (typeof(ProjectionEntity).IsAssignableFrom(typeof(T)))
        {
            if (projections is null) throw new InvalidOperationException("Projection runtime is not registered.");
            if (execution?.FixedGeneration == true)
                query = query.Where(x => EF.Property<Guid>(x, "GenerationId") == execution.GenerationId);
            else
                query = query.Where(x => db.Set<RootTenantProjectionVisibility>().Any(p => p.TenantId == EF.Property<Guid>(x, "TenantId") && p.GenerationId == EF.Property<Guid>(x, "GenerationId")) ||
                    !db.Set<RootTenantProjectionVisibility>().Any(p => p.TenantId == EF.Property<Guid>(x, "TenantId")) && EF.Property<Guid>(x, "GenerationId") == ProjectionGenerations.Legacy);
        }
        if (execution is null && http.HttpContext?.User.Identity?.IsAuthenticated == true)
        {
            var scope = http.HttpContext.RequestServices.GetRequiredService<IRequestScope>();
            var entity = db.Model.FindEntityType(typeof(T)) ?? throw new InvalidOperationException("Unknown module entity.");
            if (typeof(T).FullName == "OberstoneERP.Modules.Finance.Common.Entities.Tenant")
                query = query.Where(x => EF.Property<Guid>(x, "Id") == scope.TenantId);
            if (entity.FindProperty("TenantId") is not null)
                query = query.Where(x => EF.Property<Guid>(x, "TenantId") == scope.TenantId);
            if (entity.FindProperty("CompanyId") is not null)
                query = query.Where(x => EF.Property<Guid>(x, "CompanyId") == scope.CompanyId || EF.Property<Guid>(x, "CompanyId") == Guid.Empty);
        }
        return query;
    }
    public void Add<T>(T entity) where T : class
    {
        EnsureOwned(typeof(T));
        if (entity is ProjectionEntity projection)
        {
            if (projections is null) throw new InvalidOperationException("Projection runtime is not registered.");
            var scope = projections.Current;
            if (scope is not null && scope.Owner != typeof(TModule).Assembly.GetName().Name) throw new InvalidOperationException("Execution scope belongs to another owner.");
            var generation = scope?.GenerationId ?? db.Set<RootTenantProjectionVisibility>().AsNoTracking().Where(x => x.TenantId == projection.TenantId)
                .Select(x => (Guid?)x.GenerationId).SingleOrDefault() ?? ProjectionGenerations.Legacy;
            if (projection.GenerationId != ProjectionGenerations.Legacy && projection.GenerationId != generation)
                throw new InvalidOperationException("A projection cannot be inserted into another generation.");
            projection.GenerationId = generation;
        }
        db.Set<T>().Add(entity);
    }
    public void Remove<T>(T entity) where T : class { EnsureOwned(typeof(T)); db.Set<T>().Remove(entity); }

    public async Task<TResult> WriteAsync<TResult>(Func<CancellationToken, Task<TResult>> action, CancellationToken ct = default)
    {
        if (projections?.Current?.ReadOnly == true) throw new InvalidOperationException("Read-only export/reconciliation scopes cannot open owner writes.");
        if (_writeDepth != 0) throw new InvalidOperationException("Nested module write operations are not supported.");
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        _writeDepth++;
        try
        {
            EnforcePendingWrites(); // Gate initialization must not flush unvalidated owner changes.
            if (projections is not null)
            {
                var tenant = projections.Current?.TenantId;
                if (tenant is null && http.HttpContext?.User.Identity?.IsAuthenticated == true)
                    tenant = http.HttpContext.RequestServices.GetRequiredService<IRequestScope>().TenantId;
                if (tenant is not null) await projections.GuardWriteAsync(typeof(TModule).Assembly.GetName().Name!, tenant.Value, ct);
            }
            var result = await action(ct);
            await SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw new ApiException(412, "ConcurrencyConflict", "The record changed; reload it before retrying.") { Source = ex.Source };
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
        finally { _writeDepth--; }
    }

    public Task PublishAsync(IIntegrationEvent message, CancellationToken ct = default)
    {
        if (projections?.Current is { Kind: ProjectionExecutionKind.StandbyReplay or ProjectionExecutionKind.FrozenExport or ProjectionExecutionKind.DerivedExportReconciliation })
            throw new InvalidOperationException("Standby replay and frozen export cannot publish business events.");
        if (_writeDepth == 0 || db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Publishing requires the owning module's business transaction.");
        if (message.EventId == Guid.Empty) throw new InvalidOperationException("Publishing requires a nonempty event identity.");
        var contractAssembly = message.GetType().Assembly;
        var ownerAssembly = typeof(TModule).Assembly;
        if (contractAssembly != ownerAssembly && contractAssembly.GetName().Name != ownerAssembly.GetName().Name + ".Contracts")
            throw new InvalidOperationException("A module can publish only its own integration contracts.");
        if (message.GetType().GetProperty("TenantId")?.GetValue(message) is not Guid eventTenant || eventTenant == Guid.Empty)
            throw new InvalidOperationException("Publishing requires a valid event tenant.");
        if (http.HttpContext?.User.Identity?.IsAuthenticated == true)
        {
            var scope = http.HttpContext.RequestServices.GetRequiredService<IRequestScope>();
            if (eventTenant != scope.TenantId) throw new ApiException(403, "CrossTenantEvent", "An event cannot cross the authenticated tenant.");
            if (message.GetType().GetProperty("CompanyId")?.GetValue(message) is Guid eventCompany)
            {
                var globalCatalog = ownerAssembly.GetName().Name is "Finance.Common" or "Inventory.Common";
                if (eventCompany != scope.CompanyId && !(globalCatalog && eventCompany == Guid.Empty))
                    throw new ApiException(403, "CrossCompanyEvent", "An event cannot cross the authenticated company.");
            }
        }
        // Storage may flush the caller context. Enforce ownership/original scope BEFORE that flush
        // can accept original values, not merely on the final SaveChanges call.
        EnforcePendingWrites();
        // Preserve the concrete contract type. Publishing as IIntegrationEvent would discard payload metadata.
        var publish = typeof(IEventPublisher).GetMethods().Single(m => m.Name == nameof(IEventPublisher.PublishAsync) && m.IsGenericMethodDefinition);
        try
        {
            return (Task)publish.MakeGenericMethod(message.GetType()).Invoke(publisher, [message, EfTransactionContext.From(db), ct])!;
        }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();
            throw;
        }
    }

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        if (_writeDepth == 0) throw new InvalidOperationException("SaveChanges requires a module write operation.");
        EnforcePendingWrites();
        await db.SaveChangesAsync(ct);
    }

    private void EnforcePendingWrites()
    {
        foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            // The real publisher stages its infrastructure outbox row in this SAME DbContext.
            // Business modules still cannot Query/Add it through the ownership-checked store surface.
            var infrastructure = entry.Entity is SetupEventReceipt or SetupRequestReceipt or ProjectionGenerationReceipt or
                Anoi.ModuleMessenger.EntityFrameworkCore.Entities.OutboxMessage;
            if (!infrastructure) EnsureOwned(entry.Metadata.ClrType);
            var execution = projections?.Current;
            if (execution?.ReadOnly == true) throw new InvalidOperationException("Frozen export cannot write owner state.");
            if (execution?.IsStandby == true && entry.Entity is not ProjectionEntity)
                throw new InvalidOperationException("Standby replay cannot write business, command/saga receipts or outbox rows.");
            if (entry.Entity is ProjectionEntity projection)
            {
                if (projections is null) throw new InvalidOperationException("Projection runtime is not registered.");
                if (execution is not null && (execution.Owner != typeof(TModule).Assembly.GetName().Name || projection.TenantId != execution.TenantId ||
                    !execution.AllCompanies && projection.CompanyId != execution.CompanyId && projection.CompanyId != Guid.Empty))
                    throw new InvalidOperationException("Projection write crossed trusted owner/tenant/company scope.");
                if (execution is null && http.HttpContext?.User.Identity?.IsAuthenticated != true)
                    throw new InvalidOperationException("Projection writes require a trusted event/worker or authenticated request scope.");
                var generation = execution?.GenerationId ?? db.Set<RootTenantProjectionVisibility>().AsNoTracking().Where(x => x.TenantId == projection.TenantId)
                    .Select(x => (Guid?)x.GenerationId).SingleOrDefault() ?? ProjectionGenerations.Legacy;
                if (projection.GenerationId == Guid.Empty || projection.GenerationId != generation ||
                    entry.State != EntityState.Added && (!Equals(entry.Property("GenerationId").OriginalValue, projection.GenerationId) ||
                    !Equals(entry.Property("TenantId").OriginalValue, projection.TenantId) || !Equals(entry.Property("CompanyId").OriginalValue, projection.CompanyId)))
                    throw new InvalidOperationException("Projection generation/scope is immutable and must match the trusted epoch.");
                if (execution is not null) continue;
            }
            EnforceRequestScope(entry);
        }
    }

    private void EnforceRequestScope(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
    {
        // Background handlers establish their scope from validated, versioned event contracts.
        if (http.HttpContext?.User.Identity?.IsAuthenticated != true) return;
        var scope = http.HttpContext.RequestServices.GetRequiredService<IRequestScope>();
        if (entry.Metadata.ClrType.FullName == "OberstoneERP.Modules.Finance.Common.Entities.Tenant" &&
            entry.Property("Id").CurrentValue is Guid rootTenant && rootTenant != scope.TenantId)
            throw new ApiException(403, "CrossTenantWrite", "This identity cannot change another tenant.");
        if (entry.Metadata.ClrType.FullName == "OberstoneERP.Modules.Finance.Common.Entities.Company" &&
            entry.Property("Id").CurrentValue is Guid rootCompany && rootCompany != scope.CompanyId)
            throw new ApiException(403, "CrossCompanyWrite", "This identity cannot change another company.");
        var tenant = entry.Metadata.FindProperty("TenantId");
        if (tenant is not null && (entry.Property("TenantId").CurrentValue is Guid tenantId && tenantId != scope.TenantId ||
            entry.State != EntityState.Added && entry.Property("TenantId").OriginalValue is Guid originalTenant && originalTenant != scope.TenantId))
            throw new ApiException(403, "CrossTenantWrite", "The requested record is outside the authenticated tenant.");
        var company = entry.Metadata.FindProperty("CompanyId");
        // Only the conversion catalog intentionally stores tenant-global rows with an empty company.
        var permitsGlobal = entry.Metadata.ClrType.FullName == "OberstoneERP.Modules.Inventory.Common.Entities.UnitOfMeasureConversion";
        bool AuthorizedCompany(Guid id) => id == scope.CompanyId || permitsGlobal && id == Guid.Empty;
        if (company is not null && (entry.Property("CompanyId").CurrentValue is Guid companyId && !AuthorizedCompany(companyId) ||
            entry.State != EntityState.Added && entry.Property("CompanyId").OriginalValue is Guid originalCompany && !AuthorizedCompany(originalCompany)))
            throw new ApiException(403, "CrossCompanyWrite", "The requested record is outside the authenticated company.");
        if (entry.State != EntityState.Added && company is not null &&
            !Equals(entry.Property("CompanyId").OriginalValue, entry.Property("CompanyId").CurrentValue))
            throw new ApiException(409, "ScopeImmutable", "An existing record cannot be moved between company scopes.");
    }
}
