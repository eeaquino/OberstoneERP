namespace OberstoneERP.Modules.Finance.Controlling.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a costing version for maintaining multiple cost scenarios.
/// Examples: Actual, Standard, Planned, Simulation.
/// </summary>
public class CostingVersion : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public CostingVersionType VersionType { get; set; }
    public CostingMethod CostingMethod { get; set; } = CostingMethod.StandardCosting;
    public bool IsCurrent { get; set; }
    public DateTime? EffectiveDate { get; set; }
    public bool IsLocked { get; set; }
    public bool IsActive { get; set; } = true;
}

public enum CostingVersionType
{
    Actual = 0,
    Standard = 1,
    Planned = 2,
    WhatIf = 3,
    Frozen = 4
}