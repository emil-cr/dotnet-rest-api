# dotnet-rest-api

A .NET 10 REST API with Products, Categories, Projects, and Sprints, EF Core PostgreSQL persistence,
interactive Scalar documentation, and an Aspire AppHost that starts the API and
database together using Podman. Local cat breed calls use WireMock.Net by default.
The API also supports a non-root container image.

## Run Locally

Requires the .NET 10 SDK and Podman. Docker Desktop is not required.
On Windows, initialize a Podman machine once if you do not already have one:

```powershell
podman machine init
```

Start the machine if it is stopped, then verify the runtime:

```powershell
podman machine start
podman info
```

If the machine is already running, skip `podman machine start`.
On Linux, a separate Podman machine is normally unnecessary.

### Start Everything

From the repository root:

```powershell
dotnet run --project src/DotnetRestApi.AppHost
```

The AppHost automatically:

1. Starts PostgreSQL 17 in Podman with a persistent data volume.
2. Supplies the API's `ConnectionStrings__Postgres` value without a manual password.
3. Waits for PostgreSQL readiness before starting the API.
4. Applies EF Core migrations and seeds the example data in Development.
5. Exposes the API on port 5000 and the Aspire dashboard on port 15888.
6. Starts WireMock.Net on port 9091 and directs cat breed calls to local fixtures
	using a dummy API key, without calling The Cat API.

The first launch downloads Aspire packages and the PostgreSQL image and may take
longer. The AppHost explicitly selects Podman; no Docker CLI alias is needed.
In VS Code with C# Dev Kit, select `DotnetRestApi.AppHost` as the startup project
and run it instead of launching the API project directly.

### Open the API

- Interactive documentation: http://localhost:5000/swagger
- Products: http://localhost:5000/api/v1/products
- Products v1.1: http://localhost:5000/api/v1.1/products
- Products v2.0: http://localhost:5000/api/v2.0/products
- Categories: http://localhost:5000/api/v1/categories
- Projects: http://localhost:5000/api/v1/projects
- Sprints: http://localhost:5000/api/v1/sprints
- Cat breed fixtures: http://localhost:5000/api/v1/cat-breeds
- WireMock mappings: http://localhost:9091/__admin/mappings
- OpenAPI document: http://localhost:5000/openapi/v1.json
- Aspire dashboard: http://localhost:15888 (use the authenticated login link
	printed by the AppHost if prompted).

Stop the AppHost with `Ctrl+C` to stop the managed processes and database container.
Run the same AppHost command next time; the database volume retains data.
The HTTP-only dashboard is bound to localhost for local development; do not
expose it publicly. Stop any separately running API on port 5000 before launching.
WireMock's admin endpoint is also local development tooling; do not expose it publicly.

## Endpoints

