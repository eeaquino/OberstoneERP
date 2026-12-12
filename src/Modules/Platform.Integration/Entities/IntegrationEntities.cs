namespace OberstoneERP.Modules.Platform.Integration.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class IntegrationEndpoint : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? BaseUrl { get; set; }
    public EndpointDirection Direction { get; set; } = EndpointDirection.Outbound;
    public string? AuthType { get; set; }
    public string? CredentialsEncrypted { get; set; }
    public int RetryCount { get; set; } = 3;
    public int TimeoutSeconds { get; set; } = 30;
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<IntegrationLog> Logs { get; set; } = [];
}

public class IntegrationLog : BaseEntity
{
    public Guid IntegrationEndpointId { get; set; }
    public Guid CompanyId { get; set; }
    public string MessageType { get; set; } = string.Empty;
    public string? ReferenceId { get; set; }
    public IntegrationStatus Status { get; set; } = IntegrationStatus.Success;
    public string? RequestPayload { get; set; }
    public string? ResponsePayload { get; set; }
    public string? ErrorMessage { get; set; }
    public int DurationMs { get; set; }
    public DateTime Timestamp { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual IntegrationEndpoint IntegrationEndpoint { get; set; } = null!;
}

public class Webhook : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Url { get; set; }
    public string? Secret { get; set; }
    public string? EventTypes { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class ApiKey : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string KeyName { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum EndpointDirection { Outbound = 0, Inbound = 1, Bidirectional = 2 }
public enum IntegrationStatus { Pending = 0, Success = 1, Failed = 2, Retrying = 3 }
