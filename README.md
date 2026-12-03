# BlogApi

## About

BlogApi is a blog backend built with ASP.NET Core and .NET 10. It supports user registration with JWT authentication, posts that only their authors can edit, and comments. I built it to learn .NET and C# after working with Java and Spring. The most interesting part is the MCP server: it lets AI agents like Claude Code search, read, create and update posts, while the same authentication and permission checks protect the data.

## Tech stack

- .NET 10, ASP.NET Core Web API (controllers)
- EF Core 10 with SQLite, code-first migrations
- JWT bearer authentication, passwords hashed with ASP.NET Core Identity `PasswordHasher`
- MCP server via `ModelContextProtocol.AspNetCore`
- xUnit, `WebApplicationFactory` integration tests on in-memory SQLite
- Docker / Docker Compose

## Features

- Register, log in and get the current user (`/api/auth/register`, `/api/auth/login`, `/api/auth/me`). Login returns a JWT valid for 60 minutes.
  - Registration takes `email`, `displayName` (2–50 characters) and `password` (8+ characters).
  - Login and register are rate-limited to 10 requests per minute per IP (429 above that).
- Posts (`/api/posts`): list, get by id (with comments), search by title (`/api/posts/search?title=...`), create, update, delete.
  - Responses include `authorName` and `updatedAt` (`null` until the post is edited). Content is limited to 20,000 characters.
  - Reads are anonymous; writes require a token.
  - Only the post's author can update or delete it.
- Comments (`/api/posts/{postId}/comments`): list, add, delete.
  - No authorization yet; the author is a free-text field.
  - Deleting a post deletes its comments.
- MCP endpoint at `/mcp` with post tools (see [MCP server](#mcp-server)).
- Errors are returned as RFC 7807 Problem Details.
- All dates are UTC.

## Architecture

```
BlogApi/
  Controllers/   HTTP endpoints, map service results to status codes
  Services/      business logic (IPostService, ICommentService)
  Mcp/           MCP tools, thin wrappers over IPostService
  Auth/          AuthService, TokenService, JWT options
  Data/          BlogDbContext, UTC DateTime converter
  Models/        EF Core entities (User, Post, Comment)
  Dtos/          request/response records and mapping extensions
  Migrations/    EF Core migrations
BlogApi.Tests/   unit and integration tests
```

- Controllers and MCP tools call services; only services use `BlogDbContext`.
- Services signal "not found" with `null`/`false`. Operations with ownership checks return `OperationResult` (`Success` / `NotFound` / `Forbidden`).
- Data model: User 1→N Post, Post 1→N Comment.
- Migrations are applied automatically on startup.

## Getting started (Docker)

```bash
cp .env.example .env
# set JWT_KEY in .env to a random string of at least 32 characters
docker compose up --build
```

The API listens on `http://localhost:8080`. The SQLite database is stored in the `blog-data` volume at `/data/blog.db`.

## Running locally

Requires the .NET 10 SDK. `Jwt:Key` is not in `appsettings.json`; set it with user secrets:

```bash
dotnet user-secrets set "Jwt:Key" "<random string, 32+ characters>" --project BlogApi
dotnet run --project BlogApi
```

The API listens on `http://localhost:5217` (Development). The database file `blog.db` is created in `BlogApi/`. The OpenAPI document is available at `/openapi/v1.json` in Development only.

Sample requests are in `BlogApi/BlogApi.http`.

## MCP server

Streamable HTTP endpoint at `/mcp`. It requires the same JWT as the API, and every call runs as the token's user.

| Tool | Description |
|---|---|
| `search_posts(query, limit = 10)` | Searches title and content, returns `id`, `title`, `createdAt`, newest first. `limit` is clamped to 1–50. Search is case-sensitive. |
| `get_post(id)` | Returns a post without comments. |
| `create_post(title, content)` | Creates a post as the current user. |
| `update_post(id, title, content)` | Updates a post; only its author can do this. |

There are no tools for deleting posts or working with comments.

### Connect to Claude Code

1. Get a token (register once, then log in):

   ```bash
   curl -X POST http://localhost:5217/api/auth/login \
     -H "Content-Type: application/json" \
     -d '{"email":"you@example.com","password":"YourPassword"}'
   ```

   Use the `token` field from the response.

2. Add the server:

   ```bash
   claude mcp add --transport http blog-api http://localhost:5217/mcp \
     --header "Authorization: Bearer <token>"
   ```

For Docker, use `http://localhost:8080`. The token expires after 60 minutes. When it does, remove the server with `claude mcp remove blog-api` and add it again with a new token.

## Tests

```bash
dotnet test
```

- Service unit tests use in-memory SQLite.
- Integration tests start the app with `WebApplicationFactory`. They cover the HTTP API and the MCP tools.
- No `Jwt:Key` setup is needed; the tests use their own key.
