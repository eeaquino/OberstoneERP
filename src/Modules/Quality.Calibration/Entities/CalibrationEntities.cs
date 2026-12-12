namespace OberstoneERP.Modules.Quality.Calibration.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Quality.Common.Entities;

public class MeasuringEquipment : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? SerialNumber { get; set; }
    public string? EquipmentType { get; set; }
    public string? Location { get; set; }
    public string? Manufacturer { get; set; }
    public decimal? RangeMin { get; set; }
    public decimal? RangeMax { get; set; }
    public string? Accuracy { get; set; }
    public int CalibrationIntervalDays { get; set; } = 365;
    public EquipmentStatus Status { get; set; } = EquipmentStatus.Active;
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<CalibrationRecord> CalibrationRecords { get; set; } = [];
}

public class CalibrationRecord : BaseEntity
{
    public Guid MeasuringEquipmentId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime CalibrationDate { get; set; }
    public DateTime? NextCalibrationDate { get; set; }
    public string? CalibratedBy { get; set; }
    public string? CertificateNumber { get; set; }
    public CalibrationResult Result { get; set; } = CalibrationResult.Pass;
    public string? Notes { get; set; }
    public string? StandardUsed { get; set; }
    public decimal? MeasuredValue { get; set; }
    public decimal? Deviation { get; set; }
    public bool IsWithinTolerance { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual MeasuringEquipment MeasuringEquipment { get; set; } = null!;
}

public enum EquipmentStatus { Active = 0, OutOfCalibration = 1, Damaged = 2, Retired = 3 }
public enum CalibrationResult { Pass = 0, ConditionalPass = 1, Fail = 2 }
