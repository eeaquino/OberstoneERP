namespace OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a generic file attachment linked to any entity.
/// Supports attachment of invoices, receipts, contracts, and other documents.
/// </summary>
public class DocumentAttachment : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DocumentAttachmentCategory Category { get; set; } = DocumentAttachmentCategory.Other;
    public bool IsPublic { get; set; }
    public Guid UploadedBy { get; set; }
    public DateTime UploadedAt { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum DocumentAttachmentCategory
{
    Invoice = 0,
    Receipt = 1,
    Contract = 2,
    Statement = 3,
    TaxDocument = 4,
    Correspondence = 5,
    Report = 6,
    Other = 99
}