| Method | Path | Response |
| --- | --- | --- |
| GET | `/api/v1/products` | All products |
| GET | `/api/v1/products/1` | Product with ID 1, or HTTP 404 if not found |
| POST | `/api/v1/products` | Creates a product (`name`, `price`); HTTP 201 with `Location`, 400 if invalid, or 409 for a duplicate name |
| PUT | `/api/v1/products/1` | Replaces product 1; HTTP 200, 400 if invalid, 404 if not found, or 409 for a duplicate name |
| DELETE | `/api/v1/products/1` | Deletes product 1; HTTP 204, or 404 if not found |
| GET | `/api/v1.1/products` | All products, API version 1.1 |
| GET | `/api/v1.1/products/1` | Product with ID 1, API version 1.1 |
| GET | `/api/v2.0/products` | All products, API version 2.0 |
| GET | `/api/v2.0/products/1` | Product with ID 1, API version 2.0 |
| GET | `/api/v1/categories` | All categories |
| GET | `/api/v1/categories/1` | Category with ID 1, or HTTP 404 if not found |
| POST | `/api/v1/categories` | Creates a category (`name`); HTTP 201 with `Location`, or 400 if invalid |
| PUT | `/api/v1/categories/1` | Replaces category 1; HTTP 200, 400 if invalid, or 404 if not found |
| DELETE | `/api/v1/categories/1` | Deletes category 1; HTTP 204, or 404 if not found |
| GET | `/api/v2/categories` | All categories, API version 2 (`displayName`) |
| GET | `/api/v2/categories/1` | Category with ID 1, API version 2 |
| POST | `/api/v2/categories` | Creates a category (`displayName`), API version 2 |
| PUT | `/api/v2/categories/1` | Replaces category 1, API version 2 |
| DELETE | `/api/v2/categories/1` | Deletes category 1, API version 2 |
| GET | `/api/v1/projects`, `/api/v2/projects` | All projects |
| GET | `/api/v1/projects/1`, `/api/v2/projects/1` | Project with ID 1, or HTTP 404 if not found |
| POST | `/api/v1/projects`, `/api/v2/projects` | Creates a project (`displayName` in v1, `name` in v2, and `description`); HTTP 201 with `Location`, 400 if invalid, or 409 for a duplicate name |
| PUT | `/api/v1/projects/1`, `/api/v2/projects/1` | Replaces project 1; HTTP 200, 400 if invalid, 404 if not found, or 409 for a duplicate name |
| DELETE | `/api/v1/projects/1`, `/api/v2/projects/1` | Deletes project 1; HTTP 204, 404 if not found, or 409 if it has sprints |
| GET | `/api/v1/sprints` | All sprints |
| GET | `/api/v1/sprints/1` | Sprint with ID 1, or HTTP 404 if not found |
| POST | `/api/v1/sprints` | Creates a sprint; HTTP 201 with `Location`, 400 if invalid, 404 if the project does not exist, or 409 for a duplicate name |
| PUT | `/api/v1/sprints/1` | Replaces sprint 1; HTTP 200, 400 if invalid, 404 if the sprint or project does not exist, or 409 for a duplicate name |
| DELETE | `/api/v1/sprints/1` | Deletes sprint 1; HTTP 204, or 404 if not found |
| GET | `/api/v1/cat-breeds` | WireMock breed fixtures locally, or real cat breeds when configured |
| GET | `/openapi/v1.json` | OpenAPI document |
| GET | `/scalar/v1` | Interactive API documentation |
| GET | `/swagger` | Redirect to the interactive documentation |

```sh
curl http://localhost:5000/api/v1/products
curl http://localhost:5000/api/v1/products/1
curl http://localhost:5000/api/v1.1/products
curl http://localhost:5000/api/v1.1/products/1
curl http://localhost:5000/api/v2.0/products
curl http://localhost:5000/api/v2.0/products/1
curl http://localhost:5000/api/v1/categories
curl http://localhost:5000/api/v1/cat-breeds
curl http://localhost:5000/openapi/v1.json
```

Products, categories, projects, and sprints are stored in PostgreSQL through the business and data
projects. The initial migration seeds the example products and categories.
Product names are unique case-insensitively (for example, `Notebook` and
`NOTEBOOK` conflict). PostgreSQL enforces this for both creation and updates,
including concurrent requests; duplicate names return HTTP 409 Problem Details.
Updating a product without changing its name is allowed.
Project names are also unique case-insensitively and limited to 200 characters;
both the name and description are required. The `AddProjects` migration creates
the projects table and enforces name uniqueness in PostgreSQL. Both API versions
operate on the same projects and require authentication. V1 uses `displayName`,
while v2 uses `name` and returns a server-generated UTC `createdAt` timestamp.
The timestamp is immutable; projects that existed before the
`AddProjectCreatedAt` migration receive the migration time instead.
Sprints are available only in v1 and require authentication. POST and PUT accept
`name`, `startDate`, `endDate`, `state`, and `projectId`. Dates use `YYYY-MM-DD`;
the end date cannot precede the start date. State must be `New`, `Active`, or
`Closed`. Names are required, limited to 200 characters, and unique
case-insensitively within each project. Project deletion returns HTTP 409 while
the project has sprints. Apply the `AddSprints` migration before using sprints.
Products include `createdBy` and `changedBy` in responses. On POST, both are
set from the authenticated token's email claim; on PUT, only `changedBy` is
updated and `createdBy` is preserved. These values cannot be supplied through
the request body. Product POST/PUT return HTTP 403 if an authenticated token
has no non-empty email claim (and HTTP 401 if not authenticated).
The `ProductAuditEmails` migration adds the PostgreSQL columns `created_by`
and `changed_by`. Legacy products retain null audit values until updated;
updating them sets `changedBy` but leaves their unknown `createdBy` null.
The `UniqueProductNames` migration must be applied before using this rule.
If existing rows have duplicate names ignoring case, resolve those duplicates
before applying the migration; no existing products are automatically deleted or renamed.
Example requests are also available in [DotnetRestApi.rest](DotnetRestApi.rest),
included under Solution Items. With the VS Code REST Client extension installed,
select **Send Request** above a request to execute it. Set `baseUrl` to
`http://localhost:8080` when running the API in a container.

