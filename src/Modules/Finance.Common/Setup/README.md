# Finance.Common setup API

Owner: existing Tenant, Currency, Company and Site entities; no alternate masters.

Routes `/api/v1/tenants`, `/currencies`, `/companies`, `/sites` provide GET page/search, GET `/{id}`, GET `/options`, POST `/hydrate` (IDs, maximum 100), GET `/metadata`, POST create, PUT `/{id}`, DELETE `/{id}` (archive). PUT and DELETE require strong If-Match. Detail and saved responses include ETags. Scope comes exclusively from the authenticated request, never request bodies. Tenant/company creation uses the authenticated tenant/company IDs. Currency/site IDs use UUIDv7.

Permissions are `scope.{catalog}.read|create|update|archive`. Choices and hydration are read-permission protected. Options exclude inactive/archived rows; hydration deliberately retains them. Company choices are only the current authenticated company, not all tenant companies. Tenant choices are only the authenticated tenant.

Client bootstrap order: tenant -> currency -> company -> site. Currency precision/code are immutable; company default currency requires an active currency in the same tenant. Retiring a currency used by active company defaults is rejected. Tenant time zone defaults UTC; sites require an explicit valid time zone.

Each catalog has POST `/reference-bootstrap` with page/pageSize and optional correlationId. Requires `setup.bootstrap` plus catalog read. Publishes bounded full snapshots (including retired rows) with new event IDs and unchanged source versions, and persists an owner audit receipt in the same store transaction. This endpoint only republishes existing owner rows, not seeds or cross-owner calls.

Company/site writes publish `ScopeReferenceChangedV1`; tenant/currency writes publish distinct `BootstrapReferenceChangedV1`. Company snapshots (live create/update/archive and reference bootstrap) include optional `CurrencyId` from the authoritative existing `Company.DefaultCurrencyId`; Site snapshots leave it null. This backward-compatible contract field adds no database column. Legacy snapshots without it represent unknown currency evidence and consumers must not infer a currency. Events + changes use `IModuleStore<FinanceCommonModule>.WriteAsync` and transaction-local PublishAsync. Host supplies durable idempotency, authenticated claims, Problem Details, store transaction/outbox and concurrency translation.

Composition: AddFinanceCommonSetup, AddFinanceCommonSetupEntities after legacy mappings, endpoint assembly discovery. Tenant has a provider-neutral Version plus audit actor IDs; BaseEntity.Version supplied by parent. New bootstrap audit table requires a reviewed migration. No migration or database update was created/run. Existing tenant/currency defaults and global unique tenant-code collisions must be reviewed during that migration; provider uniqueness collisions are handled by the host.
