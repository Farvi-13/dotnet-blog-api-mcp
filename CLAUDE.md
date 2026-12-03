# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview
ASP.NET Core (.NET 10) Web API for a blog: posts, comments, JWT auth. EF Core with SQLite, xUnit tests. Solution file is `BlogApi.slnx` (projects `BlogApi/` and `BlogApi.Tests/`). Code comments and user-facing error messages are in Ukrainian — keep that style.

## Commands
Run from the repo root unless noted.

```bash
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~CommentServiceTests"                          # one class
dotnet test --filter "FullyQualifiedName~PostsApiTests.CreatePost_ValidRequest_Returns201WithLocation"  # one test
dotnet run --project BlogApi                       # http://localhost:5217 (Development)

# EF Core migrations (run inside BlogApi/, requires dotnet-ef tool)
dotnet ef migrations add <Name>
dotnet ef database update

# Docker (needs JWT_KEY in root .env, see .env.example)
docker compose up --build                           # API on :8080, SQLite in volume at /data/blog.db
```

Local runs need `Jwt:Key` (not in appsettings). Set it via user secrets: `dotnet user-secrets set "Jwt:Key" "<32+ char key>" --project BlogApi`. Manual requests live in `BlogApi/BlogApi.http`.

## Architecture
- **Layering:** Controllers → services (interface + implementation, registered scoped in `Program.cs`) → `BlogDbContext`. Controllers never touch the DbContext directly.
- **DTOs vs entities:** entities in `Models/`, request/response records in `Dtos/`. Mapping lives in `Dtos/PostMappings.cs`: DB queries project with the `PostMappings.ResponseProjection` expression (translated to SQL, joins `Author` for `AuthorName`); the `ToResponse`/`ToDetailsResponse` extension methods work on materialized entities and need `Author` (and `Comments`) loaded.
- **Service result conventions:** "not found" is signalled by returning `null` (or `false`); operations that need ownership checks return the `OperationResult` enum (`Success`/`NotFound`/`Forbidden`) which controllers map to 204/404/403 via a `switch`.
- **Auth:** `Auth/` holds `AuthService` (register/login, `PasswordHasher<User>`), `TokenService` (issues JWT via `JsonWebTokenHandler`), `JwtOptions` bound from the `Jwt` config section and validated with data annotations on start (`ValidateOnStart`, key ≥ 32 chars); JwtBearer options are configured from `IOptions<JwtOptions>`. `/api/auth/login` and `/register` use the `RateLimitPolicies.Auth` fixed-window limiter (10/min per IP, 429). Users have a required, non-unique `DisplayName` returned as `AuthorName` on posts. `MapInboundClaims = false`, so claims keep JWT names (`sub`, `email`); get the current user id with `User.GetUserId()` (`Auth/ClaimsPrincipalExtensions.cs`). `PostsController` is `[Authorize]` with `[AllowAnonymous]` on reads; only the post's author may update/delete it. `CommentsController` currently has no authorization and `Comment.Author` is a free-text string, not a user FK.
- **MCP:** `Mcp/PostTools.cs` exposes `search_posts`, `get_post`, `create_post`, `update_post` (no delete, no comments) on `/mcp` via `ModelContextProtocol.AspNetCore`, stateless HTTP transport, `RequireAuthorization()` like the controllers. Tools are static methods that get `IPostService` / `IHttpContextAccessor` injected as parameters and only call the service. Tool descriptions and error messages are in **English** (code comments stay Ukrainian); errors are thrown as `McpException`. DTO validation is run manually with `Validator.TryValidateObject`, since `[ApiController]` doesn't apply. `PostService.SearchAsync` is case-sensitive (SQLite `instr()`), a known limitation.
- **Data model:** User 1→N Post (`Restrict` on delete), Post 1→N Comment (`Cascade`). Unique index on `User.Email` (emails are stored trimmed + lower-cased). Relationships are configured in `Data/BlogDbContext.OnModelCreating`; length limits via `[MaxLength]` on entities and `[StringLength]` on request DTOs.
- **Startup:** `Program.cs` calls `db.Database.Migrate()` on every start, so new migrations apply automatically. Errors go through `AddProblemDetails` + `UseExceptionHandler`. OpenAPI document is mapped only in Development.

## Tests
- `BlogApiFactory` (`WebApplicationFactory<Program>`) replaces the DbContext with an in-memory SQLite connection kept open for the factory lifetime and injects a test `Jwt:Key`. Each test class creates its own factory per test (constructor/`Dispose`), so tests are isolated.
- Integration tests authenticate with the `client.AuthenticateAsync()` extension (`TestHelpers.cs`), which registers a user and sets the Bearer header.
- MCP integration tests (`McpToolsTests`) use `McpClient` + `HttpClientTransport` (Streamable HTTP) over `factory.CreateClient()`; tool errors come back as `IsError` with the message wrapped by the SDK, so assert with `Contains`.
- Service unit tests (`CommentServiceTests`, `PostServiceTests`) build `BlogDbContext` directly on in-memory SQLite with `EnsureCreated()`; posts need an `Author` user because of the FK.
