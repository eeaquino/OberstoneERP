namespace OberstoneERP.Modules.HR.Users.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.HR.Employees.Entities;

/// <summary>
/// Represents an ERP system user (login account).
/// A user may optionally be linked to an Employee record, but not all employees are users.
/// The relationship is User → Employee (one-way optional).
/// </summary>
public class User : BaseEntity
{
    /// <summary>
    /// Unique login username within the tenant.
    /// </summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// Email address used for login and notifications.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Hashed password for authentication.
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>
    /// Optional link to the employee record this user represents.
    /// Null for system-only or service accounts that are not tied to an employee.
    /// </summary>
    public Guid? EmployeeId { get; set; }

    /// <summary>
    /// Windows Security Identifier (SID) for integrated Windows authentication / SSO.
    /// Maps this ERP user to a domain user or group. Null if not using Windows auth.
    /// Example: "S-1-5-21-3623811015-3361044348-30300820-1013"
    /// </summary>
    public string? WindowsSid { get; set; }

    /// <summary>
    /// Whether this user account is active and can log in.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Whether the account is locked due to too many failed login attempts.
    /// </summary>
    public bool IsLocked { get; set; }

    /// <summary>
    /// Timestamp of the last successful login.
    /// </summary>
    public DateTime? LastLoginAt { get; set; }

    /// <summary>
    /// Number of consecutive failed login attempts since last successful login.
    /// </summary>
    public int FailedLoginAttempts { get; set; }

    /// <summary>
    /// If locked, the time when the lockout expires (null = indefinite until admin unlocks).
    /// </summary>
    public DateTime? LockoutEnd { get; set; }

    /// <summary>
    /// Whether the user must change password on next login.
    /// </summary>
    public bool RequirePasswordChange { get; set; }

    /// <summary>
    /// The user's preferred language/locale (e.g., "en-US", "de-DE").
    /// </summary>
    public string? Locale { get; set; }

    /// <summary>
    /// The user's preferred time zone IANA ID (e.g., "America/New_York").
    /// </summary>
    public string? TimeZoneId { get; set; }

    // ── Navigation Properties ──

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Employee? Employee { get; set; }
    public virtual ICollection<UserRoleAssignment> RoleAssignments { get; set; } = [];
}
