# Part Master Queries Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Move the three existing Part master GET routes into discoverable query handlers without changing client behavior.

**Architecture:** FastEndpoints handlers own authorization and execution; use scoped inventory data and local readiness facts. Share one pure Part mapper and one filtered page implementation, not a second service layer.

**Tech Stack:** net11.0, Runtime Async, FastEndpoints 8.1.0, EF Core 10.0.9, xUnit.

**Spec:** ../specs/2026-12-12-part-master-design.md

## Global Constraints

Work in inventory/part-master-queries from 5cf2050. No changes to POST/PUT, events, schema, applications or databases. Lead handles Git. Paths below relative to src/Modules/Inventory.Items except integration tests.

---

### Task 1: Preserve the Part read contract while replacing wrappers

- [x] Add tests/OberstoneERP.Setup.IntegrationTests/PartQueryTests.cs using existing scoped HTTP fixtures. Exercise search, hydration, detail, permission and isolation. Verify unique new handlers before implementation with a failing architecture assertion, for example:
```csharp
Assert.Single(typeof(PartSetupService).Assembly.GetTypes(), type => type.Name == "SearchPartsHandler");
```
Run `dotnet run --project tests/OberstoneERP.Setup.IntegrationTests -- --filter PartQueryTests`. Existing HTTP behavior should pass and the architecture check should fail.
- [x] Replace only first three endpoints in SetupEndpoints.cs with Queries/SearchPartsHandler.cs, Queries/HydratePartsHandler.cs, Queries/GetPartHandler.cs. Keep ListRequest, PageResult<PartDto>, PartDto and original JSON. Move reusable PartDto to Shared/Contracts/PartDto.cs retaining namespace. Extract Dto construction from PartSetupService.cs to Mappers/PartMapper.cs with validation, evidence and capabilities as inputs. Keep existing reusable readiness logic, not duplicate code.
```csharp
Api.RequirePermission(scope, "Inventory.Items.Read");
// Detail: after scoped lookup or PartNotFound (404)
Api.SetEtag(HttpContext, part.Version);
```
- [x] Move List and HydrateParts logic out of PartSetupService.cs and ReadSetupService.cs. Scope by tenant/company, exclude deleted; default excludes archived. Hydration requires IDs and includes archived. Preserve ParseIds, search keywords, maximum page size, stable ordering and HasMore via an extra row:
```csharp
var rows = query.OrderBy(x => x.ItemNumber).ThenBy(x => x.Id)
    .Skip(Api.PageOffset(page, size)).Take(size + 1);
```
Use cancellation for async database operations. Adapt direct verification callers; do not retain old read entrypoints. No publishing on GET.
- [x] Repeat focused tests, then `dotnet run --project tests/OberstoneERP.Setup.IntegrationTests` and `dotnet run --project src/Modules/Inventory.Items/Verification`; require no failures and account for nine physical-provider skips. Verify OpenAPI and no double registration. Request independent review, then lead verifies Release and commits, pushes and merges the tested branch.
