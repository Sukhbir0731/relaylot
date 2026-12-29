# Technical Review Guide

## Demonstration Objectives

The demonstration focuses on auction correctness,
multi-user consistency, distributed execution, and recovery.

## Demonstration Scenario

1. Start the full-stack Docker Compose environment.
2. Verify that PostgreSQL, Redis, and both engine instances
   are healthy.
3. Open the two independent Web applications.
4. Authenticate as Alice and Bob in separate sessions.
5. Create a scheduled auction using the administrator account.
6. Observe the auction opening automatically.
7. Place competing bids from both interfaces.
8. Start the simulator and observe additional bidding activity.
9. Observe auction closure and winner selection.
10. Restart an engine and verify that accepted bids persist.
11. Demonstrate Redis interruption and snapshot recovery.
12. Review automated tests and GitHub Actions results.

## Bid Processing Sequence

A bidder submits an authenticated gRPC request containing
the auction identifier, amount in cents, and request identifier.

The engine validates the caller, enters a database transaction,
locks the relevant auction, checks for an existing accepted
request, and validates the proposed bid.

Accepted bids update the auction and are persisted atomically.

After commit, the engine publishes a Redis update notification.
Other clients refresh the authoritative auction snapshot.

## Validation Checklist

- [x] Concurrent bidding
- [x] Bid request replay
- [x] Invalid bid rejection
- [x] Role-based authorization
- [x] Automatic auction opening
- [x] Automatic auction closure
- [x] Winner selection
- [x] Cross-instance UI synchronization
- [x] Engine restart recovery
- [x] Redis interruption and recovery
- [x] Automated tests passing
- [x] Container deployment smoke test passing

## Future Improvements

- Transactional outbox for durable event publication.
- Load balancing and coordinated Web session routing.
- Database replication and failover.
- Durable simulator request recovery.
- Centralized metrics, tracing, and alerting.
- Production-grade credential and certificate management.
