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

## Infrastructure (Azure, not deployed)

The `infra/` folder describes how BlogApi would run on Azure, written in Terraform. It has never been deployed because I don't have an Azure subscription. The code is checked only with `terraform fmt`, `init` and `validate`, never with `plan` or `apply`.

```mermaid
flowchart LR
    user([Client]) -->|HTTPS| app

    subgraph rg[Resource group]
        subgraph cae[Container Apps environment, consumption]
            app[Container App<br/>blogapi, max 1 replica]
        end
        id[User-assigned<br/>managed identity]
        acr[(Container Registry)]
        kv[(Key Vault<br/>secret jwt-key)]
        st[(Storage Account<br/>file share data)]
        log[(Log Analytics)]
    end

    app -. uses .- id
    id -->|AcrPull| acr
    id -->|Key Vault Secrets User| kv
    app -->|"SMB mount /data (blog.db)"| st
    cae -->|logs| log
```

| File | Contents |
| --- | --- |
| `providers.tf` | Terraform and provider versions (`azurerm` 4.x, `random`), local state |
| `variables.tf` | `project`, `environment`, `location` (default `denmarkeast`), `image_tag` (required), container size |
| `main.tf` | All resources, each with a short comment |
| `outputs.tf` | App URL, ACR, Key Vault and storage names |
| `terraform.tfvars.example` | Example values; copy to `terraform.tfvars` (git-ignored) |

### Design decisions

- **Azure Container Apps, consumption plan, `max_replicas = 1`.** SQLite allows only one writer, so the app never scales out. `min_replicas = 0` lets it scale to zero when idle. Revision mode is `Single`. During a revision update the old and new replicas can still run side by side for a short time.
- **SQLite on Azure Files**, mounted at `/data`, the same path as in Docker Compose. The mount uses `uid`/`gid` 1654, because the container runs as the non-root `app` user, and `nobrl`, because SQLite's byte-range locks don't work reliably over SMB. This is a compromise for a learning project. In production I would move to Azure SQL or PostgreSQL.
- **One user-assigned managed identity** with `AcrPull` on the registry and `Key Vault Secrets User` on the vault. A system-assigned identity exists only once the Container App is created. A user-assigned one gets its roles first, so the first revision can already pull the image and read the secret.
- **No passwords for ACR or Key Vault.** The registry admin user is disabled, and Key Vault uses Azure RBAC instead of access policies. The one exception is Azure Files: Container Apps can mount a file share only with the storage account key, so the environment stores that key.
- **The JWT key is generated by Terraform** (`random_password`) and saved to Key Vault as `jwt-key`. The app reads it as the `Jwt__Key` environment variable through a Key Vault secret reference. The key never appears in `tfvars`, but it is in the Terraform state. To write the secret, whoever runs Terraform gets the `Key Vault Secrets Officer` role.
- **Immutable image tags.** `image_tag` is required, has no default and rejects `latest`. Use a version (`1.0.0`) or a commit hash. If the tag never changes, Terraform sees no change, so no new revision is created, and there is no older tag to roll back to.
- **Local Terraform state.** This is fine for one person. The state contains secrets (the JWT key and the storage key), so `*.tfstate` is in `.gitignore`. A team would use an `azurerm` backend.
- **Region is a variable**, `denmarkeast` by default. I haven't been able to confirm that every service is available there. If one isn't, use `swedencentral` or `westeurope`.
- Globally unique names (ACR, Storage, Key Vault) get a random 6-character suffix. All resources are tagged with `project` and `environment`.

### How it would be deployed

Documentation only, never run:

```bash
cd infra
cp terraform.tfvars.example terraform.tfvars   # set image_tag
az login
terraform init
# 1. Create the registry first, so there is somewhere to push the image
terraform apply -target=azurerm_container_registry.main
# 2. Build the image in ACR with the same tag as image_tag
az acr build --registry "$(terraform output -raw acr_name)" --image blogapi:1.0.0 ../BlogApi
# 3. Create everything else
terraform apply
```

To release a new version, build an image with a new tag, change `image_tag` and run `terraform apply`. To roll back, set the previous tag.

### Validate locally

No Azure account is needed:

```bash
terraform -chdir=infra fmt -check
terraform -chdir=infra init
terraform -chdir=infra validate
```

## Tests

```bash
dotnet test
```

- Service unit tests use in-memory SQLite.
- Integration tests start the app with `WebApplicationFactory`. They cover the HTTP API and the MCP tools.
- No `Jwt:Key` setup is needed; the tests use their own key.
