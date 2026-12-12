using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Items;
public static class SetupRegistration
{
    public static IServiceCollection AddInventoryItemsSetup(this IServiceCollection services)
    {
        services.AddScoped<PartSetupService>();
        services.AddScoped<IFrozenReferenceExporter,InventoryItemsFrozenReferenceExporter>();
        services.AddScoped<IOwnerExpectedProjectionBuilder,InventoryItemsExpectedProjectionBuilder>();
        services.AddScoped<IOwnerActualProjectionReader,InventoryItemsActualProjectionReader>();
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ItemsScopeReferenceHandler),typeof(OberstoneERP.Modules.Finance.Common.Contracts.ScopeReferenceChangedV1),"Inventory.Items",RebuildHandlerRole.Projection));
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ItemsBootstrapReferenceHandler),typeof(OberstoneERP.Modules.Finance.Common.Contracts.BootstrapReferenceChangedV1),"Inventory.Items",RebuildHandlerRole.Projection));
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ItemsInventoryReferenceHandler),typeof(OberstoneERP.Modules.Inventory.Common.Contracts.InventoryReferenceChangedV1),"Inventory.Items",RebuildHandlerRole.Projection));
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ItemsAccountingReadinessHandler),typeof(OberstoneERP.Modules.Finance.ItemAccounting.Contracts.PartAccountingReadinessChangedV1),"Inventory.Items",RebuildHandlerRole.Projection));
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ItemsCostReadinessHandler),typeof(OberstoneERP.Modules.Inventory.Costing.Contracts.CostReadinessChangedV1),"Inventory.Items",RebuildHandlerRole.Projection));
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ItemsMethodReadinessHandler),typeof(OberstoneERP.Modules.Manufacturing.Engineering.Contracts.MethodReadinessChangedV1),"Inventory.Items",RebuildHandlerRole.Projection));
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ItemsMethodReleasedHandler),typeof(OberstoneERP.Modules.Manufacturing.Engineering.Contracts.ManufacturingMethodReleasedV1),"Inventory.Items",RebuildHandlerRole.Projection));
        services.AddSingleton(new ProjectionHandlerRegistration(typeof(ItemsMethodRetiredHandler),typeof(OberstoneERP.Modules.Manufacturing.Engineering.Contracts.ManufacturingMethodObsoletedV1),"Inventory.Items",RebuildHandlerRole.Projection));
        return services;
    }
    public static ModelBuilder AddInventoryItemsSetupEntities(this ModelBuilder model)
    {
        model.Entity<ProductFamily>(b=>{SetupModel.Configure(b,"InventoryItems_ProductFamilies");b.Property(x=>x.Code).HasMaxLength(50);b.Property(x=>x.Name).HasMaxLength(200);b.Property(x=>x.Description).HasMaxLength(500);b.HasIndex(x=>new{x.TenantId,x.CompanyId,x.Code}).IsUnique();});
        model.Entity<ItemReference>(b=>{ProjectionModel.ConfigureProjection(b,"InventoryItems_References");b.Property(x=>x.Kind).HasMaxLength(30);b.Property(x=>x.Code).HasMaxLength(100);b.Property(x=>x.Name).HasMaxLength(200);b.Property(x=>x.Detail).HasMaxLength(4000);b.Property(x=>x.Factor).HasPrecision(28,12);b.HasIndex(x=>new{x.TenantId,x.CompanyId,x.GenerationId,x.Kind,x.Id}).IsUnique();});
        model.Entity<RevisionTransition>(b=>{SetupModel.Configure(b,"InventoryItems_RevisionTransitions");b.Property(x=>x.FromStatus).HasMaxLength(30);b.Property(x=>x.ToStatus).HasMaxLength(30);b.Property(x=>x.Reason).HasMaxLength(500);b.HasIndex(x=>new{x.TenantId,x.CompanyId,x.RevisionId,x.CreatedAt});});
        model.Entity<ItemMethodReference>(b=>{ProjectionModel.ConfigureProjection(b,"InventoryItems_MethodReferences");b.Property(x=>x.Code).HasMaxLength(50);b.Property(x=>x.ProductionPolicy).HasMaxLength(30);b.Property(x=>x.IssueCodes).HasMaxLength(4000);b.Property(x=>x.MinimumQuantity).HasPrecision(20,6);b.Property(x=>x.MaximumQuantity).HasPrecision(20,6);b.Property(x=>x.OutputBaseQuantity).HasPrecision(20,6);b.Property(x=>x.OutputToPartBaseFactor).HasPrecision(28,12);b.HasIndex(x=>new{x.TenantId,x.CompanyId,x.GenerationId,x.PartId,x.RevisionId,x.SiteId,x.IsDefault});});
        model.Entity<ItemActivationSelectionGuard>(b=>SetupModel.Configure(b,"InventoryItems_ActivationSelectionGuards"));
        model.Entity<ItemActivationOperation>(b=>{SetupModel.Configure(b,"InventoryItems_ActivationOperations");b.Property(x=>x.Status).HasMaxLength(40);b.Property(x=>x.RequiredSetupStatus).HasMaxLength(30);b.Property(x=>x.ApprovedPermission).HasMaxLength(100);b.Property(x=>x.RequestDigest).HasMaxLength(64);b.Property(x=>x.CancelReason).HasMaxLength(500);b.Property(x=>x.Quantity).HasPrecision(18,4);b.HasIndex(x=>new{x.TenantId,x.CompanyId,x.PartId,x.Status});});
        model.Entity<ItemActivationAttempt>(b=>{SetupModel.Configure(b,"InventoryItems_ActivationAttempts");b.Property(x=>x.Status).HasMaxLength(40);b.HasIndex(x=>new{x.TenantId,x.CompanyId,x.OperationId,x.Id});});
        model.Entity<ItemRevisionChangeExecution>(b=>{SetupModel.Configure(b,"InventoryItems_RevisionChangeExecutions");b.Property(x=>x.Status).HasMaxLength(40);b.Property(x=>x.ApprovedPayloadDigest).HasMaxLength(64);b.Property(x=>x.CommandDigest).HasMaxLength(64);b.Property(x=>x.ApprovalBindingDigest).HasMaxLength(64);b.Property(x=>x.ErrorCode).HasMaxLength(100);b.Property(x=>x.Message).HasMaxLength(2000);b.HasIndex(x=>new{x.TenantId,x.CompanyId,x.OperationId,x.LineId}).IsUnique();b.HasIndex(x=>new{x.TenantId,x.CompanyId,x.TargetId,x.Status});});
        return model;
    }
}
