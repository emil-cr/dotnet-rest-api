# dotnet-rest-api

A .NET 11.0.1 REST API with Projects, Sprints and Stories, EF Core PostgreSQL persistence,
OpenTelemetry metrics, interactive Scalar documentation, and an Aspire AppHost that starts the API and
database together using Podman.
The API also supports a non-root container image.

## Run Locally

**Fresh database required:** The migration history has been rebuilt as
per-table creation and seed migrations. Use an empty database;
existing databases and volumes are not reset automatically. Compose and the
AppHost apply migrations automatically in Development.

### Podman Compose

For local development with Podman Compose, set a PostgreSQL password containing
only letters and numbers, then build and start the API, database, pgweb,
development Keycloak realm, Kafka, Kafka UI, and Prometheus:

```powershell
$env:POSTGRES_PASSWORD = Read-Host "Local PostgreSQL password"
podman build -t dotnet-rest-api-api .
podman compose -p dotnet-rest-api up -d --no-build
```

The Dockerfile uses SDK 11.0.101 and ASP.NET Core runtime 11.0.1 images, matching the
application's `net11.0` target. `global.json` selects SDK 11.0.101 (or a newer patch
in the same feature band). After changing the Dockerfile, rebuild and recreate
the API with `podman compose -p dotnet-rest-api up -d --build api`,
using the same `POSTGRES_PASSWORD`. Compose starts required dependencies as needed.

Compose runs a one-shot `kafka-init` service after Kafka is healthy. It creates
`sprint-state-changed` if absent; the API waits for successful
completion before starting. Existing topics and messages are preserved.
Do not use `--no-deps` for a fresh startup, because it bypasses topic initialization.

The API is available at http://localhost:8080/swagger, Prometheus at
http://localhost:9090, Keycloak at http://localhost:8081/admin/, and pgweb at
http://localhost:8082/. Pgweb connects to the Compose database automatically
using `POSTGRES_PASSWORD`. Its UI has no login and can modify database contents;
its port is bound to localhost for local development. The database password is
available to users who can inspect the pgweb container.
If an older Adminer container is still running on port 8082, stop it before
starting pgweb. The pgweb port can be changed with `PGWEB_PORT`.
The local admin credentials default to `admin` /
`admin` and can be set using `KEYCLOAK_ADMIN_USERNAME` and
`KEYCLOAK_ADMIN_PASSWORD` before first startup. Set `API_PORT`,
`KEYCLOAK_PORT`, `PGWEB_PORT`, `KAFKA_PORT`, `KAFKA_UI_PORT`, or `PROMETHEUS_PORT` before starting if those
ports are occupied.
Kafka UI is available at http://localhost:8083/ and connects automatically to the
`local` Kafka cluster using `kafka:19092` on the Compose network. It starts after
Kafka is healthy. The UI has no login and can manage topics and messages; its
port is bound to localhost for local development. To start only Kafka and its UI,
run `docker compose -p dotnet-rest-api up -d kafka-ui` with `POSTGRES_PASSWORD`
set (or use `podman compose`).
PostgreSQL is accessible to the API on the Compose network;
its data persists in the `postgres-data` volume. Use the same password on later
starts: changing the environment variable does not update an existing database.
The API applies EF migrations on startup after PostgreSQL and Keycloak are ready.

The imported `projects-api` realm and its credentials are for local use only.
In each project, sprint, or story REST request file, send the token request first and enter the
`projects-api` client secret when prompted; the secret is not stored in the
request file. The client secret is available in the Keycloak admin console
under Clients > projects-api > Credentials.
Keycloak data is not persisted when the container is removed; recreating it
reimports the realm and removes changes made through the admin console. Compose
binds published ports to localhost and is not a production configuration.

Run `podman compose -p dotnet-rest-api down` to stop the services without deleting
the PostgreSQL, Prometheus, or SonarQube data volumes.

### Local SonarQube analysis

