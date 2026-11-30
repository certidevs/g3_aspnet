# Copilot instructions

## Build and test

Run these commands from the repository root. The solution targets `net10.0`; `global.json` selects .NET SDK `10.0.100` with `latestFeature` roll-forward.

```bash
dotnet restore G3AspNet.sln
dotnet build G3AspNet.sln
dotnet test G3AspNet.sln
```

Run one test by fully qualified name:

```bash
dotnet test tests/G3AspNet.Tests/G3AspNet.Tests.csproj --filter "FullyQualifiedName~G3AspNet.Tests.ImageUploadResultTests.Failure_DoesNotReportASuccessfulUpload"
```

GitHub Actions restores the solution, builds Release without restoring again, then runs tests without rebuilding:

```bash
dotnet restore G3AspNet.sln
dotnet build G3AspNet.sln --configuration Release --no-restore
dotnet test G3AspNet.sln --configuration Release --no-build --verbosity normal
```

Run the web app locally with `dotnet run --project G3AspNet.csproj --launch-profile http`. Restore the pinned EF Core CLI tool before using `dotnet ef`:

```bash
dotnet tool restore
```

The project has no EF migrations. In `Development` the database is dropped and recreated from the entities on every start (`Database:RecreateOnStartup`); elsewhere it is kept. Never generate migrations.

## Architecture

- This is a single ASP.NET Core MVC web project (`G3AspNet.csproj`) plus an xUnit project under `tests/G3AspNet.Tests` with unit tests and `WebApplicationFactory` integration tests (`Integration/`). `SparePart.Stock` and `Repair.Status` are concurrency tokens (`DataConflictFilter` reports conflicts); dates are stored in UTC and edited in local time. `Program.cs` configures dependency injection, Identity (with TOTP 2FA), SQLite, MVC, cookie authentication, authorization policies, login rate limiting, status code pages, static files, routing, and the global antiforgery filter.
- HTTP endpoints live in `Controllers`; Razor pages are under the matching `Views` folders. Controllers handle request validation and HTTP responses, while account/profile/admin user operations are grouped in `Services/UserService`. Request and page data is carried by feature-specific `ViewModels`.
- Authorization lives in `Authorization/`: a fallback policy requires an authenticated user, `PolicyNames.GestionTaller` and `PolicyNames.SoloAdmin` restrict by role, and resource handlers (`Vehicle`, `Repair`, `RepairPart`) check ownership, mechanic assignment and closed state through `IAuthorizationService` with `WorkshopOperations`. Controllers that modify a closed repair must also require `confirmClosed`.
- `ApplicationDbContext` derives from `IdentityDbContext<ApplicationUser>`. `DbInitializer.InitializeAsync` optionally drops the SQLite database (`Database:RecreateOnStartup`), creates the schema if missing (no migrations), ensures the `Admin`, `User`, `Customer` and `Mechanic` roles, creates the first administrator from `AdminAccount:*` when none exists, and loads demo accounts and domain rows only if `SeedData:Enabled` and the database had no accounts. Both flags are enabled only in `appsettings.Development.json`. The SQLite connection and image-upload settings come from `appsettings*.json`.
- `ImageStorage` writes validated image uploads to `wwwroot/uploads/avatars`; the database stores only the generated filename. Extend `ImageFolder` and the related storage/view paths consistently when adding another image category.
- The domain (`Vehicle`, `Repair`, `RepairPart` as the join table between `Repair` and `SparePart`, `SparePart`) lives under `Models` and is exposed as `DbSet`s in `ApplicationDbContext`. Every relationship is configured in `OnModelCreating` with an explicit `OnDelete` (`Restrict` by default and for anything related to `ApplicationUser`; `Cascade` only for `RepairPart` -> `Repair`). When adding a domain class, add its `DbSet`, configure its relationships there and add demo rows to `DbInitializer`.

## Repository conventions

- Keep namespaces aligned with folders using the `G3AspNet.*` root namespace. C# uses nullable reference types, implicit usings, file-scoped namespaces, and four-space indentation as configured in `.editorconfig`.
- Keep controller actions thin: use feature-specific view models, check `ModelState.IsValid` on form posts, delegate reusable account/user logic to services, and return the matching view or a redirect/appropriate HTTP result. Use `[HttpGet]`/`[HttpPost]` attributes and the named policies for access control, mark public actions with `[AllowAnonymous]`, and apply the same visibility filter to lists as to details. POST requests are protected globally by `AutoValidateAntiforgeryTokenAttribute`.
- Use `RoleNames` instead of repeating role string literals. For the authenticated user's ID, use `ClaimsPrincipalExtensions.GetRequiredUserId()` rather than parsing claims in each controller.
- The team works directly on `main`: `git pull` before every `git push`, small commits, and do not change another person's entity, controller or views without telling them.
- Do not create EF migrations. Schema changes are just changes to the entities and `OnModelCreating`; only `Development` recreates the database, and `EnsureCreated` never updates an existing one.
- Preserve the separation between app and test projects: the web project excludes `tests/**` from its default items, and tests reference the web project from `tests/G3AspNet.Tests`.