The OpenAPI JSON endpoint and interactive Scalar UI are available in all
environments, including Podman containers. Open http://localhost:5000/swagger to browse
the endpoints and send requests directly from the documentation page.
The underlying document remains compatible with Swagger and other OpenAPI tools.

## Local WireMock

In Development, the AppHost uses WireMock.Net by default. The normal command is
unchanged and no real Cat API key is required:

```powershell
dotnet run --project src/DotnetRestApi.AppHost
```

`GET /api/v1/cat-breeds` still goes through the business service and external HTTP
client. Aspire injects `http://localhost:9091/v1/` and the dummy key
`wiremock-dev-key`, overriding any real key in API configuration. The mock has no
proxy or recording configuration and cannot fall back to the live provider.

Mappings are checked in under `src/DotnetRestApi.AppHost/WireMock`. The default
fixture contains Abyssinian, Bengal, and Siamese. WireMock's request journal at
http://localhost:9091/__admin/requests shows the local outbound requests.
Restart the AppHost after editing a fixture file.

To choose an error fixture, stop the AppHost, set a scenario, then restart:

```powershell
$env:TheCatApi__MockScenario = 'server-error'
dotnet run --project src/DotnetRestApi.AppHost
```

| Scenario | WireMock response | API result |
| --- | --- | --- |
| `success` (default) | Three breeds, HTTP 200 | HTTP 200 |
| `unauthorized` | HTTP 401 | HTTP 502 Problem Details |
| `server-error` | HTTP 500 | HTTP 502 Problem Details |
| `timeout` | Response delayed 35 seconds | HTTP 504 after the 30-second client timeout |

Set `TheCatApi__MockScenario` back to `success` for normal fixture responses.
The mock is started only by the development AppHost, not when running the API
project directly or deploying the API container. Production always requires
HTTPS. Development HTTP is allowed only for loopback URLs with the dummy key;
real keys cannot be sent to an HTTP mock URL.

## The Cat API

The external client project calls `https://api.thecatapi.com/v1/breeds` and sends
the API key in the `x-api-key` header. It reads pages of breeds, removes duplicate
IDs, and preserves additional upstream breed fields. The key is never accepted
from an incoming request or added to the outbound URL.

The versioned base URL is configured in `src/DotnetRestApi/appsettings.json` as
`TheCatApi:BaseUrl`, defaulting to `https://api.thecatapi.com/v1/`. The client appends
`breeds` and pagination parameters. To override it, set `TheCatApi__BaseUrl` before
starting the API or the AppHost in real-API mode. Only trusted absolute HTTPS URLs
without credentials, query parameters, or fragments are accepted outside the
development loopback mock exception. Keep real keys out of tracked settings;
use user secrets or environment configuration instead.

`GET /api/v1/cat-breeds` calls `ICatBreedService` in the business project, which calls
`ITheCatApiClient` in the external project. External responses are mapped into
business models and then API response models; the HTTP response fields remain
unchanged.

To opt out of WireMock locally, stop the AppHost, disable the mock, and configure
your real key in AppHost user secrets:

