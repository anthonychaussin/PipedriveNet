# PipedriveNet

Typed .NET client for the [Pipedrive REST API](https://developers.pipedrive.com/docs/api/v1) (v1 and v2), generated from the official OpenAPI specs with [Microsoft Kiota](https://learn.microsoft.com/openapi/kiota/). Supports personal **API tokens** and **OAuth 2.0** (Marketplace apps).

## Install

```bash
dotnet add package PipedriveNet
```

Or reference the project in this solution.

Target framework: **.NET 10**.

## Quick start — API token

```csharp
using PipedriveNet;

using var client = PipedriveClient.CreateWithApiToken(
    apiToken: "YOUR_API_TOKEN",
    companyDomain: "your-company"); // optional subdomain or https://your-company.pipedrive.com

// v1 fluent API (generated)
var deals = await client.V1.Deals.GetAsync();

// v2 fluent API (generated)
var dealsV2 = await client.V2.Deals.GetAsync();
```

The API token is sent as the `x-api-token` header (OpenAPI `api_key` scheme).

## OAuth 2.0

```csharp
using PipedriveNet;
using PipedriveNet.Auth;

var store = new InMemoryPipedriveTokenStore(); // replace with your DB-backed IPipedriveTokenStore

using var client = PipedriveClient.CreateWithOAuth(
    clientId: "YOUR_CLIENT_ID",
    clientSecret: "YOUR_CLIENT_SECRET",
    tokenStore: store,
    redirectUri: "https://your-app/oauth/callback");

// 1) Redirect the user
var authorizeUrl = client.OAuth!.BuildAuthorizeUrl(state: "opaque-csrf-value");

// 2) On callback, exchange the code
var tokens = await client.OAuth.ExchangeAuthorizationCodeAsync(code);
await store.SaveAsync(tokens);

// 3) Call the API — access tokens are refreshed transparently when expired
var me = await client.V1.Users.Me.GetAsync();
```

Persist `access_token`, `refresh_token`, `expires_at`, and `api_domain` via `IPipedriveTokenStore`. Prefer setting `CompanyDomain` / `api_domain` so requests hit the correct company host.

## Dependency injection

```csharp
services.AddPipedrive(options =>
{
    options.ApiToken = "...";
    // or:
    // options.ClientId = "...";
    // options.ClientSecret = "...";
    // options.RedirectUri = "https://...";
    options.CompanyDomain = "your-company";
});

// Optionally replace the default in-memory token store for OAuth:
services.AddSingleton<IPipedriveTokenStore, YourTokenStore>();
```

Resolve `PipedriveClient` from DI. HTTP is wired through `IHttpClientFactory` (`PipedriveNet` client name).

## Publishing

CI builds and packs on every push/PR (`.github/workflows/ci.yml`).

NuGet publish mirrors JamfDotNet: on GitHub Release or manual `workflow_dispatch`, with Trusted Publishing OIDC (`.github/workflows/publish-nuget.yml`). Configure the `nuget` environment and NuGet.org trusted publishing for user `AnthonyChaussin`.

## Regenerating API clients

Specs are vendored under `PipedriveNet/openapi/`. To refresh from Pipedrive and regenerate:

```powershell
./scripts/Generate-Clients.ps1
```

Requires the local Kiota tool (`dotnet tool restore`, then `dotnet kiota` / `kiota`).

Generated sources live in:

- `PipedriveNet/Generated/V1`
- `PipedriveNet/Generated/V2`

## Layout

| Area | Role |
|------|------|
| `Generated/` | Kiota clients for all OpenAPI paths |
| `Auth/` | API token provider, OAuth service, refresh, token store |
| `Configuration/` | Options and base URL helpers |
| `DependencyInjection/` | `AddPipedrive` |
| `PipedriveClient` | Facade exposing `.V1` / `.V2` |

## License

MIT
