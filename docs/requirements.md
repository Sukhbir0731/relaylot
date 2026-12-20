# System Requirements

## Functional Requirements

- Users should be able to log in using their own accounts.
- Admins should be able to create and schedule auctions.
- Users should be able to view active auctions and place bids.
- Each bid should be validated before it is accepted.
- Bid processing should be transactional to avoid conflicts.
- Auction updates should be synchronized across multiple application instances.
- Auctions should close automatically when the end time is reached and determine the winner.
- Automated bidders should simulate realistic bidding activity.
- Users should be able to view bid history and auction results.

## Non-Functional Requirements

- Handle concurrent bids without data inconsistency.
- Store accepted bids in the database.
- Prevent the same bid from being processed twice.
- Handle temporary service failures and support recovery.
- Use Docker for consistent deployment.
- Include unit and integration tests.

## Business Rules

- Each auction follows an ascending-price bidding model.
- The first bid must be equal to or greater than the starting price.
- Every subsequent bid must meet the minimum bid increment.
- Users can only place bids while the auction is active.
- The user with the highest accepted bid wins.
- If no bids are placed, the auction closes without a winner.
- Store monetary values as integer cents to avoid floating-point precision issues.
- Use UTC for all authoritative timestamps.

## Out of Scope

- Payment processing
- Shipping and delivery
- Production cloud deployment
- Automatic proxy bidding