```powershell
dotnet user-secrets set "TheCatApi:ApiKey" "YOUR_API_KEY" --project src/DotnetRestApi.AppHost
$env:TheCatApi__UseWireMock = 'false'
dotnet run --project src/DotnetRestApi.AppHost
```

Replace `YOUR_API_KEY` locally with your key from The Cat API. Aspire forwards it
to the API as a secret parameter. Alternatively, set `TheCatApi__ApiKey` in the
environment before starting the AppHost or API. In production, supply it through
your hosting platform's secret manager. Do not put a real key in source control
or request example files.

To return to mocked calls, set `TheCatApi__UseWireMock` to `true` and restart.
Production never creates the WireMock resource, even when this setting is true.

Call http://localhost:5000/api/v1/cat-breeds or use the REST examples. The outbound
HTTP timeout is 30 seconds per page, and caller cancellation is forwarded.
Without a configured key this endpoint returns HTTP 503, while existing endpoints
still work. Upstream HTTP/network or invalid JSON responses return HTTP 502;
upstream timeouts return HTTP 504. Errors use Problem Details without upstream
response bodies or credentials. API-key headers are redacted from HTTP-client logs.

Run the client, business-service, and endpoint tests without a real key or network access:

```powershell
dotnet test tests/DotnetRestApi.External.Tests/DotnetRestApi.External.Tests.csproj
```

## Logging

Logs are written to the API's console. When running through Aspire, select the
`api` resource in the dashboard and open its console logs. When running the API
directly, logs appear in that terminal; for a container, use `podman logs <name>`.

- HTTP requests: method, path, status code, and elapsed duration at Information level.
- Business services: result counts, product IDs, and missing-product outcomes at
	Information level; operation starts at Debug level.
- Data reader: query starts, result counts, and lookup outcomes at Debug level.
- Request scopes: request identifiers correlate endpoint and service messages.

Log levels are configured in `src/DotnetRestApi/appsettings.json` under
`Logging:LogLevel`. Business logs default to Information and data-reader logs to
Debug. Set a category to Warning to reduce output, or Debug for more detail.
EF Core SQL command logs are suppressed below Warning. Sensitive-data logging
is not enabled, and request query strings, headers, bodies, response payloads,
and connection strings are not included in the added logs.

## Project Structure

The solution contains five application projects and an external-client test project,
with each class, interface, or record in its own file.

`src/DotnetRestApi.AppHost` orchestrates local development in `org.company.apphost`:

- `Program.cs`: Podman PostgreSQL, readiness dependencies, and API configuration.
- `Properties/launchSettings.json`: local dashboard and Podman launch profile.
- `WireMock/`: local success and error scenario mappings for cat breed calls.

`src/DotnetRestApi` is the HTTP API and references the business-logic project:

- `Program.cs`: application startup in the `org.company.api` namespace.
- `Models/`: resource records in `org.company.api.Models`.
- `Endpoints/`: per-resource endpoint mappings in `org.company.api.Endpoints`.
- `DotnetRestApi.http`: sample requests for all endpoints.

`src/DotnetRestApi.Business` contains business services and references the data and external projects:

- `Models/`: business models in `org.company.business.Models`.
- `Services/`: service interfaces and implementations in `org.company.business.Services`.

`src/DotnetRestApi.Data` contains EF Core PostgreSQL persistence in `org.company.data`:

- `Entities/`: database entities, separate from business and API models.
- `CatalogDbContext.cs`: table mappings and seed data.
- `Repositories/`: resource-specific reads and writes; reads use no tracking.
- `Migrations/`: the initial migration and EF Core model snapshot.

Dependencies flow from API to Business to Data. Scoped business services use
resource-specific repositories to access PostgreSQL and map data into business models; the API
maps those models into HTTP responses. Cancellation tokens flow to EF Core queries.
Cat breed requests instead flow from API to Business to External, with cancellation
forwarded to the outbound HTTP request.

`src/DotnetRestApi.External` contains external HTTP clients in `org.company.external`:

