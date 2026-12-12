namespace OberstoneERP.Modules.Finance.Taxes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Maps a tax code to a specific box/field on a tax return form.
/// E.g., Box 1 on VAT return, Box 6a on 1099 form.
/// </summary>
public class TaxReportBox : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid TaxCodeId { get; set; }
    public string ReportType { get; set; } = string.Empty;
    public string BoxCode { get; set; } = string.Empty;
    public string? BoxDescription { get; set; }
    public TaxReportBoxSign Sign { get; set; } = TaxReportBoxSign.Positive;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual TaxCode TaxCode { get; set; } = null!;
}

public enum TaxReportBoxSign
{
    Positive = 0,
    Negative = 1
}