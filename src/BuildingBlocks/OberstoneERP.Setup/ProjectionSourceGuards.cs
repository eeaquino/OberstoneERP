using Anoi.ModuleMessenger.Contracts;
using System.Security.Cryptography;
using System.Text.Json;

namespace OberstoneERP.Setup;

/// <summary>
/// Equal-version correction is reserved for the actual sealed import scope installed by infrastructure.
/// This helper neither establishes a claim nor authorizes importing a lower source version. Owners must
/// keep their greater-version guard and obtain this read-only context from trusted server DI only.
/// </summary>
public static class ProjectionSourceGuards
{
    public static bool AllowEqualVersionCorrection(IProjectionExecutionContext? context,
        string consumerOwner, IIntegrationEvent actualMessage)
    {
        if (context?.Current is not { IsStandby: true, ReadOnly: false, Import: { } import } scope ||
            string.IsNullOrWhiteSpace(consumerOwner) || scope.Owner != consumerOwner ||
            scope.TenantId == Guid.Empty || scope.GenerationId == Guid.Empty ||
            scope.GenerationId == ProjectionGenerations.Legacy || scope.OperationId == Guid.Empty ||
            scope.ClaimNumber <= 0 || scope.AllCompanies || import.ExportId == Guid.Empty ||
            import.FactOrdinal < 0 || actualMessage is null || actualMessage.EventId == Guid.Empty ||
            import.FactEventId != actualMessage.EventId ||
            import.Kind is not (ProjectionImportKind.AuthoritativeFrozen or ProjectionImportKind.DerivedReconciliation))
            return false;

        var type = actualMessage.GetType();
        var publisher = type.Assembly.GetName().Name;
        // The root closed contract registry and coordinator validate the manifest/seal before this scope
        // exists. Bind the actual executable contract again; never resolve a client-supplied type name.
        if (import.ContractName != type.FullName || string.IsNullOrWhiteSpace(import.SourceOwner) ||
            (publisher != import.SourceOwner && publisher != import.SourceOwner + ".Contracts") ||
            type.GetProperty("TenantId")?.GetValue(actualMessage) is not Guid tenant || tenant != scope.TenantId ||
            type.GetProperty("CompanyId")?.GetValue(actualMessage) is not Guid company || company != scope.CompanyId)
            return false;

        // Same canonical CLR serialization as ReliableHandler and FrozenExportCoordinator. Payload fields,
        // including tombstones/facets/timestamps, must match; presence of provenance alone is insufficient.
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(actualMessage, type)));
        return import.CanonicalPayloadHash == hash;
    }
}
