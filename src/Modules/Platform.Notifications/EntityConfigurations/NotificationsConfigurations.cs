using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Platform.Notifications.Entities;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(n => n.CompanyId).IsRequired();
        builder.HasIndex(n => new { n.CompanyId, n.RecipientId, n.IsRead });
        builder.Property(n => n.Title).IsRequired().HasMaxLength(200);
        builder.Property(n => n.Message).HasMaxLength(2000);
        builder.Property(n => n.NotificationType).HasConversion<int>().HasDefaultValue(NotificationType.InApp);
        builder.Property(n => n.Priority).HasConversion<int>().HasDefaultValue(NotificationPriority.Normal);
        builder.Property(n => n.EntityType).HasMaxLength(100);
        builder.HasOne(n => n.Company).WithMany().HasForeignKey(n => n.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class NotificationTemplateConfiguration : IEntityTypeConfiguration<NotificationTemplate>
{
    public void Configure(EntityTypeBuilder<NotificationTemplate> builder)
    {
        builder.ConfigureBaseEntity();
        builder.ToTable("PlatformNotificationTemplates");
        builder.Property(t => t.CompanyId).IsRequired();
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.Code }).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Subject).IsRequired().HasMaxLength(200);
        builder.Property(t => t.BodyTemplate).HasMaxLength(4000);
        builder.Property(t => t.Channel).HasConversion<int>().HasDefaultValue(NotificationChannel.Email);
        builder.Property(t => t.TriggerEvent).HasMaxLength(100);
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class NotificationSubscriptionConfiguration : IEntityTypeConfiguration<NotificationSubscription>
{
    public void Configure(EntityTypeBuilder<NotificationSubscription> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => new { s.UserId, s.TriggerEvent, s.Channel }).IsUnique();
        builder.Property(s => s.TriggerEvent).IsRequired().HasMaxLength(100);
        builder.Property(s => s.Channel).HasConversion<int>().HasDefaultValue(NotificationChannel.InApp);
        builder.Property(s => s.IsSubscribed).HasDefaultValue(true);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AlertRuleConfiguration : IEntityTypeConfiguration<AlertRule>
{
    public void Configure(EntityTypeBuilder<AlertRule> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.Code }).IsUnique();
        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.Description).HasMaxLength(1000);
        builder.Property(r => r.KpiCode).HasMaxLength(50);
        builder.Property(r => r.Condition).HasMaxLength(200);
        builder.Property(r => r.ThresholdValue).HasColumnType("decimal(19,4)");
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
