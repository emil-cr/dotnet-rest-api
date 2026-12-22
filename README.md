# dotnet-rest-api

A .NET 10 REST API with Projects and Sprints, EF Core PostgreSQL persistence,
interactive Scalar documentation, and an Aspire AppHost that starts the API and
database together using Podman.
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
4. Applies EF Core migrations in Development.
5. Exposes the API on port 5000 and the Aspire dashboard on port 15888.

The first launch downloads Aspire packages and the PostgreSQL image and may take
longer. The AppHost explicitly selects Podman; no Docker CLI alias is needed.
In VS Code with C# Dev Kit, select `DotnetRestApi.AppHost` as the startup project
and run it instead of launching the API project directly.

### Open the API

- Interactive documentation: http://localhost:5000/swagger
- Projects: http://localhost:5000/api/v1/projects
- Sprints: http://localhost:5000/api/v1/sprints
- OpenAPI document: http://localhost:5000/openapi/v1.json
- Aspire dashboard: http://localhost:15888 (use the authenticated login link
	printed by the AppHost if prompted).

Stop the AppHost with `Ctrl+C` to stop the managed processes and database container.
Run the same AppHost command next time; the database volume retains data.
The HTTP-only dashboard is bound to localhost for local development; do not
expose it publicly. Stop any separately running API on port 5000 before launching.

## Endpoints

| Method | Path | Response |
| --- | --- | --- |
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
| GET | `/openapi/v1.json` | OpenAPI document |
| GET | `/scalar/v1` | Interactive API documentation |
| GET | `/swagger` | Redirect to the interactive documentation |

```sh
curl http://localhost:5000/openapi/v1.json
```

Projects and sprints are stored in PostgreSQL through the business and data projects.
Project names are unique case-insensitively and limited to 200 characters;
both the name and description are required. PostgreSQL enforces name uniqueness.
Both API versions
operate on the same projects and require authentication. V1 uses `displayName`,
while v2 uses `name` and returns a server-generated UTC `createdAt` timestamp.
The timestamp is immutable.
Sprints are available only in v1 and require authentication. POST and PUT accept
`name`, `startDate`, `endDate`, `state`, and `projectId`. Dates use `YYYY-MM-DD`;
the end date cannot precede the start date. State must be `New`, `Active`, or
`Closed`. Names are required, limited to 200 characters, and unique
case-insensitively within each project. Project deletion returns HTTP 409 while
the project has sprints.
Example requests are also available in [DotnetRestApi.rest](DotnetRestApi.rest),
included under Solution Items. With the VS Code REST Client extension installed,
select **Send Request** above a request to execute it. Set `baseUrl` to
`http://localhost:8080` when running the API in a container.

The OpenAPI JSON endpoint and interactive Scalar UI are available in all
environments, including Podman containers. Open http://localhost:5000/swagger to browse
the endpoints and send requests directly from the documentation page.
The underlying document remains compatible with Swagger and other OpenAPI tools.

## Logging

Logs are written to the API's console. When running through Aspire, select the
`api` resource in the dashboard and open its console logs. When running the API
directly, logs appear in that terminal; for a container, use `podman logs <name>`.

- HTTP requests: method, path, status code, and elapsed duration at Information level.
- Business services: result counts, resource IDs, and missing-resource outcomes at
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

The solution contains four application projects and a test project,
with each class, interface, or record in its own file.

`src/DotnetRestApi.AppHost` orchestrates local development in `org.company.apphost`:

- `Program.cs`: Podman PostgreSQL, readiness dependencies, and API configuration.
- `Properties/launchSettings.json`: local dashboard and Podman launch profile.

`src/DotnetRestApi` is the HTTP API and references the business-logic project:

- `Program.cs`: application startup in the `org.company.api` namespace.
- `Endpoints/`: per-resource endpoint mappings in `org.company.api.Endpoints`.
- `DotnetRestApi.http`: sample requests for all endpoints.

`src/DotnetRestApi.Business` contains business services and references the data project:

- `Models/`: business models in `org.company.business.Models`.
- `Services/`: service interfaces and implementations in `org.company.business.Services`.

`src/DotnetRestApi.Data` contains EF Core PostgreSQL persistence in `org.company.data`:

- `Entities/`: database entities, separate from business and API models.
- `CatalogDbContext.cs`: table mappings.
- `Repositories/`: resource-specific reads and writes; reads use no tracking.
- `Migrations/`: the initial migration and EF Core model snapshot.

Dependencies flow from API to Business to Data. Scoped business services use
resource-specific repositories to access PostgreSQL and map data into business models; the API
maps those models into HTTP responses. Cancellation tokens flow to EF Core queries.
`tests/DotnetRestApi.Tests` covers the project and sprint endpoints and services.

Run the tests with `dotnet test tests/DotnetRestApi.Tests/DotnetRestApi.Tests.csproj`.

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
the projects and sprints tables. Migrations are
applied explicitly in this manual workflow and in Production. The AppHost opts
into automatic application with `Database__ApplyMigrations=true`, and the API
honors that flag only in Development. Production ignores the flag. Use a reviewed
migration script or explicit EF deployment step for production databases.

**Migration reset:** This baseline replaces the previous migration history and
requires an empty database. Existing databases and the AppHost's persistent
PostgreSQL volume are not reset automatically; attempting to apply the baseline
to the old schema will fail. Back up any project and sprint data you need, then
replace the old database with an empty one before applying the baseline. Resetting
the database deletes all its data. A data-preserving upgrade requires a separately
planned migration and migration-history reconciliation.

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

The API is available at http://localhost:8080/api/v1/projects and the OpenAPI
document at http://localhost:8080/openapi/v1.json.
Interactive documentation is available at http://localhost:8080/swagger.

The container listens on HTTP port 8080. For a public deployment, terminate
HTTPS at your reverse proxy or hosting platform.