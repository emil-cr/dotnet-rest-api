# dotnet-rest-api

A .NET 10 minimal REST API with Products and Categories resources, built-in OpenAPI generation,
an interactive Scalar documentation UI,
and a multi-stage Docker image that runs as a non-root user.

## Run Locally

Requires the .NET 10 SDK and Docker Desktop running with Linux containers.
Run the following commands in PowerShell from the repository root. If you already
have PostgreSQL running, skip the container creation and use your own connection
string in step 2.

### 1. Start PostgreSQL

Create the database container on the first run:

```powershell
docker run -d --name api-postgres -e POSTGRES_DB=dotnet_rest_api -e POSTGRES_USER=postgres -e POSTGRES_PASSWORD=local_dev_password -p 127.0.0.1:5432:5432 -v api-postgres-data:/var/lib/postgresql/data postgres:17
```

The example password is for local development only. The database port is bound
to the local machine, and the named volume keeps data across container restarts.
If the container already exists, use `docker start api-postgres` instead of
running `docker run` again.

Check that PostgreSQL is ready:

```powershell
docker exec api-postgres pg_isready -U postgres -d dotnet_rest_api
```

Proceed when the output reports `accepting connections`. If it is not ready,
run the check again. Use `docker logs api-postgres` to investigate startup errors.

### 2. Apply Migrations and Start the API

Set the connection string in the same terminal that runs the migration and API:

```powershell
$env:ConnectionStrings__Postgres = 'Host=localhost;Port=5432;Database=dotnet_rest_api;Username=postgres;Password=local_dev_password'
dotnet tool restore
dotnet ef database update --project src/DotnetRestApi.Data
dotnet run --project src/DotnetRestApi --urls http://localhost:5000
```

The migration creates the tables and seeds the example products and categories.
Only continue to the next command if the previous command succeeds. Apply
migrations before calling the resource endpoints; the API does not apply them
automatically at startup.

### 3. Open the API

- Interactive documentation: http://localhost:5000/swagger
- Products: http://localhost:5000/api/products
- Categories: http://localhost:5000/api/categories
- OpenAPI document: http://localhost:5000/openapi/v1.json

### Subsequent Runs

Start the existing database container:

```powershell
docker start api-postgres
```

Then repeat step 2, including setting the connection string in any new terminal.
`database update` only applies migrations that have not already been applied.
Stop the API with `Ctrl+C`, then stop PostgreSQL with:

```powershell
docker stop api-postgres
```

The named volume retains your data. Changing `POSTGRES_PASSWORD` on a later
container start does not change the password stored in an existing database.

## Endpoints

| Method | Path | Response |
| --- | --- | --- |
| GET | `/api/products` | All products |
| GET | `/api/products/1` | Product with ID 1, or HTTP 404 if not found |
| GET | `/api/categories` | All categories |
| GET | `/openapi/v1.json` | OpenAPI document |
| GET | `/scalar/v1` | Interactive API documentation |
| GET | `/swagger` | Redirect to the interactive documentation |

```sh
curl http://localhost:5000/api/products
curl http://localhost:5000/api/products/1
curl http://localhost:5000/api/categories
curl http://localhost:5000/openapi/v1.json
```

Products and categories are read from PostgreSQL through the business and data
projects. The initial migration seeds the example products and categories.
Example requests are also available in [DotnetRestApi.rest](DotnetRestApi.rest),
included under Solution Items. With the VS Code REST Client extension installed,
select **Send Request** above a request to execute it. Set `baseUrl` to
`http://localhost:8080` when running with Docker.

The OpenAPI JSON endpoint and interactive Scalar UI are available in all
environments, including Docker. Open http://localhost:5000/swagger to browse
the endpoints and send requests directly from the documentation page.
The underlying document remains compatible with Swagger and other OpenAPI tools.

## Project Structure

The solution contains three projects, with each class, interface, or record in its own file.

`src/DotnetRestApi` is the HTTP API and references the business-logic project:

- `Program.cs`: application startup in the `org.company.api` namespace.
- `Models/`: resource records in `org.company.api.Models`.
- `Endpoints/`: per-resource endpoint mappings in `org.company.api.Endpoints`.
- `DotnetRestApi.http`: sample requests for all endpoints.

`src/DotnetRestApi.Business` contains business services and references the data project:

- `Models/`: business models in `org.company.business.Models`.
- `Services/`: service interfaces and implementations in `org.company.business.Services`.

`src/DotnetRestApi.Data` contains EF Core PostgreSQL persistence in `org.company.data`:

- `Entities/`: database entities, separate from business and API models.
- `CatalogDbContext.cs`: table mappings and seed data.
- `Readers/`: asynchronous, no-tracking database reads.
- `Migrations/`: the initial migration and EF Core model snapshot.

Dependencies flow from API to Business to Data. Scoped business services use
`ICatalogReader` to read PostgreSQL data and map it into business models; the API
maps those models into HTTP responses. Cancellation tokens flow to EF Core queries.

## PostgreSQL Setup

The default connection targets PostgreSQL on `localhost:5432`, database
`dotnet_rest_api`, user `postgres`. Application settings contain no password;
supply credentials through `ConnectionStrings__Postgres`. For an existing
PostgreSQL installation, replace the local development connection string with
your own, for example:

```powershell
$env:ConnectionStrings__Postgres = 'Host=localhost;Port=5432;Database=dotnet_rest_api;Username=postgres;Password=YOUR_LOCAL_PASSWORD'
```

The PostgreSQL role must be able to create the database, or the database must
already exist with schema creation permissions. The initial migration creates
`Products` and `Categories` and inserts the documented examples. Migrations are
applied explicitly, not automatically when the API starts. Apply them before
calling resource endpoints.

To create a migration after changing the EF model:

```sh
dotnet ef migrations add MigrationName --project src/DotnetRestApi.Data
```

To generate a reviewable deployment script without connecting to a database:

```sh
dotnet ef migrations script --idempotent --project src/DotnetRestApi.Data --output migration.sql
```

## Run With Docker

To containerize the API as well as PostgreSQL, first complete the database
startup and migration steps above. On Docker Desktop, change the connection
string so the API container connects to PostgreSQL through the host:

```powershell
$env:ConnectionStrings__Postgres = 'Host=host.docker.internal;Port=5432;Database=dotnet_rest_api;Username=postgres;Password=local_dev_password'
docker build -t dotnet-rest-api .
docker run --rm -p 8080:8080 --env ConnectionStrings__Postgres --name dotnet-rest-api dotnet-rest-api
```

For other deployments, set `Host` to a database address reachable from the API
container, or the database service name on a shared Docker network. Do not use
`localhost` for a separate database container. Run host-side EF migration commands
with the host-reachable connection string (`Host=localhost` in the local setup),
not the Docker-only hostname. Change the password to match your database.

The API is available at http://localhost:8080/api/products and the OpenAPI
document at http://localhost:8080/openapi/v1.json.
Interactive documentation is available at http://localhost:8080/swagger.

The container listens on HTTP port 8080. For a public deployment, terminate
HTTPS at your reverse proxy or hosting platform.