using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Platform.Integration.Entities;

public class IntegrationEndpointConfiguration : IEntityTypeConfiguration<IntegrationEndpoint>
{
    public void Configure(EntityTypeBuilder<IntegrationEndpoint> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.CompanyId).IsRequired();
        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(e => new { e.CompanyId, e.Code }).IsUnique();
        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(1000);
        builder.Property(e => e.BaseUrl).HasMaxLength(500);
        builder.Property(e => e.Direction).HasConversion<int>().HasDefaultValue(EndpointDirection.Outbound);
        builder.Property(e => e.AuthType).HasMaxLength(50);
        builder.Property(e => e.IsActive).HasDefaultValue(true);
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(e => e.Logs).WithOne(l => l.IntegrationEndpoint).HasForeignKey(l => l.IntegrationEndpointId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class IntegrationLogConfiguration : IEntityTypeConfiguration<IntegrationLog>
{
    public void Configure(EntityTypeBuilder<IntegrationLog> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => new { l.CompanyId, l.Timestamp });
        builder.Property(l => l.MessageType).IsRequired().HasMaxLength(50);
        builder.Property(l => l.ReferenceId).HasMaxLength(100);
        builder.Property(l => l.Status).HasConversion<int>().HasDefaultValue(IntegrationStatus.Success);
        builder.Property(l => l.RequestPayload).HasMaxLength(8000);
        builder.Property(l => l.ResponsePayload).HasMaxLength(8000);
        builder.Property(l => l.ErrorMessage).HasMaxLength(2000);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.IntegrationEndpoint).WithMany(e => e.Logs).HasForeignKey(l => l.IntegrationEndpointId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class WebhookConfiguration : IEntityTypeConfiguration<Webhook>
{
    public void Configure(EntityTypeBuilder<Webhook> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(w => w.CompanyId).IsRequired();
        builder.Property(w => w.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(w => new { w.CompanyId, w.Code }).IsUnique();
        builder.Property(w => w.Name).IsRequired().HasMaxLength(200);
        builder.Property(w => w.Url).HasMaxLength(500);
        builder.Property(w => w.Secret).HasMaxLength(200);
        builder.Property(w => w.EventTypes).HasMaxLength(1000);
        builder.Property(w => w.IsActive).HasDefaultValue(true);
        builder.HasOne(w => w.Company).WithMany().HasForeignKey(w => w.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(k => k.CompanyId).IsRequired();
        builder.Property(k => k.KeyName).IsRequired().HasMaxLength(100);
        builder.HasIndex(k => new { k.CompanyId, k.KeyName }).IsUnique();
        builder.Property(k => k.KeyHash).IsRequired().HasMaxLength(500);
        builder.Property(k => k.Description).HasMaxLength(500);
        builder.Property(k => k.IsActive).HasDefaultValue(true);
        builder.HasOne(k => k.Company).WithMany().HasForeignKey(k => k.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
