# Part Master Commands Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Move Part create and update to their own FastEndpoints without changing draft, concurrency or messaging behavior.

**Architecture:** The endpoint owns its write transaction. Use shared rules for applying PartSave, existing scoped data and audit methods, and a pure PartChangedV1 mapper shared with lifecycle operations.

**Tech Stack:** net11.0, Runtime Async, FastEndpoints, ModuleMessenger 1.0.2, EF10, xUnit.

**Spec:** ../specs/2026-12-12-part-master-design.md

## Global Constraints

Base 0a5061c, inventory/part-master-commands. No schema, application database, activation behavior, contract or UI changes. Paths below relative to src/Modules/Inventory.Items unless stated. Lead owns Git.

---

### Task 1: Preserve the HTTP and outbox contract while moving writes

- [x] Add tests/OberstoneERP.Setup.IntegrationTests/PartCommandTests.cs using PartQueryTests fixtures as reference. Test POST 201, Location, strong ETag, normalized draft and unresolved external references; PUT 200, version and draft reset; 428 missing, 412 stale, 409 archived; unauthorized, foreign group and cross-scope rejection; successful event and failure rollback. Characterize today’s HTTP responses first. Demonstrate missing handlers using assertions such as:
```csharp
Assert.Single(typeof(PartSetupService).Assembly.GetTypes(), t => t.Name == "UpdatePartHandler");
```
Run `dotnet run --project tests/OberstoneERP.Setup.IntegrationTests -- --filter PartCommandTests` and identify the expected failures.
- [x] Replace PartCreateEndpoint and PartUpdateEndpoint in SetupEndpoints.cs with Commands/CreatePartHandler.cs and Commands/UpdatePartHandler.cs. Move PartSave from SetupModels.cs to Shared/Contracts/PartSave.cs preserving namespace. Move Apply validation to Rules/PartSaveRules.cs, snapshot construction to Mappers/PartMapper.cs. Keep original guards and mapping fields. Remove Save from PartSetupService.cs. Use explicit flows inside store.WriteAsync, with create using parts.New(new Item { CompanyId = scope.CompanyId }) and store.Add; update checks permission then scoped lookup and:
```csharp
Api.RequireVersion(context, item.Version);
if (item.SetupStatus == PartSetupStatus.Archived)
    throw new ApiException(409, "Archived", "Archived part cannot be edited.");
PartSaveRules.Apply(parts, item, body);
parts.Change(item);
item.SetupStatus = PartSetupStatus.Draft;
```
- [x] End each transaction with:
```csharp
await store.SaveChangesAsync(token);
await store.PublishAsync(PartMapper.ToChangedEvent(item), token);
return parts.Dto(item);
```
Adapt mapper arguments for capabilities if required. Set response ETag and create Location after WriteAsync returns. HTTP middleware buffers these headers for receipt capture and commits the outer transaction before sending the response. Use a single path per command: an internal typed execution method in each handler can be called by Verification/Program.cs without duplicating logic. Keep unrelated endpoints and existing lifecycle event delivery.
- [x] Repeat focused tests, run `dotnet run --project tests/OberstoneERP.Setup.IntegrationTests` and `dotnet run --project src/Modules/Inventory.Items/Verification`. Require green suites and explain any provider skips or unexpected dispatcher errors. Lead requests independent review, runs Release, checks staged changes and merges only verified work.
