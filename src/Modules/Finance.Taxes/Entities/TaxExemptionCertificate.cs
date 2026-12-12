namespace OberstoneERP.Modules.Finance.Taxes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a tax exemption certificate held by a customer.
/// Used to validate and track customer tax-exempt status.
/// </summary>
public class TaxExemptionCertificate : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CustomerId { get; set; }
    public string CertificateNumber { get; set; } = string.Empty;
    public string IssuingAuthority { get; set; } = string.Empty;
    public DateTime IssueDate { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public string? Description { get; set; }
    public bool IsVerified { get; set; }
    public DateTime? VerifiedDate { get; set; }
    public Guid? VerifiedBy { get; set; }
    public TaxExemptionCertificateStatus Status { get; set; } = TaxExemptionCertificateStatus.Active;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum TaxExemptionCertificateStatus
{
    Active = 0,
    Expired = 1,
    Revoked = 2,
    PendingVerification = 3
}