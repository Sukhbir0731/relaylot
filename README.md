# RelayLot

A distributed auction platform for industrial equipment.

## Overview

It aims to provide a real-time auction experience. Multiple users can independently participate in timed auctions while maintaining consistent auction state across application instances.

## Objectives

- Support concurrent multi-user bidding.
- Maintain transactional consistency during bid processing.
- Synchronize auction state across multiple interfaces.
- Simulate real time bidding activity.
- Provide a reproducible containerizied environment.

## Proposed Technology Stack

- C# / .NET 10
- Blazor / MudBlazor
- gRPC
- PostgreSQL
- Redis
- Docker Compose
- xUnit

## Development Status

- Domain model and auction business rules implemented.
- PostgreSQL persistence and migrations configured.
- Infrastructure health checks implemented.
- Automated domain tests implemented.
- Demonstration data seeding available.

gRPC auction operations and frontend integration are pending.

## Demo Data

The development environment includes an optional database
seeder for demonstration purposes.

After starting the infrastructure and applying database
migrations, configure `DemoSeed:Password` using .NET User
Secrets with a password of at least 12 characters.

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

Generate a signing key and store it using .NET User Secrets.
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

Configure the engine address in the web project's appsettings.json
or through the Engine\_\_Address environment variable.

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
