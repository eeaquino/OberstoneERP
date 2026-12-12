namespace OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines an email or notification template for system-generated communications.
/// Supports token replacement for dynamic content.
/// </summary>
public class NotificationTemplate : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public NotificationChannel Channel { get; set; } = NotificationChannel.Email;
    public string Subject { get; set; } = string.Empty;
    public string BodyTemplate { get; set; } = string.Empty;
    public string? RecipientRoles { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum NotificationChannel
{
    Email = 0,
    Sms = 1,
    InApp = 2,
    Webhook = 3
}