SonarQube Community Build is optional and uses its embedded H2 database and
named volumes. H2 is intended for local testing, not production, and does not
support database upgrades. Switching from the previous PostgreSQL configuration
starts a separate, empty SonarQube database; existing data is not migrated or
deleted. It is not started with the default Compose services. SonarQube
requires at least 4 GB of memory for the server; allow additional memory for
other containers. On Linux, including the VM used by Podman or
Docker, check SonarQube's [host prerequisites](https://docs.sonarsource.com/sonarqube-community-build/server-installation/server-host-requirements)
and [Elasticsearch settings](https://docs.sonarsource.com/sonarqube-community-build/server-installation/pre-installation/linux).

From the repository root, start only SonarQube:

```powershell
$env:POSTGRES_PASSWORD = Read-Host "Local API PostgreSQL password"
podman compose -p dotnet-rest-api --profile sonarqube up -d sonarqube
```

Docker users can replace `podman compose` with `docker compose`. Compose also
requires `POSTGRES_PASSWORD` to resolve the existing API services, even when
starting only SonarQube. Set `SONAR_PORT` before starting if port 9000 is
occupied.

Wait for `http://localhost:9000/api/system/status` to report `UP`, then open
http://localhost:9000. Sign in with the initial `admin` / `admin` credentials
and change the password when prompted. Create a local project with key
`dotnet-rest-api` and generate a project analysis token. The server is bound to
localhost and is intended for local development only.

Install the [.NET scanner](https://docs.sonarsource.com/sonarqube-server/analyzing-source-code/scanners/dotnet/installing)
once (skip installation if it is already installed):

```powershell
dotnet tool install --global dotnet-sonarscanner --version 12.1.0
```

With the .NET 11 SDK (11.0.101) installed, scan from the repository root. Replace port
9000 in `sonar.host.url` if `SONAR_PORT` was changed:

<!-- sqa_1871d02b052089d134193e56d037001210a1effd -->
```powershell
$token = (New-Object System.Net.NetworkCredential('', (Read-Host "SonarQube token" -AsSecureString))).Password
try {
    dotnet sonarscanner begin /k:dotnet-rest-api "/d:sonar.host.url=http://localhost:9000" "/d:sonar.token=$token"
    if ($LASTEXITCODE -ne 0) { throw "SonarQube begin failed" }
    dotnet build DotnetRestApi.slnx --configuration Release --no-incremental --disable-build-servers
    if ($LASTEXITCODE -ne 0) { throw "SonarQube build failed" }
    dotnet sonarscanner end "/d:sonar.token=$token"
    if ($LASTEXITCODE -ne 0) { throw "SonarQube end failed" }
}
finally {
    Remove-Variable token -ErrorAction SilentlyContinue
}
```

The scanner sends the analysis to the local server. It passes the token as a
process argument, which other local users may be able to inspect. The scanner
and its first analysis may download dependencies. Open the project in
SonarQube after background processing completes to view the results. This
workflow does not collect test coverage.

### Metrics

The API exposes anonymous Prometheus-format metrics at
http://localhost:8080/metrics (port 5000 when running through Aspire). It
collects ASP.NET Core request and .NET runtime metrics with OpenTelemetry.
Compose Prometheus scrapes `api:8080` every 15 seconds and stores its data in
the `prometheus-data` volume. By default, GC metrics are excluded from
`/metrics` and Prometheus ingestion. Previously stored GC metrics remain until their normal
retention expires. In the Prometheus UI, check **Status > Targets**
or query `up{job="dotnet-rest-api"}`; after a request to `/health`, try
`http_server_request_duration_seconds_count`.

To exclude additional metrics from `/metrics`, add their OpenTelemetry
instrument names to `Metrics:ExcludedInstruments` in
`src/DotnetRestApi/appsettings.json`. Entries match exact names, or prefixes
when ending in `*`; matching is case-sensitive. For example:

```json
"ExcludedInstruments": ["dotnet.gc.*", "projects.api.request.duration"]
```

Use instrument names rather than Prometheus series names: for example,
`projects.api.request.duration` produces `projects_api_request_duration_seconds`
series. Restart the API after changing the configuration; rebuild the image
first if the configuration is baked into a container image. The separate
Prometheus ingestion filter in `prometheus.yml` also excludes GC metrics, even
if their API exclusion is removed.

Project CRUD endpoints in v1 and v2, and sprint and story endpoints in v1,
also expose:

| Metric | Meaning | Labels |
| --- | --- | --- |
| `projects_api_requests_total` | Completed requests, including errors and authorization failures | `api_version`, `project_operation`, `http_response_status_code` |
| `projects_api_request_duration_seconds` | Request-duration histogram, with `_bucket`, `_sum`, and `_count` series | `api_version`, `project_operation` |
| `projects_api_changes_total` | Successful create, update, and delete requests | `api_version`, `project_operation` |
| `sprints_api_requests_total` / `stories_api_requests_total` | Completed requests, including errors and authorization failures | `api_version`, `sprint_operation` / `story_operation`, `http_response_status_code` |
| `sprints_api_request_duration_seconds` / `stories_api_request_duration_seconds` | Request-duration histograms, with `_bucket`, `_sum`, and `_count` series | `api_version`, `sprint_operation` / `story_operation` |
| `sprints_api_changes_total` / `stories_api_changes_total` | Successful create, update, and delete requests | `api_version`, `sprint_operation` / `story_operation` |

Operations are `list`, `list_by_project`, `list_by_sprint`, `get`, `create`, `update`, `close`, or `delete`. These counters
track requests, not the current number of resources. The nested project-sprints
endpoint uses the sprint operation `list_by_project`. Its successful responses
include a `project_id` label on request and duration metrics; failed responses
do not. No IDs are included for other operations. Project IDs can increase
metric cardinality and are visible to anyone who can access `/metrics`. For
example:

```promql
sum by (api_version, project_operation) (rate(projects_api_requests_total[5m]))
```

Kafka publishers and both sprint-event listeners also expose:

| Metric | Meaning |
| --- | --- |
| `kafka_producer_messages_total` | Completed publish attempts by `outcome` |
| `kafka_producer_publish_duration_seconds` | Publish-duration histogram, including serialization and broker acknowledgement |
| `kafka_consumer_messages_total` | Message-processing attempts by `outcome`; success requires a database update and offset commit |
| `kafka_consumer_process_duration_seconds` | Processing-duration histogram, excluding time waiting for Kafka messages |
| `kafka_consumer_errors_total` | Listener failures by `phase`: `subscribe`, `consume`, `process`, `commit`, or `close` |
| `kafka_consumer_stories_updated_total` | Actual story rows updated, including updates whose subsequent offset commit fails |

All Kafka metrics have `kafka_topic` and `event_type` labels; listener metrics
also have `consumer_group`. Message counts and durations use outcomes `success`,
`error`, and `cancelled`. Normal cancellation while polling during shutdown is
not an error or a message-processing attempt. Counts include retries and
duplicate deliveries, not just unique events. No message keys, event IDs,
sprint/project IDs, offsets, or exception text are used as labels.
Both duration histograms use the API's buckets from 5 ms to 10 s.

These instruments belong to the `DotnetRestApi.Kafka` meter and obey the existing
exclusion settings; for example, `kafka.consumer.process.duration` excludes just
the listener histogram, while `kafka.*` excludes all Kafka metrics.
In Prometheus, try:

```promql
sum by (event_type, outcome) (rate(kafka_producer_messages_total[5m]))
sum by (event_type, consumer_group) (rate(kafka_consumer_errors_total[5m]))
```

The metrics endpoint and Prometheus UI do not require authentication. Compose
publishes them only on localhost, but the API's `/metrics` endpoint is available
wherever the API is reachable. Restrict access when deploying beyond local
development. The OpenTelemetry Prometheus ASP.NET Core exporter is prerelease.

### Aspire with Podman

Requires the .NET 11 SDK (11.0.101) and Podman. Docker Desktop is not required.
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
- Sprints: `http://localhost:5000/api/v1/projects/{project-key}/sprints`
- Stories: `http://localhost:5000/api/v1/projects/{project-key}/stories`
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
| GET | `/api/v1/projects/{project-key}`, `/api/v2/projects/{project-key}` | Project with the given key, or HTTP 404 if not found |
| POST | `/api/v1/projects`, `/api/v2/projects` | Creates a project (`displayName` in v1, `name` in v2, `description`, and `key`); HTTP 201 with `Location`, 400 if invalid, or 409 for a duplicate name or key |
| PUT | `/api/v1/projects/{project-key}`, `/api/v2/projects/{project-key}` | Replaces the project; HTTP 200, 400 if invalid, 404 if not found, or 409 for a duplicate name |
| DELETE | `/api/v1/projects/{project-key}`, `/api/v2/projects/{project-key}` | Deletes the project; HTTP 204, 404 if not found, or 409 if it has sprints or stories |
| GET | `/api/v1/projects/{project-key}/sprints` | Sprints for the project; an empty list if it has no sprints, or HTTP 404 if the project does not exist |
| GET | `/api/v1/projects/{project-key}/sprints/1` | Sprint 1 in the project, or HTTP 404 if the project or sprint does not exist |
| POST | `/api/v1/projects/{project-key}/sprints` | Creates a sprint; HTTP 201 with `Location`, 400 if invalid, 404 if the project does not exist, or 409 for a duplicate name |
| PUT | `/api/v1/projects/{project-key}/sprints/1` | Replaces the sprint's name and dates; HTTP 200, 400 if invalid, 404 if not found, or 409 for a duplicate name |
| PATCH | `/api/v1/projects/{project-key}/sprints/1/activate` | Activates a New sprint; HTTP 200, 404 if not found, or 409 if activation is not allowed |
| PATCH | `/api/v1/projects/{project-key}/sprints/1/close` | Closes an Active sprint with all assigned stories Completed; HTTP 200, 404 if not found, or 409 if closing is not allowed |
| DELETE | `/api/v1/projects/{project-key}/sprints/1` | Deletes sprint 1; HTTP 204, 404 if not found, or 409 if it has stories |
| GET | `/api/v1/projects/{project-key}/stories` | The project's stories, ordered by ID, or HTTP 404 if the project does not exist |
| GET | `/api/v1/projects/{project-key}/stories/1` | Story 1 in the project, or HTTP 404 if the project or story does not exist |
| POST | `/api/v1/projects/{project-key}/stories` | Creates a story in the project; HTTP 201 with `Location`, 400 if invalid, or 404 if the project does not exist |
| PUT | `/api/v1/projects/{project-key}/stories/1` | Replaces story 1 in the project; HTTP 200, 400 if invalid, or 404 if the project or story does not exist |
| PATCH | `/api/v1/projects/{project-key}/stories/1/status` | Changes the story status; HTTP 200, 400 if invalid, 404 if not found, or 409 if the transition is not allowed or conflicts with another update |
| PATCH | `/api/v1/projects/{project-key}/stories/1/sprint` | Assigns or unassigns a sprint; HTTP 200, 400 if invalid, 404 if the project or story does not exist, or 409 if the change is not allowed |
| DELETE | `/api/v1/projects/{project-key}/stories/1` | Deletes story 1 in the project; HTTP 204, or 404 if the project or story does not exist |
| GET | `/openapi/v1.json` | OpenAPI document |
| GET | `/metrics` | Anonymous Prometheus-format OpenTelemetry metrics |
| GET | `/scalar/v1` | Interactive API documentation |
| GET | `/swagger` | Redirect to the interactive documentation |

```sh
curl http://localhost:5000/openapi/v1.json
```

Projects, sprints and stories are stored in PostgreSQL through the business and data projects.
Project names are unique case-insensitively and limited to 200 characters;
both the name and description are required. PostgreSQL enforces name uniqueness.
Both API versions operate on the same projects and require authentication.
Create requests require a unique `key` of exactly five uppercase letters;
PostgreSQL generates the ID. Both appear in project responses and remain
unchanged on updates. Project item URLs use the case-sensitive key, not the ID;
creation responses include a key-based `Location`. Sample projects use fixed
keys: `DFPRJ` for `Default project` and `DNAPI` for `Dot net rest api project`. V1 uses `displayName`,
while v2 uses `name` and returns a server-generated UTC `createdAt` timestamp.
The timestamp is immutable.
Sprints are available only in v1 and require authentication. POST and PUT accept
`name`, `startDate`, and `endDate`. Dates use `YYYY-MM-DD`; the end date cannot
precede the start date. Names are required, limited to 200 characters, and unique
case-insensitively within each project. The project is selected by its key in
the URL and cannot be changed. New sprints start in `New`; PUT preserves their
state. Use the dedicated activation and close endpoints to change state.
Allowed transitions are `New` -> `Active` -> `Closed`; all other transitions
return HTTP 409. A sprint in another project returns 404.
PATCH `/api/v1/projects/{project-key}/sprints/{id}/close` closes an
Active sprint. The sprint must belong to the project and is returned in Closed
state. Closing a New or already Closed sprint returns HTTP 409.
Closing requires an Active sprint
and all stories assigned to that sprint to be `Completed`. Otherwise the API
returns HTTP 409 without publishing or changing the sprint. A sprint with no
stories can be closed. The business service publishes `SprintStateChangedEvent` to
Kafka and waits for broker acknowledgement before saving the Closed state.
Publishing failures return an error and leave the sprint Active. Events are
not stored in the database; there is no outbox or background retry worker.

PATCH `/api/v1/projects/{project-key}/sprints/{id}/activate` activates a
New sprint. If an Active sprint is found during validation, the API returns
HTTP 409 without publishing. A missing or wrong-project sprint returns HTTP 404,
and authentication is required. A partial unique database index enforces the
Active-sprint limit. Activation requests are not serialized:
concurrent requests may both publish before one fails to save with HTTP 500.
`SprintService.ActivateAsync` owns validation, publication, and state changes.
The repository provides sprint lookups and queries. There is no explicit
transaction holding a sprint-row lock across validation, publication, and saving.

Activation and closure publish the same `SprintStateChangedEvent` before saving
the new state. The event contains `sprintId`, `lastState`, `newState`, and a UTC
`timestamp`, plus `eventId` and `projectId` for identification and scoped processing.
States are serialized as strings: activation is `New` -> `Active`, and closure
is `Active` -> `Closed`. Kafka failure leaves the sprint's state unchanged.

One publisher and one business-layer listener use the `sprint-state-changed`
topic. The listener sets stories in the event's project and sprint to `Ready`
when `newState` is `Active`, or `Closed` when it is `Closed`. Other story fields
and other sprints' stories remain unchanged. Updates are asynchronous and
idempotent while stories remain in the target status. Messages are keyed by
sprint ID, so both transitions for a sprint use the same partition and are
processed in Kafka order. Re-publishing an old activation after closure can
still reset stories to Ready; no event history or outbox is stored in PostgreSQL.

`Kafka:SprintStateChangedConsumerGroup` (or `Kafka__SprintStateChangedConsumerGroup`) defaults
to `sprint-state-changed-stories`. Instances sharing the group divide the work; a new
group reads existing events from the beginning. The listener commits offsets only
after PostgreSQL accepts the story update. Missing states, unsupported transitions,
malformed events, and processing
failures are logged and stop the host without committing the failed offset.
Fix the cause and restart the API to replay it; invalid records require operator
intervention rather than being silently skipped.

Configure `Kafka:BootstrapServers` and `Kafka:SprintStateChangedTopic` in the API
configuration (or `Kafka__BootstrapServers` / `Kafka__SprintStateChangedTopic` environment
variables). Defaults are `localhost:9092` and `sprint-state-changed`; Compose uses
`kafka:19092` in the API container and waits for Kafka health and successful
topic provisioning by `kafka-init` before starting the API.
Inside the API container, `localhost` refers to the API itself,
not the Kafka container. After changing these environment variables, recreate
the API with `podman compose -p dotnet-rest-api up -d --no-deps api`.
For the AppHost or a manually started API, start Kafka separately
and configure its reachable address. Ensure the sprint state-change topic exists before
starting the API; an unavailable topic can cause its listener to stop the host.
Compose provisions the topic automatically. This replaces the former activation
and closure event types, topics, and configuration keys; existing old-topic
messages are preserved but are not consumed by the new listener.
To rerun provisioning and deploy the updated API for an existing
deployment, with `POSTGRES_PASSWORD` set, run:

```powershell
podman compose -p dotnet-rest-api up -d kafka-init
podman compose -p dotnet-rest-api up -d --build api
```

Messages are keyed by sprint ID and contain camel-case JSON:

```json
{
  "eventId": "174280cc-76a8-4a33-a9d3-13b08b360ec0",
  "sprintId": 12,
  "projectId": 1,
  "lastState": "Active",
  "newState": "Closed",
  "timestamp": "2026-12-28T07:18:25+00:00",
  "eventType": "SprintStateChangedEvent"
}
```

Kafka publishing and the database update are not atomic. A database failure,
concurrent state change, or cancellation after publishing can leave an event in
Kafka without the sprint reaching the new state. Retrying can publish another event;
consumers must account for this publish-before-save behavior.
Consequently, the listener can ready or close stories even if the later sprint-state
database update fails; it does not wait for the sprint state to be saved.

The infrastructure tests create and delete isolated databases and Kafka topics.
To run them, set `TEST_POSTGRES_CONNECTION_STRING` to a PostgreSQL admin connection
with database creation permissions and `TEST_KAFKA_BOOTSTRAP_SERVERS` to a reachable
broker, then run:

```powershell
dotnet test tests/DotnetRestApi.Tests --filter FullyQualifiedName~SprintClosed
```

Sprint states are represented by an enum internally and remain text in the API
and database.
The former global `/api/v1/sprints` routes are no longer available.

Stories are available only in v1 and require authentication. POST accepts
`name`, `description` (required but may be empty), and optional `storyPoints`.
New stories have status `New` and no sprint. PUT replaces only `name`,
`description`, and `storyPoints`; status and sprint remain unchanged.
GET `/api/v1/projects/{project-key}/sprints/{sprintId}/stories` returns all stories
assigned to the sprint, ordered by story ID, using the usual story response
format. An existing sprint with no stories returns `[]`; a missing project,
missing sprint, or sprint in another project returns HTTP 404. This endpoint
requires authentication and works for New, Active, and Closed sprints. Its
metrics use the story operation `list_by_sprint`.
The project is selected by its key in the URL, not
the request body, and a story cannot be moved to another project. The API adds
`{project-key}: ` to the beginning of the name unless it is already present; the
complete name, including this prefix, must not exceed 200 characters.
Story points are optional; when
provided they must be `1`, `2`, `3`, `5`, `8`, `13`, or `20`. The project must
exist. A story belonging to a different project returns HTTP 404.
PUT requires a name and description; omitted story points become null.
PATCH `/api/v1/projects/{project-key}/stories/{id}/status` accepts
`{"status":"In preparation"}`. Allowed transitions are `New` -> `In preparation`
-> `Ready` -> `Development` -> `Test` -> `Completed`. The direct transition from
`In preparation` to `Development` is no longer allowed. All other transitions, including
transitions from `Completed` or `Closed`, return HTTP 409.
Statuses are represented by an enum internally and remain text in the API and database.

PATCH `/api/v1/projects/{project-key}/stories/{id}/sprint` accepts
`{"sprintId": 1}` to assign a sprint or `{"sprintId": null}` to unassign.
The `sprintId` property is required. The sprint must exist in the same project;
otherwise the API returns HTTP 400. A story must be unassigned before it can be
assigned to a different sprint. Assigning to or unassigning from a closed sprint
returns HTTP 409. Repeating the current assignment is a successful no-op.

Sample story names include the project-key prefix when the story seed migration
creates them.

A project with sprints or stories cannot be deleted. A sprint with stories
cannot be deleted. Service pre-checks return HTTP 409 for known dependencies.
Foreign-key violations caused by dependencies added after the checks propagate
as database errors and return HTTP 500.

### Get sprints for a project

Use the authenticated v1 endpoint `GET /api/v1/projects/{project-key}/sprints`
to retrieve only that project's sprints, ordered by sprint ID. For example,
with Podman Compose and a valid access token:

```sh
curl -H "Authorization: Bearer $ACCESS_TOKEN" \
  http://localhost:8080/api/v1/projects/ABCDE/sprints
```

Replace `ABCDE` with the project key. An existing project with no sprints returns
HTTP 200 and `[]`; a nonexistent project returns HTTP 404. This endpoint is not
available in v2.

Example requests are available in [DotnetRestApi.rest](DotnetRestApi.rest),
[DotnetRestApi_Projects.rest](DotnetRestApi_Projects.rest),
[DotnetRestApi_Sprints.rest](DotnetRestApi_Sprints.rest), and
[DotnetRestApi_Stories.rest](DotnetRestApi_Stories.rest), included under Solution
Items. With the VS Code REST Client extension installed,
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
- `ProjectEndpointMetadata.cs`, `SprintEndpointMetadata.cs`, and `StoryEndpointMetadata.cs`:
  resource-specific endpoint metadata used to record API metrics.
- `DotnetRestApi.http`: sample requests for all endpoints.

`src/DotnetRestApi.Business` contains business services and references the data project:

- `Models/`: business models in `org.company.business.Models`.
- `Services/`: service interfaces and implementations in `org.company.business.Services`.

`src/DotnetRestApi.Data` contains EF Core PostgreSQL persistence in `org.company.data`:

- `Entities/`: database entities, separate from business and API models.
- `CatalogDbContext.cs`: table mappings.
- `Repositories/`: resource-specific reads and writes; reads use no tracking.
- `Migrations/`: one creation and one seed migration per table, their designer files, and the EF Core model snapshot.

Dependencies flow from API to Business to Data. Scoped business services use
resource-specific repositories to access PostgreSQL and map data into business models; the API
maps those models into HTTP responses. Cancellation tokens flow to EF Core queries.
For project creation, the business service constructs a `ProjectEntity` and passes
it to `AddProjectAsync`; the repository persists and returns that entity.
For sprint creation, the business service constructs a `SprintEntity` with the
resolved project ID and `New` state, and passes it to `AddSprintAsync` to persist.
`SprintService` and `StoryService` resolve projects through `IProjectService`, which handles
project lookup and missing-project errors.
`StoryService` resolves sprint lookups through `ISprintService`, which handles
project scoping and missing-sprint errors.
`CloseSprintStoriesAsync` and `MakeReadySprintStoriesAsync` validate the
project-scoped sprint and set its stories to `Closed` or `Ready`, respectively.
They preserve other story fields and do not modify other sprints' stories.
The Kafka listener uses their project-ID overloads, which return the number of
stories changed and skip stories already in the target status. Replayed events
and events with no matching stories therefore report zero updates.
For sprint updates, the business service retrieves the project-scoped sprint and
changes its name and dates before passing it to `UpdateSprintAsync`. Like project
updates, the repository tracks, saves, and returns the supplied entity. Sprint
state is excluded from metadata updates so activation and closure cannot be overwritten;
activation and closure explicitly opt in to saving state with `updateState: true`.
The returned entity is not reloaded after saving.
For story updates, the business service retrieves the project-scoped story and
changes its name, description, and story points before passing the `StoryEntity`
to `UpdateStoryAsync`. The repository saves and returns that same entity without
reloading it. Status and sprint assignment are excluded from metadata updates
so concurrent workflow changes are preserved.
Workflow calls to `UpdateStoryAsync` explicitly select status or sprint assignment
and supply the previously read value. These conditional writes change only that
field; conflicting manual updates return HTTP 409.
`StoryService.UpdateSprintAsync` owns assignment validation and mutation and
uses `ISprintService` to check the sprint. There is no explicit transaction
spanning lookups, validation, and saving, so row locks are not held across
the assignment workflow.
Conditional assignment updates still prevent concurrent requests from silently
overwriting each other's assignments.
For project updates, the business service looks up the project by key, reports
missing projects, and changes its name and description. `UpdateProjectAsync`
only persists and returns the supplied `ProjectEntity`.
The service checks for duplicate names and keys before creating a project, and
checks names before updating, excluding the project being updated. Name checks
use PostgreSQL's `lower` normalization, matching the unique index. Database
constraints and exception-to-conflict mapping remain as safeguards for concurrent requests.
Before deleting, the service verifies that the project exists and has no sprints
or stories. Foreign-key constraints still prevent deletion if dependencies are
added after these checks, but those database errors propagate and return HTTP 500
rather than being translated into conflicts.
Sprint deletion follows the same pattern: the service checks that the sprint
exists in the project and has no stories; the repository performs a direct delete
and returns whether a row was removed, without translating foreign-key errors.
`tests/DotnetRestApi.Tests` covers the project, sprint, and story endpoints and services.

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
already exist with schema creation permissions. Migrations run in this order:

1. `CreateProjects`: creates the projects table and its constraints and indexes.
2. `CreateSprints`: creates the sprints table, including its project foreign key
   and a partial unique index allowing at most one Active sprint per project.
3. `CreateStories`: creates the stories table and its constraints, indexes, and foreign keys,
   including support for the `Ready` status.
4. `SeedProjects`: creates `Default project` and `Dot net rest api project`,
   using each name as its description and assigning keys `DFPRJ` and `DNAPI`, respectively.
5. `SeedSprints`: creates 11 consecutive two-week beer-named sprints in
   `Dot net rest api project`, starting November 3, 2026; the last ends April 5, 2027.
6. `SeedStories`: creates six randomly named and described stories per sprint,
   totaling 50 points. Story names include their project-key prefix.
7. `CompleteActiveSprintStories`: sets all stories assigned to Active sprints
   to `Completed`, leaving sprint states, unassigned stories, and stories in
   New or Closed sprints unchanged. Rollback retains the completed statuses
   because previous statuses cannot be recovered.

Sprint states and story statuses use PostgreSQL's current date at migration time.
Past sprints and their stories are `Closed`; current sprints are `Active` with
stories initially in `Development`; future sprints are `New` with stories in `New` or
`In preparation`. Dates are inclusive. States and statuses do not advance
automatically. `CompleteActiveSprintStories` then completes stories in Active
sprints once, when the migration runs. Stories added afterward are not
automatically completed. Resources created afterward are not seeded. Re-running database
update does not duplicate the sample data. Seed rollbacks retain data to protect
subsequent edits. Reapplying the seed migrations skips existing sample project
and sprint names, and sprints that already contain stories. Rolling back a
table-creation migration drops that table and deletes its data; rolling back
all migrations drops all three tables.

Migrations are
applied explicitly in this manual workflow and in Production. The AppHost opts
into automatic application with `Database__ApplyMigrations=true`, and the API
honors that flag only in Development. Production ignores the flag. Use a reviewed
migration script or explicit EF deployment step for production databases.

**Migration reset:** This baseline replaces the previous migration history and
requires an empty database. Existing databases and the AppHost and Compose persistent
PostgreSQL volumes are not reset automatically; attempting to apply the baseline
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