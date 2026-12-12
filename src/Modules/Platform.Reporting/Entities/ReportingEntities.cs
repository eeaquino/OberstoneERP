namespace OberstoneERP.Modules.Platform.Reporting.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class Report : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ReportCategory Category { get; set; } = ReportCategory.General;
    public string? QueryDefinition { get; set; }
    public string? ChartConfig { get; set; }
    public bool IsSystem { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<ReportParameter> Parameters { get; set; } = [];
}

public class ReportParameter : BaseEntity
{
    public Guid ReportId { get; set; }
    public Guid CompanyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public ParameterDataType DataType { get; set; } = ParameterDataType.String;
    public string? DefaultValue { get; set; }
    public bool IsRequired { get; set; }
    public int SortOrder { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Report Report { get; set; } = null!;
}

public class Dashboard : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? LayoutConfig { get; set; }
    public bool IsSystem { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class KpiMetric : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? QueryDefinition { get; set; }
    public string? Format { get; set; }
    public decimal? TargetValue { get; set; }
    public decimal? WarningThreshold { get; set; }
    public decimal? CriticalThreshold { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum ReportCategory { General = 0, Finance = 1, Sales = 2, Purchasing = 3, Inventory = 4, HR = 5, Manufacturing = 6 }
public enum ParameterDataType { String = 0, Integer = 1, Decimal = 2, DateTime = 3, Boolean = 4, List = 5 }
