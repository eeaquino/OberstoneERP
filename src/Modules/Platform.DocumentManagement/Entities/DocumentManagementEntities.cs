namespace OberstoneERP.Modules.Platform.DocumentManagement.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class Document : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string? Title { get; set; }
    public Guid? DocumentTypeId { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    public string? EntityType { get; set; }
    public string? Tags { get; set; }
    public bool IsArchived { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual DocumentType? DocumentType { get; set; }
    public virtual ICollection<DocumentVersion> Versions { get; set; } = [];
}

public class DocumentVersion : BaseEntity
{
    public Guid DocumentId { get; set; }
    public Guid CompanyId { get; set; }
    public int VersionNumber { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StoragePath { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string? ChangeNotes { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Document Document { get; set; } = null!;
}

public class DocumentType : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? AllowedExtensions { get; set; }
    public long? MaxFileSize { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
