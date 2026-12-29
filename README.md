# RelayLot

A distributed auction platform for industrial equipment.

## Overview

RelayLot provides a real-time auction experience. Multiple users can independently participate in timed auctions while maintaining consistent auction state across application instances.

## Objectives

- Support concurrent multi-user bidding.
- Maintain transactional consistency during bid processing.
- Synchronize auction state across multiple interfaces.
- Simulate real-time bidding activity.
- Provide a reproducible containerized environment.

## Technology Stack

- C# / .NET 10
- Blazor / MudBlazor
- gRPC / Protocol Buffers
- PostgreSQL / Entity Framework Core
- Redis Pub/Sub
- Docker Compose
- xUnit / Testcontainers
- GitHub Actions

## Development Status

- Domain model and auction business rules implemented.
- PostgreSQL persistence and migrations configured.
- Infrastructure health checks implemented.
- Transactional bidding and idempotent request handling implemented.
- gRPC auction operations and frontend integration implemented.
- JWT authentication and role-based authorization implemented.
- Automatic auction opening, closing and winner selection implemented.
- Distributed auction notifications through Redis implemented.
- Interactive frontend with bidder and administrator workflows implemented.
- Autonomous bidder simulator implemented.
- Automated unit and integration tests available.
- Full-stack containerized deployment configured.
- Continuous integration and container smoke testing configured.

## System Architecture

```mermaid
flowchart TD
    B1[Browser A] --> W1[Web Instance A]
    B2[Browser B] --> W2[Web Instance B]

    W1 -->|gRPC over TLS| E1[Engine A]
    W2 -->|gRPC over TLS| E2[Engine B]

    SIM[Bidder Simulator] -->|gRPC over TLS| E2

    E1 --> DB[(PostgreSQL)]
    E2 --> DB

    E1 <--> R[(Redis Pub/Sub)]
    E2 <--> R

    INIT[Migration and Demo Seeder] --> DB
```

PostgreSQL is the authoritative source of auction state.
Redis distributes update notifications across independent
engine instances.

All human and simulated bidders interact with the same
auction processing and validation pipeline through gRPC.

## Running the Application

### Prerequisites

- Docker Desktop with Linux containers or Docker Engine with Compose
- Git
- Bash and OpenSSL
- .NET 10 SDK for local development and testing

### Generate Local Configuration

From the repository root, run:

```bash
bash scripts/setup-demo.sh
```

The setup script generates local deployment credentials and
TLS certificates. Generated credentials and private certificates
are excluded from version control.

On Windows, trust the generated public development certificate
for browser access:

```bash
certutil.exe -user -addstore Root .relaylot-demo-ca.crt
```

On other operating systems, use the appropriate local
certificate trust mechanism.

### Build and Start

Build the application images:

```bash
docker compose --env-file .env.full \
  -f compose.full.yaml --profile simulation build --pull
```

Start the platform:

```bash
docker compose --env-file .env.full \
  -f compose.full.yaml up -d --no-build
```

Database migrations and demo data initialization run before
the engine instances start.

Check container status:

```bash
docker compose --env-file .env.full \
  -f compose.full.yaml ps -a
```

The migration and seeding containers are expected to exit
successfully after completing their initialization tasks.

### Application Interfaces

| Interface      | Address                |
| -------------- | ---------------------- |
| Web Instance A | https://localhost:7101 |
| Web Instance B | https://localhost:7102 |

Each web instance communicates with a separate engine instance.

### Demo Accounts

| Account             | Role          |
| ------------------- | ------------- |
| alice@relaylot.test | Bidder        |
| bob@relaylot.test   | Bidder        |
| admin@relaylot.test | Administrator |

The generated demo password is available under `DEMO_PASSWORD`
in the local `.env.full` file.

These shared credentials are intended only for the local
demonstration environment.

### Stop the Application

```bash
docker compose --env-file .env.full \
  -f compose.full.yaml --profile simulation down
```

PostgreSQL data is retained in a named Docker volume.

The full-stack deployment uses a separate database volume
from the infrastructure-only local development environment.

## Demo Data

The development environment includes an optional database
seeder for demonstration purposes.

Demo data is initialized automatically when running the
full-stack Docker Compose deployment.

For manual local development, after starting the infrastructure
and applying database migrations, configure `DemoSeed:Password`
using .NET User Secrets with a password of at least 12 characters.

Run the seeder:

```bash
dotnet run --project src/RelayLot.Engine --launch-profile https -- --DemoSeed:Enabled=true
```

The seed creates three equipment auctions, an administrator,
two human bidder accounts, and ten simulated bidder accounts.

Existing demo records are preserved when the seeder is rerun.
Demo credentials are not stored in the repository.

## Authentication

RelayLot uses JWT-based authentication with bidder and administrator
roles. User credentials are verified against password hashes stored
in PostgreSQL.

### Local Configuration

The full-stack deployment generates and configures a signing
key automatically.

For manual local development, generate a signing key and store
it using .NET User Secrets.

From the repository root, using Git Bash:

