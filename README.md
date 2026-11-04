# dotnet-rest-api

A .NET 10 minimal REST API with Products and Categories resources, built-in OpenAPI generation,
an interactive Scalar documentation UI,
and a multi-stage Docker image that runs as a non-root user.

## Run Locally

Requires the .NET 10 SDK. Run from the repository root:

```sh
dotnet build DotnetRestApi.slnx
dotnet run --project src/DotnetRestApi --urls http://localhost:5000
```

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

Products and categories are static sample data held in memory by the business-logic
services; no database is required.
Example requests are also available in [DotnetRestApi.rest](DotnetRestApi.rest),
included under Solution Items. With the VS Code REST Client extension installed,
select **Send Request** above a request to execute it. Set `baseUrl` to
`http://localhost:8080` when running with Docker.

The OpenAPI JSON endpoint and interactive Scalar UI are available in all
environments, including Docker. Open http://localhost:5000/swagger to browse
the endpoints and send requests directly from the documentation page.
The underlying document remains compatible with Swagger and other OpenAPI tools.

## Project Structure

The solution contains two projects, with each class, interface, or record in its own file.

`src/DotnetRestApi` is the HTTP API and references the business-logic project:

- `Program.cs`: application startup in the `org.company.api` namespace.
- `Models/`: resource records in `org.company.api.Models`.
- `Endpoints/`: per-resource endpoint mappings in `org.company.api.Endpoints`.
- `DotnetRestApi.http`: sample requests for all endpoints.

`src/DotnetRestApi.Business` is a framework-independent class library:

- `Models/`: business models in `org.company.business.Models`.
- `Services/`: service interfaces and implementations in `org.company.business.Services`.

The API resolves `IProductService` and `ICategoryService` through dependency injection,
gets data from these services, and maps business models to API response models.
The business-logic project has no dependency on the API or ASP.NET Core.

## Run With Docker

Requires Docker with Linux containers. Run from the repository root:

```sh
docker build -t dotnet-rest-api .
docker run --rm -p 8080:8080 --name dotnet-rest-api dotnet-rest-api
```

The API is available at http://localhost:8080/api/products and the OpenAPI
document at http://localhost:8080/openapi/v1.json.
Interactive documentation is available at http://localhost:8080/swagger.

The container listens on HTTP port 8080. For a public deployment, terminate
HTTPS at your reverse proxy or hosting platform.