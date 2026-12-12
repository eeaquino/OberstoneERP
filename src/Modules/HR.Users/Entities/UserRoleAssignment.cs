namespace OberstoneERP.Modules.HR.Users.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Join entity linking a User to a Role (many-to-many).
/// </summary>
public class UserRoleAssignment : BaseEntity
{
    /// <summary>
    /// The user who has this role.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// The role assigned to the user.
    /// </summary>
    public Guid RoleId { get; set; }

    /// <summary>
    /// Optional: who granted this role assignment.
    /// </summary>
    public Guid? GrantedBy { get; set; }

    /// <summary>
    /// Optional: when this role assignment expires (null = indefinite).
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    // ── Navigation Properties ──

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual User User { get; set; } = null!;
    public virtual Role Role { get; set; } = null!;
}
