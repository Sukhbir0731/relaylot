namespace RelayLot.Simulator.Strategies;

public sealed record BidderProfile(
    string Email,
    BidderBehavior Behavior,
    int ValuationBasisPoints,
    long MaxBidCents,
    double BidProbability,
    int MinDelaySeconds,
    int MaxDelaySeconds);