# System Architecture

## Overview

RelayLot uses a distributed architecture where the web application, auction engine and bidder simulator can be deployed separately.

The auction engine handles all auction business rules and acts as the central authority for processing bids.

## Architecture Diagram

```mermaid
flowchart TD
    A[Bidder A] --> W1[Web Instance A]
    B[Bidder B] --> W2[Web Instance B]

    W1 -->|gRPC| E[Auction Engine]
    W2 -->|gRPC| E
    S[Bidder Simulator] -->|gRPC| E

    E -->|Transactions| DB[(PostgreSQL)]
    E -->|Publish Events| R[(Redis)]

    R -.->|Notifications| W1
    R -.->|Notifications| W2
```

## Component Responsibilities

| Component  | Responsibility                                            |
| ---------- | --------------------------------------------------------- |
| Domain     | Defines auction entities and business rules               |
| Contracts  | Contains shared gRPC service definitions                  |
| Engine     | Handles bid processing and the auction lifecycle          |
| Web        | Provides the user interface and handles user interactions |
| Simulator  | Simulates automated bidding activity                      |
| PostgreSQL | Stores authoritative auction and bid data                 |
| Redis      | Distributes auction event notifications across instances  |

## Data Consistency

- PostgreSQL will be the single source of truth.
- Database transactions will ensure that each bid is processed atomically.
- Row-level locking will prevent conflicts when multiple users place bids concurrently.
- Idempotency keys will prevent duplicate bid processing.
- Redis will distribute auction update notifications.
- Clients will retrieve the authoritative auction state after reconnecting.

## Communication

- Use gRPC for communication between application services.
- Use Redis Pub/Sub to notify application instances about auction updates.
- Use Protocol Buffers to define strongly typed service contracts.

## Deployment

Each application service and infrastructure component will run in an isolated Docker container.

Docker Compose will be used to configure and run all the containers together.

## Design Principles

- Separate responsibilities across different components.
- Use dependency injection to manage dependencies.
- Follow the single responsibility principle.
- Keep auction processing stateless.
- Maintain clear boundaries between services.
- Include automated testing.

## Current Status

This is the proposed architecture for the application. It may be updated based on findings during development and testing.

## Distributed Auction Synchronization

PostgreSQL is the authoritative source of auction state.
Redis Pub/Sub distributes notifications between engine instances
after auction transactions have committed.

The notification contains the auction ID and its current version.
Clients receive notifications through a gRPC server-streaming
endpoint and retrieve the current auction state through the
existing query endpoints.

### Consistency and Failure Handling

- Auction writes are protected by PostgreSQL transactions and row locks.
- Redis is used for notification delivery, not authoritative storage.
- Duplicate or out-of-order notifications can be identified using
  auction versions.
- Every streaming connection requests an initial synchronization.
- Periodic resynchronization is requested every 15 seconds.
- Subscriber queues are bounded to prevent unbounded buffering.
- Redis publishing failures are logged without rolling back
  committed auction transactions.

### Trade-offs

Redis Pub/Sub does not provide durable event replay. RelayLot
recovers missed notifications by reloading authoritative state.

A transactional outbox or Redis Streams could be introduced if
future requirements demand guaranteed event delivery.

## Key Architectural Decisions

### PostgreSQL as the Source of Truth

Auction state and accepted bids are persisted in PostgreSQL.

Redis is not used to determine the winning bid or resolve
concurrent bid conflicts. This keeps auction correctness
independent of notification delivery.

### Transactional Bidding

Bid processing uses a transaction and auction-level row
locking to serialize conflicting operations on the same
auction.

The trade-off is that highly contested auctions can become
write hotspots. This is acceptable for the assessment scale
and prioritizes correctness over speculative throughput.

### Redis Pub/Sub

Redis allows independent engine instances to distribute
auction update notifications.

Pub/Sub is lightweight but does not provide durable event
storage. Clients periodically refresh authoritative snapshots
to recover from missed notifications.

A transactional outbox and durable event delivery could be
considered if stronger delivery guarantees were required.

### gRPC

Protocol Buffers define explicit service contracts shared
by the Engine, Web, and Simulator applications.

This supports typed communication without manually
maintaining duplicate request and response models.

### Blazor Interactive Server

Server-side interactivity simplifies gRPC communication
and allows the Web application to retain authentication
state per user circuit.

The trade-off is that active user circuits consume server
resources and require additional coordination if the Web
layer is horizontally scaled behind a load balancer.

### Dedicated Database Initialization

Migrations and demo initialization run in short-lived
containers before either backend instance begins serving
requests.

The engine containers reuse the same application image
and database schema.

### Local Container Security

Application containers run as non-root users.

gRPC communication and browser access use TLS. Backend,
PostgreSQL, and Redis ports are kept on the Compose
network instead of being published externally.

Local credentials and certificates are generated during
setup rather than committed to the repository.

The local deployment is not a substitute for production
secret management, network access controls, certificate
rotation, and operational monitoring.

## Bid Processing Sequence

```mermaid
sequenceDiagram
    participant U as Bidder
    participant W as Web
    participant E as Engine
    participant P as PostgreSQL
    participant R as Redis
    participant O as Other Clients

    U->>W: Submit bid
    W->>E: PlaceBid with JWT and request ID
    E->>P: Begin transaction and lock auction
    E->>P: Check request and validate bid

    alt Valid new bid
        E->>P: Persist bid and update auction
        E->>P: Commit transaction
        E->>R: Publish auction version
        R-->>O: Auction update notification
        O->>E: Refresh auction snapshot
        E-->>W: Accepted
    else Previously accepted request
        E-->>W: Return existing accepted result
    else Invalid bid
        E-->>W: Return rejection
    end
```
