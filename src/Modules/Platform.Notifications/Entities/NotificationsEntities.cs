namespace OberstoneERP.Modules.Platform.Notifications.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class Notification : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? RecipientId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Message { get; set; }
    public NotificationType NotificationType { get; set; } = NotificationType.InApp;
    public NotificationPriority Priority { get; set; } = NotificationPriority.Normal;
    public string? EntityType { get; set; }
    public Guid? EntityId { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public bool IsSent { get; set; }
    public DateTime? SentAt { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class NotificationTemplate : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string? BodyTemplate { get; set; }
    public NotificationChannel Channel { get; set; } = NotificationChannel.Email;
    public string? TriggerEvent { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class NotificationSubscription : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid UserId { get; set; }
    public string TriggerEvent { get; set; } = string.Empty;
    public NotificationChannel Channel { get; set; } = NotificationChannel.InApp;
    public bool IsSubscribed { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class AlertRule : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? KpiCode { get; set; }
    public string? Condition { get; set; }
    public decimal? ThresholdValue { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum NotificationType { InApp = 0, PushNotification = 1 }
public enum NotificationPriority { Low = 0, Normal = 1, High = 2, Urgent = 3 }
public enum NotificationChannel { Email = 0, SMS = 1, InApp = 2, Push = 3 }
