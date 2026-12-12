using OberstoneERP.Modules.Manufacturing.Engineering.Tests;
// Direct executable runner avoids testhost process-monitor privileges in restricted CI environments.
var suite=new EngineeringTests();
var cases=new (string Name,Func<Task> Run)[]{
 (nameof(suite.ConstructionDoesNotReadHttpIdentityAndUnauthorizedBusinessCallsStillReject),suite.ConstructionDoesNotReadHttpIdentityAndUnauthorizedBusinessCallsStillReject),
 (nameof(suite.HalfOpenDateQuantityAndSiteConflicts),()=>{suite.HalfOpenDateQuantityAndSiteConflicts();return Task.CompletedTask;}),
 (nameof(suite.MissingReferencesRetainDraftAndPreventApproval),suite.MissingReferencesRetainDraftAndPreventApproval),
 (nameof(suite.ApprovedParentAvoidsCycleAndReleasedSnapshotSurvivesRevocation),suite.ApprovedParentAvoidsCycleAndReleasedSnapshotSurvivesRevocation),
 (nameof(suite.OutputUomMustMatchCurrentCanonicalPartBaseEvenWithKnownConversion),suite.OutputUomMustMatchCurrentCanonicalPartBaseEvenWithKnownConversion),
 (nameof(suite.DuplicateOutOfOrderTombstoneCannotResurrect),suite.DuplicateOutOfOrderTombstoneCannotResurrect),
 ("BomReleaseThenChanged",()=>suite.BomActiveStatusAndReleaseHydrateInEitherOrder(false)),
 ("BomChangedThenRelease",()=>suite.BomActiveStatusAndReleaseHydrateInEitherOrder(true)),
 ("BomNewerArchiveBeforeRelease",()=>suite.BomArchiveBeforeLateReleasePreservesHistoricalPayloadWithoutResurrection(false)),
 ("BomSameVersionArchiveBeforeRelease",()=>suite.BomArchiveBeforeLateReleasePreservesHistoricalPayloadWithoutResurrection(true)),
 (nameof(suite.PreconditionsAndApprovedImmutability),suite.PreconditionsAndApprovedImmutability),
 (nameof(suite.WaitingReleaseResumesWithDurableEvidence),suite.WaitingReleaseResumesWithDurableEvidence),
 (nameof(suite.ManufacturedAllocationsUseStableOperationIdentityAndCatalogInvalidation),suite.ManufacturedAllocationsUseStableOperationIdentityAndCatalogInvalidation),
 (nameof(suite.RelationalTransactionRollsBackBusinessAndOutbox),suite.RelationalTransactionRollsBackBusinessAndOutbox),
 (nameof(suite.EcoApprovalNeverMeansImplementationAndExactOwnerConfirmationsRequired),suite.EcoApprovalNeverMeansImplementationAndExactOwnerConfirmationsRequired),
 (nameof(suite.EcoReleaseWaitsForActualMethodSagaThenConfirmsOnlySuccess),suite.EcoReleaseWaitsForActualMethodSagaThenConfirmsOnlySuccess),
 (nameof(suite.EcoFailureDoesNotSkipOtherApprovedLinesOrPretendExternalMutationWasItsSuccess),suite.EcoFailureDoesNotSkipOtherApprovedLinesOrPretendExternalMutationWasItsSuccess),
 (nameof(suite.EcoExpiredCommandPersistsTimeoutAndExplicitRetryKeepsSameLineWithoutFakeSuccess),suite.EcoExpiredCommandPersistsTimeoutAndExplicitRetryKeepsSameLineWithoutFakeSuccess),
 ("EcoPendingAuthorityCannotChange",()=>suite.EcoImmutableDelegationRejectsChangedAuditDeadlineGrantsOperationAndCorrelation(true)),
 ("EcoTerminalAuthorityCannotChange",()=>suite.EcoImmutableDelegationRejectsChangedAuditDeadlineGrantsOperationAndCorrelation(false)),
 (nameof(suite.EcoPermissionsDigestAndStableLinesRejectForgedOrUnauthorizedExecution),suite.EcoPermissionsDigestAndStableLinesRejectForgedOrUnauthorizedExecution)
};
cases=cases.Concat(new[]{("SubcontractManufacturedPolicy",(Func<Task>)(()=>suite.SerializedSubcontractQuoteAllowsDefinitionReleaseAndRemainsFrozen("Manufactured"))),("SubcontractExplicitPolicy",(Func<Task>)(()=>suite.SerializedSubcontractQuoteAllowsDefinitionReleaseAndRemainsFrozen("Subcontract")))}).Concat(new[]{("Missing","SubcontractQuoteMissing"),("Currency","SubcontractCurrencyMismatch"),("UnknownCompanyCurrency","SubcontractCurrencyMismatch"),("Uom","SubcontractUomMismatch"),("Dates","SubcontractQuoteEffectivity"),("InactiveSupplier","InactiveReference"),("DeletedService","InactiveReference"),("InactiveCurrency","InactiveReference"),("WrongScope","ReferenceNotReady"),("PriceTamper","SubcontractQuoteEconomicsMismatch"),("OperationPin","SubcontractQuoteBindingMismatch"),("MissingSource","SubcontractSourceEvidenceMissing"),("UnknownId","InvalidSubcontractQuote")}.Select(x=>("SubcontractReject"+x.Item1,(Func<Task>)(()=>suite.SubcontractQuoteRequiresActualScopedEligibilityExactEconomicsAndCompleteDates(x.Item1,x.Item2))))).ToArray();
var failures=0;foreach(var test in cases){try{await test.Run();Console.WriteLine("PASS "+test.Name);}catch(Exception e){failures++;Console.Error.WriteLine("FAIL "+test.Name+"\n"+e);}}
Console.WriteLine($"{cases.Length-failures}/{cases.Length} passed.");return failures==0?0:1;
