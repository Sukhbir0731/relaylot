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
