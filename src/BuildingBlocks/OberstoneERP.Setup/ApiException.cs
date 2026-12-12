namespace OberstoneERP.Setup;

/// <summary>Safe public API failure translated centrally to Problem Details by the host.</summary>
public sealed class ApiException : Exception
{
    public int Status { get; }
    public string Code { get; }
    public string? Field { get; }

    public ApiException(int status, string code, string message, string? field = null)
        : base(message)
    {
        if (status is < 400 or > 599)
            throw new ArgumentOutOfRangeException(nameof(status), "API failures require a 4xx or 5xx HTTP status.");
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Status = status;
        Code = code;
        Field = field;
    }
}
