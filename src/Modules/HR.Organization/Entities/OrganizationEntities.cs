namespace OberstoneERP.Modules.HR.Organization.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.HR.Common.Entities;

public class OrganizationUnit : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public OrgUnitType UnitType { get; set; } = OrgUnitType.Department;
    public Guid? ParentUnitId { get; set; }
    public Guid? ManagerId { get; set; }
    public int Level { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual OrganizationUnit? ParentUnit { get; set; }
    public virtual ICollection<OrganizationUnit> ChildUnits { get; set; } = [];
    public virtual ICollection<Position> Positions { get; set; } = [];
}

public class Position : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid OrganizationUnitId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Guid? JobGradeId { get; set; }
    public int FTE { get; set; } = 1;
    public int Headcount { get; set; }
    public int FilledCount { get; set; }
    public PositionStatus Status { get; set; } = PositionStatus.Active;
    public string? Description { get; set; }
    public bool IsKeyPosition { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual OrganizationUnit OrganizationUnit { get; set; } = null!;
    public virtual JobGrade? JobGrade { get; set; }
}

public class JobGrade : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int GradeLevel { get; set; }
    public decimal? SalaryRangeMin { get; set; }
    public decimal? SalaryRangeMid { get; set; }
    public decimal? SalaryRangeMax { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<Position> Positions { get; set; } = [];
}

public class HeadcountPlan : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid OrganizationUnitId { get; set; }
    public Guid FiscalYearId { get; set; }
    public int PlannedHeadcount { get; set; }
    public decimal PlannedCost { get; set; }
    public int ActualHeadcount { get; set; }
    public decimal ActualCost { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual OrganizationUnit OrganizationUnit { get; set; } = null!;
}

public enum OrgUnitType { Company = 0, Division = 1, Department = 2, Team = 3, CostCenter = 4, ProfitCenter = 5 }
public enum PositionStatus { Draft = 0, Active = 1, Frozen = 2, Closed = 3 }
