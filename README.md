# OberstoneERP

Build with the .NET 11 SDK. [Directory.Build.targets](Directory.Build.targets) enables runtime async for `net11.0` projects in Debug and Release. Restore `Anoi.ModuleMessenger.*` from `H:\Nuget` using [NuGet.Config](NuGet.Config).

## Architecture and development

- [Modules and capabilities](MODULES_OVERVIEW.md)
- [AI developer instructions](AI_Instructions.md)
- [Part / Product / Revision implementation plan](docs/Part-Product-Revision-Implementation-Plan.md): approved scope and implementation gates for manufacturing methods, inventory policies, inherited accounting setup, and client lookup requirements.
- [Setup API client guide](docs/Setup-Client-Guide.md): owner routes, ETags/idempotency, purchased/manufactured journeys, readiness and explicit operational limits.
- [Module messaging — Anoi.ModuleMessenger 1.0.2](docs/Module-Messaging.md): mandatory guidance for future module events, atomic outbox publishing, consumer ownership, recovery, tests, and migration review.
