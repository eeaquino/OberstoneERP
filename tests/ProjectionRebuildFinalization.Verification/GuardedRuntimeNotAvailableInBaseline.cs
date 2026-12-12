using OberstoneERP.Infrastructure.Setup;

// TEST-ONLY compile seam for frozen 327 baseline, which predates the production instance method.
// Never executes action or claims admission; the updated production instance method takes precedence.
internal static class GuardedRuntimeNotAvailableInBaseline
{
 public static Task<T> WithWorkerLeaseAsync<T>(this ProjectionEpochRuntime runtime,ProjectionRebuildWorkerLease lease,Func<Task<T>> action,CancellationToken ct=default)
  =>throw new InvalidOperationException("MissingGuardedRuntimeAdmissionInFrozenBaseline");
}