```bash
jwt_key="$(openssl rand -base64 32)"
dotnet user-secrets set "Jwt:SigningKey" "$jwt_key" --project src/RelayLot.Engine
unset jwt_key
```

All engine instances must use the same signing key to validate
tokens consistently.

Access tokens expire after 30 minutes. The login endpoint requires
HTTPS and applies per-instance, IP-based rate limiting.

Signing keys and passwords must not be committed to the repository.

## Web Application

RelayLot.Web is an Interactive Server Blazor application built
with MudBlazor. It communicates with the auction engine using
generated gRPC clients.

For manual local development, configure the engine address in
the web project's `appsettings.json` or through the
`Engine__Address` environment variable.

Start the application after starting PostgreSQL, Redis and the
auction engine:

```bash
dotnet run --project src/RelayLot.Web --launch-profile https
```

The web application supports anonymous auction browsing,
authenticated user sessions, auction details and live bid history.

Live auction notifications are coalesced to reduce unnecessary
requests. Clients retrieve authoritative state from PostgreSQL
through gRPC, with periodic synchronization and polling fallback
when live updates are unavailable.

Authentication tokens are held in server-side circuit memory.
A full browser reload requires the user to sign in again.

### Application Workflows

Bidders can sign in, browse auctions, inspect live bid history,
submit bids and view auction countdowns.

Administrators can create future auctions and cancel scheduled
auctions before their starting time.

The frontend retains pending bid request IDs after uncertain
network failures. Retrying a pending bid reuses the original
request ID and amount to avoid duplicate accepted bids.

Pending requests and authentication sessions are scoped to
the Blazor server circuit and are not persisted across full
browser reloads.

All write operations are authorized and validated by the
auction engine.

## Bidder Simulator

RelayLot.Simulator is an independent background service that
simulates auction participants using authenticated gRPC requests.

The simulator supports three bidding strategies:

- **Conservative:** Lower valuations and less frequent bidding.
- **Competitive:** Higher valuations and more frequent bidding.
- **Last-minute:** Participation near the auction deadline.

Each simulated bidder maintains an independent identity,
authentication session, bidding interval and per-auction
valuation limit.

The simulator implements request deadlines, token renewal,
retry backoff and request identifier reuse following uncertain
network failures.

### Running the Simulator

The simulator is optional and disabled by default in the
full-stack deployment.

Start it using:

```bash
docker compose --env-file .env.full \
  -f compose.full.yaml --profile simulation \
  up -d --no-build simulator
```

View simulator activity:

```bash
docker compose --env-file .env.full \
  -f compose.full.yaml logs -f simulator
```

Simulated bids are processed through the same validation and
transaction pipeline as human bids.

## Engineering Decisions

### Transactional Consistency

PostgreSQL transactions and row-level locking serialize
conflicting operations on individual auctions.

Database constraints provide additional protection against
duplicate accepted requests and conflicting bid versions.

Monetary values are represented as integer cents to avoid
floating-point rounding errors.

### Distributed Synchronization

Redis Pub/Sub distributes auction update notifications after
database transactions commit.

Notifications are used as signals to refresh auction state
rather than as the authoritative source of that state.

Periodic synchronization allows clients to recover from missed
notifications or temporary Redis interruptions.

### Auction Lifecycle

Background workers manage scheduled auction opening and closing.

Database-level coordination prevents independent engine
instances from applying conflicting lifecycle transitions.

### Containerized Deployment

The application uses multi-stage Docker builds and non-root
application containers.

Dedicated initialization containers apply database migrations
and seed demonstration data before the engine instances start.

HTTPS is used for browser access and internal gRPC communication.
Backend, PostgreSQL and Redis ports are not published externally
in the full-stack deployment.

## Testing

RelayLot includes automated tests covering domain rules,
auction lifecycle, persistence, concurrent bidding, idempotency,
distributed notifications, frontend logic and simulator strategies.

Ensure Docker is running before executing integration tests.

```bash
dotnet restore
dotnet build
dotnet test
```

Integration tests use isolated containers through Testcontainers.

Check for vulnerable dependencies:

```bash
dotnet list package --vulnerable --include-transitive
```

## Continuous Integration

GitHub Actions is configured to perform:

- Dependency restoration and vulnerability auditing.
- Release builds.
- Automated unit and integration tests.
- Docker image builds.
- Database initialization.
- Container deployment smoke tests.
- Verification of both web and engine instances.

The workflow runs on pushes and pull requests targeting
the main branch.

## Current Limitations

- PostgreSQL and Redis run as single-instance services.
- Redis Pub/Sub notifications are not durable.
- Automatic backend load balancing and failover are not implemented.
- Simulator valuation limits apply to individual auctions rather
  than aggregate account balances.
- Simulator pending requests are retained in memory.
- Payment processing and financial settlement are outside the
  current project scope.
- Local deployment certificates require regeneration after expiry.

The containerized environment is intended for local development
and technical demonstration, not internet-facing production use.

## Documentation

- [Project Requirements](docs/requirements.md)
- [System Architecture](docs/architecture.md)
- [Technical Review Guide](docs/review.md)