- `ExternalRegistration.cs`: typed HttpClient registration and API-key configuration.
- `TheCatApi/`: the breeds client, interface, options, and response model.

The business project references this project; API endpoints use business service
interfaces rather than external clients. Cat breed calls do not depend on PostgreSQL.
`tests/DotnetRestApi.External.Tests` covers authentication headers, pagination,
business model mapping, endpoint responses, upstream failures, missing keys, and
cancellation.

## PostgreSQL Setup

This section is an alternative to Aspire, for running the API directly against
a database you manage. It is not needed for the one-command AppHost workflow.

To start a standalone PostgreSQL container with Podman:

```powershell
podman run -d --name api-postgres -e POSTGRES_DB=dotnet_rest_api -e POSTGRES_USER=postgres -e POSTGRES_PASSWORD=local_dev_password -p 127.0.0.1:5432:5432 -v api-postgres-data:/var/lib/postgresql/data docker.io/library/postgres:17
podman exec api-postgres pg_isready -U postgres -d dotnet_rest_api
```

Wait for `accepting connections` before proceeding. The example password is for
local development only. For subsequent runs, use `podman start api-postgres`;
stop the database with `podman stop api-postgres`. The named volume retains data.
Changing the container's password environment variable does not change the
password in an existing database volume.

The default connection targets PostgreSQL on `localhost:5432`, database
`dotnet_rest_api`, user `postgres`. Application settings contain no password;
supply credentials through `ConnectionStrings__Postgres`. For an existing
PostgreSQL installation, use your own credentials. For the container above,
run these commands in the same PowerShell terminal:

```powershell
$env:ConnectionStrings__Postgres = 'Host=localhost;Port=5432;Database=dotnet_rest_api;Username=postgres;Password=local_dev_password'
dotnet tool restore
dotnet ef database update --project src/DotnetRestApi.Data
dotnet run --project src/DotnetRestApi --urls http://localhost:5000
```

The PostgreSQL role must be able to create the database, or the database must
already exist with schema creation permissions. The initial migration creates
`Products` and `Categories` and inserts the documented examples. Migrations are
applied explicitly in this manual workflow and in Production. The AppHost opts
into automatic application with `Database__ApplyMigrations=true`, and the API
honors that flag only in Development. Production ignores the flag. Use a reviewed
migration script or explicit EF deployment step for production databases.

To create a migration after changing the EF model:

```sh
dotnet ef migrations add MigrationName --project src/DotnetRestApi.Data
```

To generate a reviewable deployment script without connecting to a database:

```sh
dotnet ef migrations script --idempotent --project src/DotnetRestApi.Data --output migration.sql
```

## Run the API in Podman

The AppHost runs the API as a local .NET process. To containerize the API too,
first initialize the standalone `api-postgres` container and apply migrations
using the manual setup above. Create a shared network and attach that database
container once:

```powershell
podman network create --ignore dotnet-rest-api
podman network connect dotnet-rest-api api-postgres
```

Build and run the API image on that network:

```powershell
$env:ConnectionStrings__Postgres = 'Host=api-postgres;Port=5432;Database=dotnet_rest_api;Username=postgres;Password=local_dev_password'
podman build -f Dockerfile -t dotnet-rest-api .
podman run --rm -p 8080:8080 --network dotnet-rest-api --env ConnectionStrings__Postgres --name dotnet-rest-api dotnet-rest-api
```

The existing Dockerfile is compatible with Podman. Inside the network, the API
uses the database container name, not `localhost`. Host-side EF commands still
use `Host=localhost`. Use credentials that match your database.

To enable cat breed calls in the API container, set `TheCatApi__ApiKey` in the
host environment and add `--env TheCatApi__ApiKey` to the `podman run` command.

The API is available at http://localhost:8080/api/v1/products and the OpenAPI
document at http://localhost:8080/openapi/v1.json.
Interactive documentation is available at http://localhost:8080/swagger.

The container listens on HTTP port 8080. For a public deployment, terminate
HTTPS at your reverse proxy or hosting platform.