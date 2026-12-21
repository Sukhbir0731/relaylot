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
